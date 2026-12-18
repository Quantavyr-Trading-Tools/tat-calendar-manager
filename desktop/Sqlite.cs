using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace TatCalendar
{
    // Windows SQLite. Input parameters are bound separately from the fixed SQL statements.
    internal sealed class Sqlite : IDisposable
    {
        const string Library = "winsqlite3.dll";
        const int Row = 100, Done = 101;
        IntPtr handle;
        readonly bool writable;

        [DllImport(Library)] static extern int sqlite3_open_v2(byte[] path, out IntPtr db, int flags, IntPtr vfs);
        [DllImport(Library)] static extern int sqlite3_close(IntPtr db);
        [DllImport(Library)] static extern IntPtr sqlite3_errmsg16(IntPtr db);
        [DllImport(Library)] static extern int sqlite3_extended_errcode(IntPtr db);
        [DllImport(Library)] static extern int sqlite3_busy_timeout(IntPtr db, int ms);
        [DllImport(Library)] static extern int sqlite3_changes(IntPtr db);
        [DllImport(Library)] static extern int sqlite3_total_changes(IntPtr db);
        [DllImport(Library, CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int sqlite3_prepare16_v2(IntPtr db, string sql, int size, out IntPtr stmt, IntPtr tail);
        [DllImport(Library, CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int sqlite3_bind_text16(IntPtr stmt, int n, string text, int size, IntPtr destroy);
        [DllImport(Library)] static extern int sqlite3_bind_null(IntPtr stmt, int n);
        [DllImport(Library)] static extern int sqlite3_bind_int64(IntPtr stmt, int n, long value);
        [DllImport(Library)] static extern int sqlite3_step(IntPtr stmt);
        [DllImport(Library)] static extern int sqlite3_column_count(IntPtr stmt);
        [DllImport(Library)] static extern int sqlite3_column_type(IntPtr stmt, int i);
        [DllImport(Library)] static extern IntPtr sqlite3_column_name16(IntPtr stmt, int i);
        [DllImport(Library)] static extern long sqlite3_column_int64(IntPtr stmt, int i);
        [DllImport(Library)] static extern double sqlite3_column_double(IntPtr stmt, int i);
        [DllImport(Library)] static extern IntPtr sqlite3_column_blob(IntPtr stmt, int i);
        [DllImport(Library)] static extern int sqlite3_column_bytes(IntPtr stmt, int i);
        [DllImport(Library)] static extern IntPtr sqlite3_column_text16(IntPtr stmt, int i);
        [DllImport(Library)] static extern int sqlite3_column_bytes16(IntPtr stmt, int i);
        [DllImport(Library)] static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport(Library)] static extern IntPtr sqlite3_backup_init(IntPtr dest, string name, IntPtr src, string source);
        [DllImport(Library)] static extern int sqlite3_backup_step(IntPtr backup, int pages);
        [DllImport(Library)] static extern int sqlite3_backup_finish(IntPtr backup);

        internal Sqlite(string path, bool writable = false)
        {
            this.writable = writable;
            try
            {
                // SQLITE_OPEN_READONLY / READWRITE. Never create an absent TAT database.
                // READONLY still participates in WAL locking and may create -shm / -wal.
                Check(sqlite3_open_v2(Encoding.UTF8.GetBytes(path + "\0"), out handle, writable ? 2 : 1, IntPtr.Zero));
                Check(sqlite3_busy_timeout(handle, 1500));
                Exec("PRAGMA trusted_schema=OFF");
                if (!writable) Exec("PRAGMA query_only=ON");
            }
            catch { Dispose(); throw; }
        }

        public void Dispose()
        {
            if (handle != IntPtr.Zero) sqlite3_close(handle);
            handle = IntPtr.Zero;
        }

        void Check(int result)
        {
            if (result == 0) return;
            if (result == 5 || result == 6)
                throw new IOException("TAT is busy. Reload from TAT and try again later.");
            if (!writable && (result & 255) == 8)
            {
                int code = handle == IntPtr.Zero ? result : sqlite3_extended_errcode(handle);
                throw new IOException("SQLite cannot read the database in read-only mode (error " + code +
                    "). Journal recovery may be required. Check TAT before trying again.");
            }
            throw new IOException("SQLite error " + result + " · " +
                (handle == IntPtr.Zero ? "File unavailable." : Marshal.PtrToStringUni(sqlite3_errmsg16(handle))));
        }

        internal int Changes { get { return sqlite3_changes(handle); } }
        internal int Total { get { return sqlite3_total_changes(handle); } }

        internal List<string[]> Exec(string sql, params object[] args)
        {
            return Query(sql, args, 0);
        }

        internal List<string[]> TemplateRows(string sql, int fields)
        {
            return Query(sql, new object[0], fields);
        }

        // After the validation fields, SELECT * provides every stored field.
        // Include names, storage types and length-delimited bytes. Text conversion
        // of a REAL or BLOB would conflate distinct values. Only the digest leaves here.
        static string TemplateHash(IntPtr stmt, int first, int count)
        {
            using (var hash = SHA256.Create())
            using (var sink = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write))
            using (var writer = new BinaryWriter(sink, new UTF8Encoding(false, true)))
            {
                int skipped = 0;
                for (int i = first; i < count; i++)
                {
                    string name = Marshal.PtrToStringUni(sqlite3_column_name16(stmt, i));
                    Target.Require(!String.IsNullOrEmpty(name), "Cannot read a schedule column.");
                    if (String.Equals(name, "TradeBlackoutDates", StringComparison.OrdinalIgnoreCase))
                    {
                        skipped++;
                        continue;
                    }
                    writer.Write(name);
                    int type = sqlite3_column_type(stmt, i);
                    writer.Write(type);
                    switch (type)
                    {
                        case 1: writer.Write(sqlite3_column_int64(stmt, i)); break;
                        case 2: writer.Write(sqlite3_column_double(stmt, i)); break;
                        case 3:
                        case 4:
                            IntPtr bytes = sqlite3_column_blob(stmt, i);
                            int length = sqlite3_column_bytes(stmt, i);
                            Target.Require(bytes != IntPtr.Zero || length == 0, "Cannot read a schedule value.");
                            writer.Write(length);
                            if (length == 0) break;
                            byte[] data = new byte[length];
                            Marshal.Copy(bytes, data, 0, length);
                            writer.Write(data);
                            break;
                        case 5: break;
                        default: throw new InvalidDataException("Unsupported schedule column type.");
                    }
                }
                Target.Require(skipped == 1, "The blackout date column is ambiguous.");
                writer.Flush();
                sink.FlushFinalBlock();
                return Convert.ToBase64String(hash.Hash);
            }
        }

        List<string[]> Query(string sql, object[] args, int templateFields)
        {
            IntPtr stmt;
            Check(sqlite3_prepare16_v2(handle, sql, -1, out stmt, IntPtr.Zero));
            try
            {
                for (int i = 0; i < args.Length; i++)
                {
                    object arg = args[i];
                    if (arg == null) Check(sqlite3_bind_null(stmt, i + 1));
                    else if (arg is long) Check(sqlite3_bind_int64(stmt, i + 1, (long)arg));
                    else Check(sqlite3_bind_text16(stmt, i + 1, (string)arg, -1, new IntPtr(-1)));
                }
                var result = new List<string[]>();
                int rc;
                while ((rc = sqlite3_step(stmt)) == Row)
                {
                    int count = sqlite3_column_count(stmt);
                    bool templates = templateFields != 0;
                    int visible = templates ? templateFields : count;
                    var fields = new string[templates ? visible + 1 : visible];
                    if (templates) fields[visible] = TemplateHash(stmt, visible, count);
                    for (int i = 0; i < visible; i++)
                    {
                        if (sqlite3_column_type(stmt, i) == 5) continue;
                        var value = sqlite3_column_text16(stmt, i);
                        if (value == IntPtr.Zero) throw new IOException("Cannot read a database value.");
                        fields[i] = Marshal.PtrToStringUni(value, sqlite3_column_bytes16(stmt, i) / 2);
                    }
                    result.Add(fields);
                }
                if (rc != Done) Check(rc);
                return result;
            }
            finally { sqlite3_finalize(stmt); }
        }

        internal void CheckIntegrity()
        {
            var rows = Exec("PRAGMA quick_check(1)");
            if (rows.Count != 1 || rows[0][0] != "ok") throw new IOException("SQLite integrity check failed.");
        }

        internal void Backup(string path, Action<Sqlite> verify)
        {
            string temp = Path.ChangeExtension(path, ".partial");
            using (new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
            using (var copy = new Sqlite(temp, true))
            {
                IntPtr job = sqlite3_backup_init(copy.handle, "main", handle, "main");
                if (job == IntPtr.Zero) throw new IOException("Could not start the backup.");
                var watch = Stopwatch.StartNew();
                int rc, end;
                try
                {
                    do
                    {
                        if (watch.Elapsed.TotalSeconds > 60) throw new IOException("Backup timed out.");
                        rc = sqlite3_backup_step(job, 512);
                        if (rc == 5 || rc == 6) Thread.Sleep(40);
                    } while (rc == 0 || rc == 5 || rc == 6);
                }
                finally { end = sqlite3_backup_finish(job); }
                if (rc != Done) copy.Check(rc);
                copy.Check(end);
                // The published backup must stand alone even when the source uses WAL.
                Target.Require(copy.Exec("PRAGMA journal_mode=DELETE")[0][0] == "delete",
                    "Could not create a standalone backup.");
                copy.CheckIntegrity();
            }
            using (var check = new Sqlite(temp)) verify(check);
            File.Move(temp, path);
        }
    }
}
