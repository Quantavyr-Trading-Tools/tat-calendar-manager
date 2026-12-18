#if CHECK_UI
using System;
using System.IO;
using System.Linq;

namespace TatCalendar
{
    internal static partial class Tests
    {
        static void CheckScheduleState(string root)
        {
            var target = Fixture(root).First();
            var draft = new CalendarDraft();
            var catalog = new CalendarCatalog();
            Func<ChangeSet> review = () => new ChangeSet(OpenFixture(target), draft, catalog, Today);

            Alter(target, "DELETE FROM Settings");
            Alter(target, "DELETE FROM ScheduleMaster WHERE ScheduleType='Trade'");
            Alter(target, "INSERT INTO ScheduleTask VALUES('Trade',0,1,'Waiting')");
            var fresh = review();
            Assert(!fresh.Source.HasTradeSchedules && fresh.Source.Groups.Count == 1 && fresh.Source.Rows.Count == 0 &&
                !fresh.CanApply && fresh.Block.StartsWith("No trade schedules configured.") && fresh.Desired[First],
                "Exit schedules and daily tasks alone allow planning but do not count as trade schedules");

            Alter(target, "INSERT INTO ScheduleMaster VALUES(6,0,0,'Trade',NULL,NULL),(7,1,1,'System',NULL,NULL)");
            var inactive = review();
            Assert(inactive.Source.HasTradeSchedules && inactive.Source.Rows.Count == 0 && !inactive.CanApply &&
                inactive.Block.StartsWith("No active trade schedules.") && inactive.Desired[First],
                "Inactive trade schedules require activation, even with other active schedules");
            Block(() => inactive.Source.Save(Choose(First, true)), "Inactive trade schedules cannot receive dates");

            Alter(target, "UPDATE ScheduleMaster SET IsActive=1 WHERE ScheduleMasterID=6");
            var active = review();
            Assert(active.CanApply && !active.PreviouslyLimited && active.Source.HasTradeSchedules && active.Included.Single().Id == 6 &&
                active.Scope == "All active schedules" && ChangeSet.Describe(active.Included.Single()).StartsWith("Schedule #6 "),
                "An unnamed active trade schedule is included automatically");
            draft.Scope = ScopeMode.Groups;
            draft.GroupIds.Add(0);
            var group = review();
            Assert(group.PreviouslyLimited && group.Scope == active.Scope && group.CanApply,
                "Legacy group drafts are flagged even when all schedules currently match");
            draft.Scope = ScopeMode.Templates;
            draft.TemplateIds.Add(6);
            var schedule = review();
            Assert(schedule.PreviouslyLimited && schedule.Scope == active.Scope && schedule.CanApply,
                "Legacy schedule drafts are flagged even when all schedules currently match");

            Alter(target, "UPDATE ScheduleMaster SET ScheduleGroupID=NULL WHERE ScheduleMasterID=6");
            var invalid = review();
            Assert(invalid.Source.HasTradeSchedules && invalid.Source.Rows.Count == 0 &&
                invalid.Block.StartsWith("Inventory incomplete.") && !invalid.CanApply,
                "Invalid active schedule IDs take priority over empty inventory notices");
            foreach (string values in new[] { "NULL,'Trade'", "2,'Trade'", "'1','Trade'", "1,'trade'", "1,NULL" })
            {
                Alter(target, "INSERT OR REPLACE INTO ScheduleMaster VALUES(6,0," + values + ",NULL,NULL)");
                var malformed = review();
                Assert(!malformed.CanApply && malformed.Block.StartsWith("Inventory incomplete."),
                    "Unclear schedule state blocks writes instead of suggesting creation or activation " + values);
            }
            Alter(target, "INSERT INTO ScheduleMaster VALUES(8,1,1,'Trade',NULL,NULL)");
            draft.Scope = ScopeMode.All;
            var partial = review();
            Assert(partial.Source.HasTradeSchedules && partial.Included.Single().Id == 8 &&
                partial.Block.StartsWith("Inventory incomplete.") && !partial.CanApply,
                "A valid schedule does not hide an unidentifiable active row");
            Block(() => partial.Source.Save(partial.Changes, partial.Selected, partial.End), "Incomplete inventory cannot write");
            Assert(!Directory.Exists(target.StateRoot), "Schedule discovery creates no ownership state");
        }
    }
}
#endif
