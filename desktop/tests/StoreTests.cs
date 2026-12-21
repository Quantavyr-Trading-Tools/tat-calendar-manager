using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TatCalendar
{
    internal static partial class Tests
    {
        static readonly DateTime Today = new DateTime(2026, 12, 18);
        static readonly DateTime First = new DateTime(2027, 1, 1), Second = new DateTime(2027, 1, 27);
        static int checks;
        static void Assert(bool ok, string name)
        {
            if (!ok) throw new Exception("Check failed: " + name);
            checks++;
        }

        static void Block(Action test, string name)
        {
            try { test(); }
            catch (IOException) { checks++; return; }
            catch (InvalidDataException) { checks++; return; }
            throw new Exception("Operation should have been blocked: " + name);
        }

        static List<Target> Fixture(string root)
        {
            var folder = Path.Combine(root, "Packages", "TradeAutomationToolbox_Fixture", "LocalState");
            Directory.CreateDirectory(folder);
            foreach (string name in new[] { "test.db3", "data.db3" })
            {
                string path = Path.Combine(folder, name);
                using (File.Open(path, FileMode.CreateNew)) { }
                using (var db = new Sqlite(path, true))
                {
                    db.Exec("CREATE TABLE Settings(LastScheduleGroupID)");
                    db.Exec("INSERT INTO Settings VALUES(1)");
                    db.Exec(@"CREATE TABLE ScheduleMaster(ScheduleMasterID INTEGER PRIMARY KEY, ScheduleGroupID,
                        IsActive,ScheduleType,TradeBlackoutDates,TradeExactDates)");
                    db.Exec(@"INSERT INTO ScheduleMaster VALUES
                        (1,1,1,'Trade','2026-12-10,2027-01-01',NULL),
                        (2,1,1,'Trade',NULL,NULL),(3,1,0,'Trade',NULL,NULL),
                        (4,4,1,'Trade',NULL,NULL),(5,1,1,'Exit',NULL,NULL)");
                    db.Exec("CREATE TABLE ScheduleTask(ScheduleType,WindowStartTime,WindowEndTime,Status)");
                    db.Exec("INSERT INTO ScheduleTask VALUES('EOD',0,1,'Waiting')");
                }
            }
            return Target.Find(root);
        }

        static string Values(string path)
        {
            using (var db = new Sqlite(path))
                return String.Join("|", db.Exec("SELECT TradeBlackoutDates FROM ScheduleMaster ORDER BY ScheduleMasterID")
                    .Select(x => x[0] ?? "-"));
        }

        static void Alter(Target target, string sql)
        {
            using (var db = new Sqlite(target.Database, true)) db.Exec(sql);
        }

        static void CheckDailyTasks(string root)
        {
            var target = Fixture(root).First(t => !t.Live);
            var changes = new SortedDictionary<DateTime, bool> { { First, true }, { Second, true } };
            var reviewed = new CalendarStore(target, () => Today);
            foreach (string type in new[] { "NULL", "7", "X'454F44'", "''", "'   '", "'trade'", "' Trade '",
                "'Trade'||char(9)", "'Unknown'", "'EOD '" })
            {
                using (var db = new Sqlite(target.Database, true))
                    db.Exec("INSERT INTO ScheduleTask VALUES(" + type + ",?,?,'Waiting')",
                        Second.Ticks, Second.AddHours(1).Ticks);
                byte[] before = File.ReadAllBytes(target.Database);
                Block(() => reviewed.Save(changes), "An unclear waiting task blocks both dates: " + type);
                Assert(File.ReadAllBytes(target.Database).SequenceEqual(before) &&
                    !File.Exists(Path.Combine(target.StateRoot, "ownership.txt")) &&
                    !Directory.EnumerateFiles(target.StateRoot, "*.db3.bak").Any(),
                    "Unclear tasks block changes before backup or ownership updates");
                Alter(target, "DELETE FROM ScheduleTask WHERE WindowStartTime=" + Second.Ticks);
            }

            using (var db = new Sqlite(target.Database, true))
                db.Exec(@"INSERT INTO ScheduleTask VALUES
                    ('EOD',?,0,'Waiting'),('Exit',?,0,'Waiting'),('System',?,0,'Waiting'),
                    ('Trade',?,0,'Waiting'),(NULL,?,0,'Waiting')",
                    First.Ticks, First.Ticks, Second.Ticks, First.AddTicks(-1).Ticks, Second.AddDays(1).Ticks);
            reviewed.Save(changes);
            var saved = new CalendarStore(target, () => Today);
            using (var db = new Sqlite(target.Database))
                Assert(saved.Managed(First) == 2 && saved.Managed(Second) == 3 &&
                    db.Exec("SELECT 1 FROM ScheduleTask WHERE Status='Waiting'").Count == 6,
                    "Known system tasks and tasks on adjacent days remain untouched and do not block the save");
        }

        static void CheckStore(string root)
        {
            var files = Fixture(root);
            Assert(files.Count == 2 && !files[0].Live && files[1].Live, "TEST and LIVE instances");
            foreach (var target in files)
            {
                Func<CalendarStore> read = () => new CalendarStore(target, () => Today);
                string db = target.Database;
                string other = files.Single(t => t != target).Database;
                string initial = Values(db), untouched = Values(other);
                var state = read();
                Assert(state.Rows.Count == 3 && state.Existing(First) == 1 && state.Managed(First) == 0, "Existing manual blackout");
                Assert(!Directory.Exists(target.StateRoot), "Read creates no ownership state");
                var block = new SortedDictionary<DateTime, bool> { { First, true }, { Second, true } };
                string legacy = Path.Combine(root, "TAT-Calendar", "fixture-" + target.Name.ToLowerInvariant());
                Directory.CreateDirectory(legacy);
                foreach (var marker in new[] { "config.json", "owned.json" })
                {
                    string flag = Path.Combine(legacy, marker);
                    File.WriteAllText(flag, "{}");
                    files.Single(t => t != target).CheckWriter();
                    Block(() => state.Save(block), "Existing calendar writer");
                    Assert(Values(db) == initial && !Directory.Exists(target.StateRoot), "No competing write");
                    File.Delete(flag);
                }
                Block(() => state.Save(new SortedDictionary<DateTime, bool> { { Today, true } }), "Current date");
                Block(() => state.Save(new SortedDictionary<DateTime, bool> { { First, false } }), "Remove a manual blackout");
                var backup = state.Save(block);
                Assert(Values(backup) == initial, "Backup contains previous data");
                Assert(Values(db) == "2026-12-10,2027-01-01,2027-01-27|2027-01-01,2027-01-27|-|2027-01-01,2027-01-27|-", "Only active trade schedules");
                Assert(Values(other) == untouched, "Other instance unchanged");
                Block(() => state.Save(block), "Stale preview");
                state = read();
                Assert(state.Managed(First) == 2 && state.Managed(Second) == 3, "Blackout ownership");
                var clear = new SortedDictionary<DateTime, bool> { { First, false }, { Second, false } };
                state.Save(clear);
                Assert(Values(db) == "2026-12-10,2027-01-01||-||-", "Manual blackout preserved");
                using (var check = new Sqlite(db))
                    Assert(check.Exec("SELECT * FROM ScheduleTask").Single()[3] == "Waiting", "Daily tasks unchanged");
                var snapshot = read();
                string before = Values(db);
                Alter(target, "UPDATE ScheduleMaster SET TradeBlackoutDates='2027-02-01' WHERE ScheduleMasterID=2");
                Block(() => snapshot.Save(block), "Concurrent modification");
                Alter(target, "UPDATE ScheduleMaster SET TradeBlackoutDates='' WHERE ScheduleMasterID=2");
                var date = Today;
                snapshot = new CalendarStore(target, () => date);
                date = date.AddDays(1);
                Block(() => snapshot.Save(block), "New York date changed");
                foreach (var test in new[] {
                    new[] { "UPDATE ScheduleMaster SET TradeExactDates='2027-03-10'", "UPDATE ScheduleMaster SET TradeExactDates=NULL" },
                    new[] { "CREATE TRIGGER side AFTER UPDATE ON ScheduleMaster BEGIN DELETE FROM ScheduleTask; END", "DROP TRIGGER side" },
                    new[] { "INSERT INTO ScheduleTask VALUES('Trade',0,NULL,'Working')", "DELETE FROM ScheduleTask WHERE ScheduleType='Trade'" },
                    new[] { "INSERT INTO ScheduleTask VALUES('Trade'," + First.Ticks + ",0,'Waiting')", "DELETE FROM ScheduleTask WHERE ScheduleType='Trade'" },
                    new[] { "UPDATE ScheduleMaster SET TradeBlackoutDates='bad' WHERE ScheduleMasterID=2", "UPDATE ScheduleMaster SET TradeBlackoutDates='' WHERE ScheduleMasterID=2" }
                })
                {
                    Alter(target, test[0]);
                    Block(() => read().Save(block), test[0]);
                    Alter(target, test[1]);
                    Assert(Values(db) == before, "Database unchanged");
                }
                // A constraint violation in the second row must roll back the first update.
                Alter(target, "CREATE UNIQUE INDEX onlyone ON ScheduleMaster(IsActive) WHERE TradeBlackoutDates LIKE '%2027-01-27%'");
                Block(() => read().Save(block), "Transaction rejected");
                Assert(Values(db) == before, "Rollback");
                Alter(target, "DROP INDEX onlyone");
                read().Save(block);
                Alter(target, "UPDATE ScheduleMaster SET TradeBlackoutDates='' WHERE ScheduleMasterID=2");
                Assert(read().WriteBlockReason.Length > 0, "Ownership changed outside the app");
            }
        }

        [STAThread]
        public static void Main()
        {
#if CHECK_UI
            if (RecoveryChild()) return;
#endif
            var root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                CheckStore(Path.Combine(root, "Local ä"));
                CheckDailyTasks(Path.Combine(root, "DailyTasks"));
#if CHECK_UI
                CheckRecovery(Path.Combine(root, "Recovery"));
                CheckStorageFaults(Path.Combine(root, "Faults"));
                CheckExpired(Path.Combine(root, "Expired"));
                CheckDraft(Path.Combine(root, "Draft"));
                CheckCalendarFeeds(Path.Combine(root, "Feeds"));
                CheckPeriod(Path.Combine(root, "Period"));
                CheckStrategies(Path.Combine(root, "Strategies"));
                CheckScope(Path.Combine(root, "Scope"));
                CheckScheduleState(Path.Combine(root, "ScheduleState"));
                CheckUpgrade(Path.Combine(root, "Upgrade"));
                CheckUi(Path.Combine(root, "Calendar"));
#endif
                Console.WriteLine("OK: " + checks + " checks with synthetic TAT files.");
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                Environment.ExitCode = 1;
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }
}
