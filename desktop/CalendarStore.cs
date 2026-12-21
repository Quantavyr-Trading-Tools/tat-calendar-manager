using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace TatCalendar
{
    internal sealed class CalendarStore
    {
        internal readonly Target TargetDb;
        internal readonly DateTime Day, ReadAt;
        internal readonly List<Template> Rows;
        internal readonly Dictionary<long, string> Groups;
        internal readonly bool HasTradeSchedules;
        internal string NoActiveSchedulesMessage
        {
            get
            {
                return HasTradeSchedules
                    ? "No active trade schedules. Activate a trade schedule in TAT to save blackout dates."
                    : "No trade schedules configured. Create a trade schedule in TAT to save blackout dates.";
            }
        }
        internal readonly string Identity, WriteBlockReason;
        readonly string preview;
        readonly Ledger ledger;
        internal bool OwnershipVerified { get { return ledger != null; } }
        readonly Func<DateTime> clock;

        internal static DateTime NewYork()
        {
            return TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Eastern Standard Time");
        }

        internal CalendarStore(Target target, Func<DateTime> today)
        {
            TargetDb = target;
            clock = today;
            ReadAt = clock();
            Day = ReadAt.Date;
            using (target.Pin(out Identity))
            using (var db = new Sqlite(target.Database))
            {
                db.Exec("BEGIN");
                var inventory = Inventory.Read(db);
                Rows = inventory.Rows;
                Groups = inventory.Groups;
                HasTradeSchedules = inventory.HasTradeSchedules;
                WriteBlockReason = inventory.WriteBlockReason;
                try { ledger = new Ledger(target, Identity, Rows, Day); }
                catch (InvalidDataException ex) { WriteBlockReason = ex.Message; }
                catch (IOException) { WriteBlockReason = "Cannot read ownership records. Writing is disabled."; }
                catch (UnauthorizedAccessException) { WriteBlockReason = "Access to ownership records was denied."; }
                preview = Ledger.Snapshot(Rows);
            }
        }

        internal int Existing(DateTime date) { return Rows.Count(r => r.Dates.Contains(date)); }
        internal int Managed(DateTime date) { return Rows.Count(r => r.Owned.Contains(date)); }

        void Verify(Sqlite db, List<Template> expected, IEnumerable<DateTime> dates)
        {
            var inventory = Inventory.Read(db);
            Target.Require(inventory.WriteBlockReason == "", inventory.WriteBlockReason);
            Target.Require(inventory.Groups.OrderBy(g => g.Key).SequenceEqual(Groups.OrderBy(g => g.Key)),
                "Schedule groups changed. Reload from TAT and review the schedules.");
            var actual = inventory.Rows;
            Target.Require(actual.Count == expected.Count && actual.Zip(expected,
                (a, b) => a.Id == b.Id && a.GroupId == b.GroupId && a.Name == b.Name &&
                    a.GroupName == b.GroupName && a.Conflict == b.Conflict && a.Value == b.Value && a.Fingerprint == b.Fingerprint).All(x => x),
                "Trade schedules changed. Reload from TAT and review the schedules.");
            Target.Require(db.Exec(@"SELECT 1 FROM ScheduleTask WHERE Status='Working'
                AND (typeof(WindowEndTime)!='integer' OR WindowEndTime>=?) LIMIT 1", Day.Ticks).Count == 0,
                "A TAT task is running. Try again later.");
            // Only exact, known non-trade types are exempt. NOT IN alone would miss NULL.
            foreach (DateTime date in dates)
                Target.Require(db.Exec(@"SELECT 1 FROM ScheduleTask WHERE
                    (typeof(ScheduleType)!='text' OR ScheduleType COLLATE BINARY NOT IN ('EOD','Exit','System')) AND
                    (typeof(WindowStartTime)!='integer' OR (WindowStartTime>=? AND WindowStartTime<?)) LIMIT 1",
                    date.Ticks, date.Ticks + TimeSpan.TicksPerDay).Count == 0, "TAT has a trade task or an unclear task type or start time. Check " +
                    date.ToString("MMM d, yyyy", CultureInfo.InvariantCulture) + ".");
        }

#if CHECK_UI
        internal static Action<bool> CommitCheckpoint;

        internal string Save(SortedDictionary<DateTime, bool> selection)
        {
            return Save(selection, new HashSet<long>(Rows.Select(r => r.Id)));
        }

        internal string Save(SortedDictionary<DateTime, bool> selection, ISet<long> selectedIds)
        {
            return Save(selection, selectedIds, new CalendarDraft().PeriodEnd(Day));
        }

        // Fixtures must also reproduce historical, limited-schedule writes.
        internal string Save(SortedDictionary<DateTime, bool> selection, ISet<long> selectedIds, DateTime end)
        {
            var changes = new SortedDictionary<DateTime, ScheduleChanges>();
            foreach (var p in selection)
            {
                var rows = Rows.Where(r => selectedIds.Contains(r.Id));
                changes.Add(p.Key, new ScheduleChanges(
                    rows.Where(r => p.Value && !r.Dates.Contains(p.Key)).Select(r => r.Id),
                    rows.Where(r => !p.Value && r.Owned.Contains(p.Key)).Select(r => r.Id)));
            }
            return SaveDates(changes, selectedIds, end);
        }
#endif

        internal string Save(ChangeSet plan)
        {
            Target.Require(plan.Source == this && plan.CanApply && plan.Day == Day &&
                plan.Selected.SetEquals(Rows.Select(row => row.Id)),
                "The plan must cover all active trade schedules. Reload from TAT and review the plan.");
            return SaveDates(plan.Changes, plan.Selected, plan.End);
        }

        Sqlite ReserveWriter(IEnumerable<DateTime> dates)
        {
            // Hold the read lock until BEGIN IMMEDIATE succeeds. In rollback mode
            // a competing writer cannot leave a hot journal between the two opens.
            using (var read = new Sqlite(TargetDb.Database))
            {
                read.Exec("BEGIN");
                Verify(read, Rows, dates);
                var db = new Sqlite(TargetDb.Database, true);
                try
                {
                    db.Exec("PRAGMA foreign_keys=ON");
                    db.Exec("PRAGMA synchronous=FULL");
                    db.Exec("BEGIN IMMEDIATE");
                    return db;
                }
                catch { db.Dispose(); throw; }
            }
        }

        void CheckPeriod(IEnumerable<DateTime> dates, DateTime end)
        {
            var now = clock();
            Target.Require(now.Date == Day, "The New York date changed. Reload from TAT before saving.");
            // Leave room for SQLite's 1.5 s busy timeout during the final commit.
            Target.Require(now.TimeOfDay < TimeSpan.FromDays(1) - TimeSpan.FromSeconds(3),
                "The New York date is about to change. Reload from TAT after midnight and review the new save period.");
            Target.Require(CalendarDraft.ValidPeriodEnd(Day, end) &&
                dates.All(date => CalendarDraft.InPeriod(date, Day, end)),
                "Only future New York dates in the reviewed period can be saved.");
        }

        // Only write to the exact IDs and within the period approved in both dialogs.
        string SaveDates(SortedDictionary<DateTime, ScheduleChanges> selection, ISet<long> selectedIds, DateTime end)
        {
            Target.Require(WriteBlockReason == "", WriteBlockReason);
            Target.Require(Ledger.Snapshot(Rows) == preview, "The preview changed. Reload from TAT before saving.");
            var ids = new HashSet<long>(selectedIds);
            var selected = Rows.Where(r => ids.Contains(r.Id)).ToList();
            Target.Require(ids.Count > 0 && selected.Count == ids.Count, "Reload from TAT and review the schedules.");
            foreach (var row in selected)
                Target.Require(row.Conflict == "", "Trade schedule #" + row.Key + " cannot be changed. " + row.Conflict);
            selection = new SortedDictionary<DateTime, ScheduleChanges>(selection);
            CheckPeriod(selection.Keys, end);
            var byId = selected.ToDictionary(r => r.Id);
            Target.Require(selection.Count > 0, "Only dates with pending changes can be saved.");
            foreach (var p in selection)
            {
                var change = p.Value;
                Target.Require(change.Add.Count + change.Remove.Count > 0 &&
                    change.Add.All(key => ids.Contains(key) && !byId[key].Dates.Contains(p.Key)) &&
                    change.Remove.All(key => ids.Contains(key) && byId[key].Owned.Contains(p.Key)),
                    "Only dates with pending changes can be saved.");
            }
            var after = Rows.Select(r => !ids.Contains(r.Id) ? r : r.Change(
                selection.Where(p => p.Value.Add.Contains(r.Id)).Select(p => p.Key),
                new HashSet<DateTime>(selection.Where(p => p.Value.Remove.Contains(r.Id)).Select(p => p.Key)))).ToList();

            TargetDb.CheckWriter();
            string folder = TargetDb.StateRoot;
            Target.CheckPath(folder);
            Directory.CreateDirectory(folder);
            string guard = Path.Combine(folder, "write.lock");
            Target.CheckPath(guard);
            string id;
            using (TargetDb.Pin(out id))
            using (File.Open(guard, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                Target.Require(Identity == id && clock().Date == Day, "The date or database changed. Reload from TAT before saving.");
                ledger.CheckOriginal();
                string stem = Path.Combine(folder, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
                string backup = stem + ".db3.bak";
                string pending;
                bool commitAttempted = false;
                try
                {
                    using (var db = ReserveWriter(selection.Keys))
                    {
                        Verify(db, Rows, selection.Keys);
                        db.CheckIntegrity();
                        // Hold the writer reservation across the backup. SQLite backup
                        // requires a separate source connection outside the write transaction.
                        string baseline = ledger.Baseline(Rows);
                        using (var source = new Sqlite(TargetDb.Database))
                            source.Backup(backup, copy => Verify(copy, Rows, selection.Keys));
                        pending = ledger.Prepare(baseline, Rows, after);
                        TargetDb.CheckWriter();
                        CheckPeriod(selection.Keys, end);
                        int changed = 0;
                        for (int i = 0; i < Rows.Count; i++)
                        {
                            var row = Rows[i];
                            if (after[i].Value == row.Value) continue;
                            db.Exec(@"UPDATE OR ABORT ScheduleMaster SET TradeBlackoutDates=?
                                WHERE ScheduleMasterID=? AND ScheduleGroupID=? AND TradeBlackoutDates COLLATE BINARY IS ? AND " + Inventory.ActiveTrade,
                                after[i].Value, row.Id, row.GroupId, row.Value);
                            Target.Require(db.Changes == 1, "Schedule identity is ambiguous. Write cancelled.");
                            changed++;
                        }
                        Target.Require(changed > 0 && db.Total == changed, "Unexpected database changes. Write cancelled.");
                        Verify(db, after, selection.Keys);
#if CHECK_UI
                        if (CommitCheckpoint != null) CommitCheckpoint(false);
#endif
                        using (ledger.HoldPrepared(pending))
                        {
                            TargetDb.CheckWriter();
                            CheckPeriod(selection.Keys, end);
                            commitAttempted = true;
                            db.Exec("COMMIT");
                        }
#if CHECK_UI
                        if (CommitCheckpoint != null) CommitCheckpoint(true);
#endif
                    }
                    using (var verify = new Sqlite(TargetDb.Database))
                    {
                        verify.Exec("BEGIN");
                        Verify(verify, after, selection.Keys);
                        ledger.Confirm(pending, after);
                    }
                    return backup;
                }
                catch (Exception ex)
                {
                    if (commitAttempted) throw new IOException("Write unconfirmed. Reload from TAT and verify the database. " +
                        "Backup and ownership records are in " + folder, ex);
                    throw;
                }
            }
        }
    }
}
