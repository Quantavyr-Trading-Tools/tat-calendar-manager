#if CHECK_UI
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TatCalendar
{
    internal static partial class Tests
    {
        static void CheckPeriod(string root)
        {
            var catalog = new CalendarCatalog();
            var draft = new CalendarDraft();
            foreach (int days in new[] { -1, 0, 29, 31, 91, 181, 366, Int32.MaxValue })
                Block(() => draft.PeriodDays = days, "Reject unsupported period " + days);
            Assert(draft.PeriodDays == 90 && draft.PeriodEnd(DateTime.MaxValue.AddDays(-2)) == DateTime.MaxValue.Date,
                "Invalid values leave the default intact and the end date cannot overflow");
            foreach (int days in new[] { 30, 90, 180, 365 })
            {
                draft.PeriodDays = days;
                var day = Today.AddHours(18);
                DateTime end = Today.AddDays(days);
                var plan = new ChangeSet(null, draft, catalog, day);
                var expected = catalog.Series.Where(s => draft.Rules[s.Key]).SelectMany(s => s.Dates)
                    .Where(d => d > Today && d <= end).Distinct().OrderBy(d => d);
                Assert(plan.Day == Today && plan.End == end && plan.Desired.Keys.All(plan.InPeriod) &&
                    plan.Desired.Where(p => p.Value).Select(p => p.Key).SequenceEqual(expected),
                    "Recurring rules respect the rolling period " + days);
            }

            var legacyRoot = Path.Combine(root, "Legacy");
            string folder = Path.Combine(legacyRoot, "TAT Calendar Manager", "Drafts");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "test.txt");
            const string v1 = "TAT Calendar Draft 1 test\nGroups\n0,4\n2\n" +
                "closed=1,cpi=0,decision=1,first=0,jobs=0,short=0,strategy=0\n2027-01-02=1\n2027-09-14=0";
            File.WriteAllText(path, v1);
            var legacy = new CalendarDraft(legacyRoot, false);
            var original = new ChangeSet(null, legacy, catalog, Today);
            var distant = new DateTime(2027, 9, 14);
            Assert(legacy.PeriodDays == 90 && original.PreviouslyLimited && original.Desired[First.AddDays(1)] &&
                !original.Desired.ContainsKey(distant) && File.ReadAllText(path) == v1,
                "Opening v1 uses 90 days and retains dormant overrides without migrating the file");
            legacy.RestoreDefaults(Today);
            legacy.PeriodDays = 180;
            legacy.Save();
            var migrated = new CalendarDraft(legacyRoot, false);
            Assert(File.ReadAllText(path).StartsWith("TAT Calendar Draft 2 test 180\n") &&
                migrated.PeriodDays == 180 && migrated.Scope == ScopeMode.Groups &&
                migrated.GroupIds.SetEquals(new long[] { 0, 4 }) && migrated.TemplateIds.SetEquals(new long[] { 2 }) &&
                migrated.Overrides.Count == 1 && !migrated.Overrides[distant],
                "The next local save preserves legacy selections and dormant overrides in v2");
            migrated.PeriodDays = 365;
            migrated.Rules["first"] = true;
            Assert(!migrated.Plan(catalog, Today)[distant], "Expanding restores the dormant manual override");
            migrated.Save();
            var concurrent = new CalendarDraft(legacyRoot, false);
            concurrent.PeriodDays = 30;
            concurrent.Save();
            Block(() => { using (migrated.HoldCurrent()) { } }, "A period-only edit invalidates a reviewed draft");

            var target = Fixture(Path.Combine(root, "Boundaries")).First();
            DateTime tomorrow = Today.AddDays(1), last = Today.AddDays(30), next = last.AddDays(1);
            DateTime custom = next.AddDays(1), far = Today.AddDays(220);
            var ids = new HashSet<long> { 2 };
            var store = OpenFixture(target);
            foreach (var invalid in new[] { Today, Today.AddDays(-1), last.AddTicks(1), next, Today.AddDays(366) })
                Block(() => store.Save(Choose(tomorrow, true), ids, invalid), "Reject an invalid period end " + invalid);
            foreach (var invalid in new[] { Today.AddDays(-1), Today, tomorrow.AddHours(1), next })
                Block(() => store.Save(Choose(invalid, true), ids, last), "Reject an invalid date " + invalid);
            Assert(!Directory.Exists(target.StateRoot), "Invalid periods never reach the backup or ownership writer");

            // Legacy rows contain manual dates and two owned, off-catalog dates beyond a short review.
            Alter(target, "UPDATE ScheduleMaster SET TradeBlackoutDates='2026-12-18,2027-01-01,2027-01-18' WHERE ScheduleMasterID=1");
            Assert(!catalog.On(custom).Any() && !catalog.On(far).Any(), "Test dates outside the event series");
            OpenFixture(target).Save(new SortedDictionary<DateTime, bool> { { custom, true }, { far, true } }, ids, Today.AddDays(365));
            draft = new CalendarDraft { PeriodDays = 30 };
            foreach (string key in draft.Rules.Keys.ToArray()) draft.Rules[key] = false;
            foreach (DateTime date in new[] { Today, tomorrow, last, next }) draft.Overrides[date] = true;
            Func<ChangeSet> review = () => new ChangeSet(OpenFixture(target), draft, catalog, Today);
            var shortPlan = review();
            Assert(shortPlan.End == last && shortPlan.Preserved == 1 && shortPlan.Changes.Keys.SequenceEqual(new[] { tomorrow, last }) &&
                shortPlan.Desired.Keys.All(shortPlan.InPeriod) && shortPlan.Affected.Keys.All(shortPlan.InPeriod),
                "Review starts tomorrow, includes day 30 and excludes later manual, managed and planned dates");
            string before = Values(target.Database);
            var mixed = Choose(tomorrow, true);
            mixed.Add(custom, false);
            Block(() => shortPlan.Source.Save(mixed, shortPlan.Selected, shortPlan.End),
                "An out-of-period removal invalidates the whole write");
            Assert(Values(target.Database) == before, "Mixed invalid writes leave every row unchanged");
            shortPlan.Source.Save(shortPlan.Changes, shortPlan.Selected, shortPlan.End);
            store = OpenFixture(target);
            Assert(store.Managed(tomorrow) == 3 && store.Managed(last) == 3 && store.Existing(Today) == 1 &&
                store.Existing(next) == 1 && store.Managed(custom) == 1 && store.Managed(far) == 1 && !review().CanApply,
                "Both boundaries are saved while future ownership and manual dates survive");

            draft.PeriodDays = 90;
            var expanded = review();
            Assert(expanded.Preserved == 2 && expanded.Changes.Count == 2 && expanded.Changes[next] &&
                !expanded.Changes[custom] && expanded.Affected[custom].Single() == 2 && !expanded.Desired.ContainsKey(far),
                "Expansion exposes a dormant addition and only the newly included custom removal");
            expanded.Source.Save(expanded.Changes, expanded.Selected, expanded.End);
            draft.PeriodDays = 30;
            draft.Overrides.Clear();
            var reduced = review();
            Assert(reduced.Changes.Keys.SequenceEqual(new[] { tomorrow, last }) && reduced.Changes.Values.All(add => !add),
                "Shrinking only proposes removals within the new window");
            reduced.Source.Save(reduced.Changes, reduced.Selected, reduced.End);
            store = OpenFixture(target);
            Assert(store.Existing(tomorrow) == 0 && store.Existing(last) == 0 && store.Existing(custom) == 0 &&
                store.Managed(far) == 1 && store.Existing(next) == 3 && store.Managed(next) == 2 && store.Existing(First) == 1,
                "Shrinking preserves later managed and manual dates after an in-period save");
            var rolling = new ChangeSet(new CalendarStore(target, () => tomorrow), draft, catalog, tomorrow);
            Assert(rolling.End == next && rolling.Changes.Count == 1 && !rolling.Changes[next] &&
                rolling.Affected[next].SequenceEqual(new long[] { 2, 4 }),
                "The next New York day brings exactly one new date into review");

            Func<int> backups = () => Directory.EnumerateFiles(target.StateRoot, "*.db3.bak").Count();
            int previous = backups();
            var midnight = new CalendarStore(target, () => backups() == previous ? Today : tomorrow);
            before = Values(target.Database);
            Block(() => midnight.Save(Choose(last, true), ids, last), "A New York rollover during backup blocks the update");
            Assert(backups() == previous + 1 && Values(target.Database) == before && OpenFixture(target).Managed(far) == 1,
                "The interrupted transaction preserves the database and resolves prior ownership");
            DateTime now = Today.AddHours(22);
            var late = new CalendarStore(target, () => now);
            try
            {
                CalendarStore.CommitCheckpoint = committed => { if (!committed) now = tomorrow.AddSeconds(-1); };
                Block(() => late.Save(Choose(last, true), ids, last), "Do not enter COMMIT during the midnight guard");
                Assert(Values(target.Database) == before && OpenFixture(target).Managed(far) == 1,
                    "A late rollback preserves future dates and ownership");
            }
            finally { CalendarStore.CommitCheckpoint = null; }
        }
    }
}
#endif
