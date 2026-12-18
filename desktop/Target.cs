using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace TatCalendar
{
    internal sealed class Target
    {
        internal readonly string Name, Database, StateRoot;
        readonly string localRoot, dashboardRoot;
        internal readonly bool Live;
        internal string FileName { get { return Path.GetFileName(Database); } }

        Target(string root, string folder, bool live)
        {
            localRoot = root;
            Live = live;
            Name = live ? "LIVE" : "TEST";
            Database = Path.Combine(folder, live ? "data.db3" : "test.db3");
            StateRoot = Path.Combine(root, "TAT Calendar Manager", Name);
            dashboardRoot = Path.Combine(root, "TAT-Calendar");
        }

        // A pre-existing dashboard claim cannot be imported safely. Only inspect
        // marker names. The local lock cannot arbitrate with unrelated software.
        internal void CheckWriter()
        {
            var candidates = Find(localRoot, Live);
            Require(candidates.Count == 1 && candidates[0].Database == Database,
                "The " + Name + " database is missing or ambiguous. Reload from TAT before saving.");
            CheckPath(dashboardRoot);
            if (!Directory.Exists(dashboardRoot)) return;
            string suffix = "-" + Name;
            foreach (string dir in Directory.GetDirectories(dashboardRoot))
            {
                if (!dir.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) continue;
                CheckPath(dir);
                foreach (string file in Directory.EnumerateFiles(dir))
                {
                    string name = Path.GetFileName(file);
                    Require(!name.Equals("config.json", StringComparison.OrdinalIgnoreCase) &&
                        !name.Equals("owned.json", StringComparison.OrdinalIgnoreCase),
                        "The TAT Dashboard may already manage " + Name + " blackout dates. " +
                        "Resolve ownership before writing.");
                }
            }
        }

        // Metadata only. File contents are opened after the user grants access.
        internal static List<Target> Find(string local, bool? selected = null)
        {
            var found = new List<Target>();
            Require(!String.IsNullOrWhiteSpace(local) && Path.IsPathRooted(local),
                "The local AppData directory is unavailable.");
            string root = Path.GetFullPath(local);
            string packages = Path.Combine(root, "Packages");
            CheckPath(packages);
            if (!Directory.Exists(packages)) return found;
            foreach (string package in Directory.GetDirectories(packages, "TradeAutomationToolbox_*"))
            {
                string folder = Path.Combine(package, "LocalState");
                CheckPath(folder);
                if (!Directory.Exists(folder)) continue;
                foreach (bool live in new[] { false, true })
                {
                    if (selected.HasValue && selected.Value != live) continue;
                    var candidate = new Target(root, folder, live);
                    CheckPath(candidate.Database);
                    if (File.Exists(candidate.Database)) found.Add(candidate);
                }
            }
            return found;
        }

        internal static void Require(bool ok, string error)
        {
            if (!ok) throw new InvalidDataException(error);
        }

        internal static void CheckPath(string path)
        {
            string root = Path.GetPathRoot(path);
            Require(!root.StartsWith(@"\\") && new DriveInfo(root).DriveType == DriveType.Fixed,
                "A local fixed drive is required.");
            var ancestors = new Stack<string>();
            for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent) ancestors.Push(dir.FullName);
            foreach (string ancestor in ancestors)
            {
                try
                {
                    Require((File.GetAttributes(ancestor) & FileAttributes.ReparsePoint) == 0,
                        "Linked paths are unsupported.");
                }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct FileInfoWin
        {
            public uint Attributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME Creation, Access, Write;
            public uint Volume, High, Low, Links, IndexHigh, IndexLow;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetFileInformationByHandle(SafeFileHandle file, out FileInfoWin info);

        static string Identity(FileStream file)
        {
            FileInfoWin info;
            Require(GetFileInformationByHandle(file.SafeFileHandle, out info) && info.Links == 1,
                "The database file or a sidecar cannot be identified uniquely.");
            return info.Volume.ToString("X8") + info.IndexHigh.ToString("X8") + info.IndexLow.ToString("X8")
                + info.Creation.dwHighDateTime.ToString("X8") + info.Creation.dwLowDateTime.ToString("X8");
        }

        internal FileStream Pin(out string id)
        {
            CheckPath(Database);
            foreach (string suffix in new[] { "-wal", "-shm", "-journal" })
            {
                string side = Database + suffix;
                CheckPath(side);
                if (!File.Exists(side)) continue;
                using (var file = File.Open(side, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    Identity(file);
            }
            var guard = File.Open(Database, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            try
            {
                id = Name + "-" + Identity(guard);
                return guard;
            }
            catch { guard.Dispose(); throw; }
        }
    }
}
