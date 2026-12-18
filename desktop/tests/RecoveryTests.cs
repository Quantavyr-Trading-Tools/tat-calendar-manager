#if CHECK_UI
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace TatCalendar
{
    internal static partial class Tests
    {
        static CalendarStore OpenFixture(Target target)
        {
            return new CalendarStore(target, () => Today);
        }

        static SortedDictionary<DateTime, bool> Choose(DateTime date, bool block)
        {
            return new SortedDictionary<DateTime, bool> { { date, block } };
        }

        static bool RecoveryChild()
        {
            var args = Environment.GetCommandLineArgs();
            if (args.Length != 3 || (args[1] != "before" && args[1] != "after" && args[1] != "hot")) return false;
            // Only create a new synthetic database below the test executable.
            string dir = "test-" + Guid.ParseExact(args[2], "N").ToString("N");
            string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, dir, "Recovery", args[1]);
            var target = Fixture(root).First();
            if (args[1] == "hot")
            {
                // Force dirty pages to disk, then exit without closing the writer.
                using (var db = new Sqlite(target.Database, true))
                {
                    db.Exec("CREATE TABLE Spill(Payload BLOB)");
                    db.Exec("PRAGMA journal_mode=DELETE");
                    db.Exec("PRAGMA synchronous=FULL");
                    db.Exec("PRAGMA cache_size=2");
                    db.Exec("BEGIN IMMEDIATE");
                    db.Exec("UPDATE ScheduleMaster SET TradeBlackoutDates=NULL");
                    db.Exec("INSERT INTO Spill VALUES(zeroblob(524288))");
                    Environment.Exit(73);
                }
            }
            OpenFixture(target).Save(Choose(First, true));
            CalendarStore.CommitCheckpoint = committed =>
            {
                if (committed == (args[1] == "after")) Environment.Exit(73);
            };
            OpenFixture(target).Save(Choose(Second, true));
            throw new Exception("Commit checkpoint was not reached");
        }

        static void CheckRecovery(string root)
        {
            var retryTarget = Fixture(Path.Combine(root, "LockRetry")).First();
            int swaps = 0;
            try
            {
                Ledger.BeforeReplace = delegate
                {
                    if (++swaps == 2) throw new IOException("Synthetic transient file lock", unchecked((int)0x80070497));
                };
                OpenFixture(retryTarget).Save(Choose(Second, true));
                Assert(swaps >= 3 && OpenFixture(retryTarget).Managed(Second) == 3 &&
                    Directory.GetFiles(retryTarget.StateRoot, "*.db3.bak").Length == 1,
                    "Retry only a locked ledger confirmation without repeating the transaction");
                swaps = 0;
                Ledger.BeforeReplace = path =>
                {
                    swaps++;
                    File.AppendAllText(path, "unexpected");
                    throw new IOException("Synthetic sharing violation", unchecked((int)0x80070020));
                };
                string beforeRetry = Values(retryTarget.Database);
                Block(() => OpenFixture(retryTarget).Save(Choose(Second, false)), "Changed ledger blocks retry");
                Assert(swaps == 1 && Values(retryTarget.Database) == beforeRetry,
                    "No replacement or database update after the original ledger changes");
            }
            finally { Ledger.BeforeReplace = null; }
            string id = Directory.GetParent(root).Name.Substring("test-".Length);
            foreach (string phase in new[] { "before", "after", "hot" })
            {
                var start = new ProcessStartInfo(typeof(Tests).Assembly.Location, phase + " " + id)
                {
                    UseShellExecute = false, CreateNoWindow = true
                };
                using (var child = Process.Start(start))
                {
                    child.WaitForExit();
                    Assert(child.ExitCode == 73, "Child process termination " + phase);
                }
                var target = Target.Find(Path.Combine(root, phase)).First();
                if (phase == "hot")
                {
                    byte[] journal = File.ReadAllBytes(target.Database + "-journal");
                    byte[] data = File.ReadAllBytes(target.Database);
                    bool stopped = false;
                    try { OpenFixture(target); }
                    catch (IOException error) { stopped = error.Message.Contains("recovery"); }
                    Assert(stopped, "Hot journal blocks read-only recovery");
                    Assert(data.SequenceEqual(File.ReadAllBytes(target.Database)) &&
                        journal.SequenceEqual(File.ReadAllBytes(target.Database + "-journal")), "No automatic rollback");
                    continue;
                }
                var current = Values(target.Database);
                var ledger = Path.Combine(target.StateRoot, "ownership.txt");
                var pending = File.ReadAllText(ledger);
                var store = OpenFixture(target);
                Assert(store.Managed(First) == 2 && store.Existing(First) == 3, "Manual and managed dates distinguished");
                int expected = phase == "after" ? 3 : 0;
                Assert(store.Managed(Second) == expected && store.Existing(Second) == expected, "Recovered ownership " + phase);
                Assert(Values(target.Database) == current && File.ReadAllText(ledger) == pending, "Opening does not replay the write");
                Alter(target, "UPDATE ScheduleMaster SET TradeBlackoutDates='2027-03-03' WHERE ScheduleMasterID=2");
                Assert(OpenFixture(target).WriteBlockReason.Length > 0, "Ambiguous commit blocks writes");
                Assert(File.ReadAllText(ledger) == pending, "Ambiguous evidence preserved");
                Alter(target, "UPDATE ScheduleMaster SET TradeBlackoutDates='" + current.Split('|')[1] + "' WHERE ScheduleMasterID=2");
                OpenFixture(target).Save(Choose(First, false));
                Assert(OpenFixture(target).Existing(First) == 1 && OpenFixture(target).Managed(Second) == expected,
                    "Resume after " + phase);
                File.AppendAllText(ledger, "!");
                var damaged = OpenFixture(target);
                Assert(damaged.WriteBlockReason.Length > 0, "Corrupt evidence blocks writes");
                var unknown = new ChangeSet(damaged, new CalendarDraft(), new CalendarCatalog(), damaged.Day);
                Assert(!damaged.OwnershipVerified && !unknown.CanApply && unknown.Preserved == 0 &&
                    unknown.Changes.Count == 0, "Unknown ownership has no inferred manual dates or deltas");
            }

            var files = Fixture(Path.Combine(root, "Replacement"));
            string existing = Path.Combine(root, "existing.bak");
            File.WriteAllText(existing, "existing");
            using (var source = new Sqlite(files[0].Database))
            {
                Block(() => source.Backup(existing, copy => copy.CheckIntegrity()), "Existing backup destination rejected");
                string invalid = Path.Combine(root, "bad.db3.bak");
                Block(() => source.Backup(invalid, copy => { throw new InvalidDataException(); }), "Backup verification failed");
                Assert(!File.Exists(invalid) && File.Exists(Path.ChangeExtension(invalid, ".partial")), "Unverified backup remains temporary");
            }
            Assert(File.ReadAllText(existing) == "existing", "Existing file unchanged");
            foreach (var target in files)
            {
                if (target.Live) Alter(target, "PRAGMA journal_mode=WAL");
                var invalid = OpenFixture(target);
                invalid.Rows[0].Owned.Add(First);
                Block(() => invalid.Save(Choose(First, false)), "Modified preview ownership");
                var store = OpenFixture(target);
                Directory.CreateDirectory(target.StateRoot);
                using (File.Open(Path.Combine(target.StateRoot, "write.lock"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                    Block(() => store.Save(Choose(First, true)), "Another writer holds the lock");
                store.Save(Choose(First, true));
                var next = new CalendarStore(target, () => First);
                Assert(next.Managed(First) == 0 && next.Existing(First) == 3, "Current date cannot be unblocked");
                var old = OpenFixture(target);
                OpenFixture(target).Save(Choose(Second, true));
                OpenFixture(target).Save(Choose(Second, false));
                Block(() => old.Save(Choose(First, false)), "Stale preview even after values return");
                var approved = OpenFixture(target);
                File.Move(target.Database, target.Database + ".old");
                File.Copy(target.Database + ".old", target.Database);
                Block(() => approved.Save(Choose(First, false)), "Database replaced after preview");
                Assert(OpenFixture(target).WriteBlockReason.Length > 0, "Database replaced before preview");
                Assert(Values(target.Database) == Values(target.Database + ".old"), "Replacement database unchanged");
                string path = Path.Combine(target.StateRoot, "ownership.txt");
                File.Move(path, path + ".old");
                Assert(OpenFixture(target).WriteBlockReason.Length > 0, "Backups exist without ownership records");
            }

            var changed = Fixture(Path.Combine(root, "TemplateIdentity")).First();
            Alter(changed, "ALTER TABLE ScheduleMaster ADD COLUMN Strategy");
            Alter(changed, "UPDATE ScheduleMaster SET Strategy='Synthetic strategy' WHERE ScheduleMasterID=2");
            var preview = OpenFixture(changed);
            Alter(changed, "UPDATE ScheduleMaster SET Strategy='Different strategy' WHERE ScheduleMasterID=2");
            Block(() => preview.Save(Choose(First, true)), "Same schedule ID with changed strategy");
            OpenFixture(changed).Save(Choose(First, true));
            Assert(!File.ReadAllText(Path.Combine(changed.StateRoot, "ownership.txt")).Contains("Different strategy"),
                "No plaintext strategy in ownership records");
            string original = Values(changed.Database);
            var removal = OpenFixture(changed);
            Alter(changed, "UPDATE ScheduleMaster SET Strategy=CAST(Strategy AS BLOB) WHERE ScheduleMasterID=2");
            Block(() => removal.Save(Choose(First, false)), "Changed data type before removal");
            Assert(OpenFixture(changed).WriteBlockReason.Length > 0, "Changed schedule no longer matches ownership identity");
            Assert(Values(changed.Database) == original, "Changed schedule keeps its blackouts");
        }
    }
}
#endif
