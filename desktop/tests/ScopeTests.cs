#if CHECK_UI
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TatCalendar
{
    internal static partial class Tests
    {
        static void CheckScope(string root)
        {
            var catalog = new CalendarCatalog();
            var draft = new CalendarDraft(root, false);
            foreach (var key in draft.Rules.Keys.ToArray()) draft.Rules[key] = false;
            draft.Overrides[First] = true;
            draft.Overrides[Second] = true;

            var target = Fixture(Path.Combine(root, "NamedInventory")).First();
            Alter(target, "ALTER TABLE ScheduleMaster ADD COLUMN ScheduleName TEXT");
            Alter(target, "UPDATE ScheduleMaster SET ScheduleName='Call Spread', ScheduleGroupID=0 WHERE ScheduleMasterID=2");
            Alter(target, "CREATE TABLE ScheduleGroup(ScheduleGroupID,ScheduleGroupName)");
            Alter(target, "INSERT INTO ScheduleGroup VALUES(0,'Index spreads'),(1,'Income trades'),(99,'Empty group')");
            Alter(target, "DELETE FROM Settings");
            Alter(target, "UPDATE ScheduleMaster SET TradeExactDates='2027-02-01' WHERE ScheduleMasterID=4");
            var snapshot = OpenFixture(target);
            Assert(snapshot.Rows.Select(row => row.Id).SequenceEqual(new long[] { 1, 2, 4 }) &&
                snapshot.Groups.Keys.OrderBy(id => id).SequenceEqual(new long[] { 0, 1, 4, 99 }),
                "Inventory includes multiple groups and excludes inactive and system schedules");
            Assert(snapshot.Groups[99] == "Empty group" && snapshot.Rows[1].Name == "Call Spread" &&
                snapshot.Rows[1].GroupName == "Index spreads", "Labels come from the inventory");
            Assert(snapshot.Rows[2].Conflict.Contains("TradeExactDates"), "Inventory exposes conflicting schedules");
            var all = new ChangeSet(snapshot, draft, catalog, Today);
            Assert(!all.CanApply && !all.PreviouslyLimited && all.Selected.SetEquals(new long[] { 1, 2, 4 }) &&
                all.Block.Contains("#4") && all.Block.Contains("TradeExactDates"), "A conflicting schedule blocks the entire plan");
            Block(() => snapshot.Save(all.Changes, all.Selected, all.End), "Conflicting schedules cannot be silently skipped");
            Block(() => snapshot.Save(Choose(First, true), new HashSet<long>()), "Empty confirmed scope rejected");
            Block(() => snapshot.Save(Choose(First, true), new HashSet<long> { 2, 999 }), "Unknown schedule rejected");

            draft.Scope = ScopeMode.Groups;
            draft.GroupIds.UnionWith(new long[] { 0, 99, 123 });
            var groups = new ChangeSet(snapshot, draft, catalog, Today);
            Assert(groups.PreviouslyLimited && !groups.CanApply && groups.Selected.SetEquals(all.Selected) &&
                groups.Block == all.Block, "Legacy group choices cannot hide a conflict in another group");
            Block(() => snapshot.Save(groups.Changes, groups.Selected, groups.End), "All reviewed IDs include the conflicting schedule");
            Alter(target, "UPDATE ScheduleMaster SET TradeExactDates=NULL WHERE ScheduleMasterID=4");
            snapshot = OpenFixture(target);
            groups = new ChangeSet(snapshot, draft, catalog, Today);
            Assert(groups.CanApply && groups.Selected.SetEquals(all.Selected) &&
                groups.Affected[First].SequenceEqual(new long[] { 2, 4 }),
                "Empty and missing legacy groups do not limit the review or replace manual entries");
            var partial = new ChangeSet(snapshot, draft, catalog, Today);
            partial.Selected.Remove(4);
            Block(() => snapshot.Save(partial), "The application cannot save a subset of active schedules");
            Alter(target, "UPDATE ScheduleGroup SET ScheduleGroupName='Renamed' WHERE ScheduleGroupID=0");
            Block(() => snapshot.Save(groups.Changes, groups.Selected, groups.End), "Group rename invalidates the preview");

            // Recreate historical writes with explicit recipient IDs. The store must never expand them.
            snapshot = OpenFixture(target);
            var groupZero = new HashSet<long>(snapshot.Rows.Where(row => row.GroupId == 0).Select(row => row.Id));
            Alter(target, "INSERT INTO Settings VALUES(NULL),(1),(99)");
            snapshot.Save(new SortedDictionary<DateTime, bool> { { First, true }, { Second, true } }, groupZero);
            Assert(Values(target.Database) == "2026-12-10,2027-01-01|2027-01-01,2027-01-27|-|-|-",
                "Explicit group IDs do not expand when Settings rows change");
            snapshot = OpenFixture(target);
            snapshot.Save(Choose(Second, true), new HashSet<long> { 1 });
            string before = Values(target.Database);
            Assert(before == "2026-12-10,2027-01-01,2027-01-27|2027-01-01,2027-01-27|-|-|-",
                "An explicit single schedule write leaves the other schedules unchanged");

            draft.Scope = ScopeMode.Templates;
            draft.TemplateIds.UnionWith(new long[] { 1, 3 });
            draft.Overrides[First] = false;
            draft.Save();
            draft = new CalendarDraft(root, false);
            snapshot = OpenFixture(target);
            var templates = new ChangeSet(snapshot, draft, catalog, Today);
            Assert(templates.PreviouslyLimited && templates.CanApply && templates.Scope == "All active schedules" &&
                templates.Selected.SetEquals(all.Selected) && templates.ChangedTemplates.SetEquals(new long[] { 2, 4 }) &&
                templates.Preserved == 1 && templates.Changes.Count == 2 &&
                !templates.Changes[First] && templates.Affected[First].Single() == 2 &&
                templates.Changes[Second] && templates.Affected[Second].Single() == 4,
                "A saved limited draft exposes additions and managed removals beyond its former selection");
            Assert(Values(target.Database) == before && draft.Scope == ScopeMode.Templates &&
                draft.TemplateIds.SetEquals(new long[] { 1, 3 }), "Preview leaves TAT and the legacy draft intact");
            draft.CheckCurrent();
            Alter(target, "INSERT INTO ScheduleMaster VALUES(6,-15,1,'Trade',NULL,NULL,'New schedule')");
            Block(() => snapshot.Save(templates.Changes, templates.Selected, templates.End), "New schedule invalidates an approved inventory");
            snapshot = OpenFixture(target);
            Assert(snapshot.Groups.ContainsKey(-15) && snapshot.Rows.Any(row => row.Id == 6) &&
                String.IsNullOrEmpty(snapshot.WriteBlockReason) && Values(target.Database) == before + "|-",
                "Newly discovered schedule and prior data remain unchanged after a stale save");
            templates = new ChangeSet(snapshot, draft, catalog, Today);
            Alter(target, "DELETE FROM ScheduleMaster WHERE ScheduleMasterID=4");
            Block(() => snapshot.Save(templates.Changes, templates.Selected, templates.End),
                "Unowned schedule removal invalidates an approved inventory");
            snapshot = OpenFixture(target);
            templates = new ChangeSet(snapshot, draft, catalog, Today);
            Assert(templates.PreviouslyLimited && templates.CanApply && templates.Selected.SetEquals(new long[] { 1, 2, 6 }) &&
                templates.Affected[First].Single() == 2 && templates.Affected[Second].Single() == 6,
                "Fresh review includes the new schedule and excludes the deleted one");
            before = Values(target.Database);
            var backup = snapshot.Save(templates.Changes, templates.Selected, templates.End);
            snapshot = OpenFixture(target);
            Assert(Values(backup) == before && snapshot.Existing(First) == 1 && snapshot.Managed(First) == 0 &&
                snapshot.Rows.Single(row => row.Id == 1).Dates.Contains(First) && snapshot.Managed(Second) == 3 &&
                !new ChangeSet(snapshot, draft, catalog, Today).CanApply,
                "Saving the reviewed plan preserves manual dates, backs up prior data and reconciles every active schedule");
            Alter(target, "DELETE FROM ScheduleMaster WHERE ScheduleMasterID=2");
            Assert(OpenFixture(target).WriteBlockReason.Length > 0, "Lost ownership from a removed schedule blocks writing");

            var empty = Fixture(Path.Combine(root, "FreshInstall")).First();
            Alter(empty, "DELETE FROM ScheduleMaster");
            Alter(empty, "DELETE FROM Settings");
            snapshot = OpenFixture(empty);
            Assert(snapshot.Rows.Count == 0 && snapshot.Groups.Count == 0 && snapshot.WriteBlockReason == "",
                "Fresh database with empty settings and no schedules can be read");
            var emptyPlan = new ChangeSet(snapshot, draft, catalog, Today);
            Assert(!emptyPlan.CanApply && emptyPlan.Desired[Second], "Empty database still supports calendar planning");
            Alter(empty, "DROP TABLE Settings");
            Alter(empty, "INSERT INTO ScheduleMaster VALUES(7,0,1,'Trade',NULL,NULL)");
            Assert(OpenFixture(empty).Rows.Count == 1 && OpenFixture(empty).WriteBlockReason.Length > 0,
                "Absent settings schema leaves inventory visible with writes disabled");
            Alter(empty, "CREATE TABLE Settings(Unrelated)");
            snapshot = OpenFixture(empty);
            snapshot.Save(Choose(First, true), new HashSet<long> { 7 });
            Assert(OpenFixture(empty).Managed(First) == 1, "An active group setting column is unnecessary");
        }
    }
}
#endif
