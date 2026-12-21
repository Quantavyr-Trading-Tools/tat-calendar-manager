#if CHECK_UI
using System;
using System.IO;
using System.Linq;
using System.Windows.Controls;

namespace TatCalendar
{
    internal static partial class Tests
    {
        static void CheckStrategies(string root)
        {
            var target = Fixture(root).First(t => !t.Live);
            var store = OpenFixture(target);
            var calendar = new CalendarCatalog();
            var draft = new CalendarDraft(root, false);
            var a = new Strategy("DAX | früh");
            var b = new Strategy("SPX");
            draft.Strategies.Add(a);
            draft.Strategies.Add(b);
            foreach (var row in store.Rows.Where(r => r.Id != 4))
                a.Schedules.Add(row.Id, Strategy.Binding(store, row));
            Assert(draft.IsBlocked(Second, calendar, a) && draft.IsBlocked(Second, calendar, b),
                "Strategies start with global event rules");
            a.Rules["decision"] = true;
            draft.Rules["decision"] = false;
            Assert(draft.IsBlocked(Second, calendar, a) && !draft.IsBlocked(Second, calendar, b),
                "Explicit choices stay fixed and unmodified rules follow global changes");
            draft.Overrides[Second] = false;
            Assert(!draft.IsBlocked(Second, calendar, a), "A global date overrides a strategy event rule");
            a.Overrides[Second] = true;
            Assert(draft.IsBlocked(Second, calendar, a) && !draft.IsBlocked(Second, calendar, b),
                "A strategy date overrides a global date only for its own schedules");
            var both = new DateTime(2027, 9, 14);
            draft.Rules["first"] = true;
            a.Rules["cpi"] = false;
            Assert(calendar.On(both).Count() == 2 && draft.IsBlocked(both, calendar, a),
                "One effective blocking category wins on an overlapping day");
            a.Rules["first"] = false;
            Assert(!draft.IsBlocked(both, calendar, a) && draft.IsBlocked(both, calendar, b),
                "Overlapping categories are resolved individually");
            a.Overrides[both] = true;
            draft.RestoreDefaults(Today);
            Assert(a.Overrides[Second] && a.Overrides[both] && a.Rules.Count == 3 && !draft.Overrides.Any(),
                "Restoring global defaults preserves all strategy exceptions");
            draft.Save();
            var loaded = new CalendarDraft(root, false);
            Assert(loaded.StrategySection() == draft.StrategySection() && loaded.Strategies[0].Name == a.Name &&
                loaded.Strategies[1].Rules.Count == 0 && !new CalendarDraft(root, true).Strategies.Any(),
                "Sparse rules, Unicode names and bindings round trip separately for TEST and LIVE");
            var path = Path.Combine(root, "TAT Calendar Manager", "Drafts", "test.txt");
            var original = File.ReadAllText(path);
            File.WriteAllText(path, original.Substring(0, original.LastIndexOf("\nEnd|", StringComparison.Ordinal)));
            Block(() => new CalendarDraft(root, false), "A truncated strategy draft cannot become global");
            File.WriteAllText(path, original.Replace("R|decision|1", "R|decision|0"));
            Block(() => new CalendarDraft(root, false), "Corrupt strategy data is rejected");
            File.WriteAllText(path, original);
            loaded.Strategies[1].Schedules.Add(1, a.Schedules[1]);
            Block(loaded.Save, "A schedule cannot be assigned twice");
            Assert(!new ChangeSet(store, loaded, calendar, Today).CanApply && File.ReadAllText(path) == original,
                "Ambiguous assignments stop the plan before any write");
            loaded = new CalendarDraft(root, false);
            loaded.Strategies.Add(new Strategy("spx"));
            Block(loaded.Save, "Names must be unique regardless of case");
            var other = Fixture(Path.Combine(root, "Other")).First(t => !t.Live);
            var wrong = new ChangeSet(OpenFixture(other), draft, calendar, Today);
            Assert(!wrong.CanApply && wrong.Block.Contains("Manage strategies"), "The same IDs in another database do not match");
            Block(() => wrong.Source.Save(wrong), "A stale mapping blocks the full write");

            foreach (var key in draft.Rules.Keys.ToArray()) draft.Rules[key] = false;
            a.Rules.Clear();
            a.Overrides.Clear();
            var custom = First.AddDays(4);
            a.Overrides[custom] = true;
            draft.Overrides[Today] = true;
            a.Overrides[Today.AddDays(91)] = true;
            draft.Save();
            var offline = new ChangeSet(null, draft, calendar, Today);
            Assert(offline.Desired[custom] && !offline.CanApply && !offline.Desired.ContainsKey(Today.AddDays(91)),
                "Offline preview includes strategy-only dates in the current period");
            var firstPlan = new ChangeSet(store, draft, calendar, Today);
            Assert(firstPlan.Changes.Count == 1 && firstPlan.Changes[custom].Add.SequenceEqual(new long[] { 1, 2 }) &&
                firstPlan.PlannedCount(custom) == 2 && firstPlan.Preserved == 1, "Only assigned schedules get the custom day");
            store.Save(firstPlan);
            store = OpenFixture(target);
            Assert(store.Managed(custom) == 2 && !new ChangeSet(store, draft, calendar, Today).CanApply,
                "A verified save does not break the assignment fingerprint");
            draft.Overrides[custom] = true;
            a.Overrides[custom] = false;
            draft.Save();
            var flip = new ChangeSet(store, new CalendarDraft(root, false), calendar, Today);
            Assert(flip.Changes.Count == 1 && flip.Changes[custom].Add.Single() == 4 &&
                flip.Changes[custom].Remove.SequenceEqual(new long[] { 1, 2 }) && flip.PlannedCount(custom) == 1,
                "Global fallback adds on one schedule while removing two managed entries on the same day");
            var prior = Values(target.Database);
            Assert(Values(store.Save(flip)) == prior, "Mixed changes share a verified backup");
            store = OpenFixture(target);
            Assert(store.Existing(First) == 1 && store.Managed(First) == 0 && store.Managed(custom) == 1 &&
                store.Rows.Single(r => r.Id == 4).Owned.Contains(custom) && !new ChangeSet(store, draft, calendar, Today).CanApply,
                "Mixed changes preserve manual entries and ownership");
            var changed = new CalendarDraft(root, false);
            changed.Strategies.Clear();
            changed.Save();
            Assert(!new CalendarDraft(root, false).Strategies.Any() && File.ReadAllText(path).StartsWith("TAT Calendar Draft 2 "),
                "Removing all strategies returns to the global draft format");
            Block(draft.CheckCurrent, "A concurrent change to strategy data invalidates an earlier draft");
            a.Overrides.Remove(custom);
            var restored = new ChangeSet(store, draft, calendar, Today);
            Assert(restored.Changes[custom].Add.SequenceEqual(new long[] { 1, 2 }), "Reset returns to current global day");
            Alter(target, "UPDATE ScheduleMaster SET ScheduleGroupID=5 WHERE ScheduleMasterID=2");
            Block(() => store.Save(restored), "A schedule change after review stops saving");
            var moved = new ChangeSet(OpenFixture(target), draft, calendar, Today);
            Assert(!moved.CanApply && moved.Changes.Count == 0, "A moved schedule requires reassignment");
        }

        static void CheckMixedStrategySave(string root)
        {
            var targets = Fixture(root);
            var test = targets.First(t => !t.Live);
            var live = targets.First(t => t.Live);
            var liveBefore = Values(live.Database);
            var store = OpenFixture(test);
            var draft = new CalendarDraft(root, false);
            var strategy = new Strategy("Morning");
            foreach (var row in store.Rows.Where(r => r.Id != 4))
                strategy.Schedules[row.Id] = Strategy.Binding(store, row);
            draft.Strategies.Add(strategy);
            foreach (var key in draft.Rules.Keys.ToArray()) draft.Rules[key] = false;
            var day = First.AddDays(4);
            strategy.Overrides[day] = true;
            store.Save(new ChangeSet(store, draft, new CalendarCatalog(), Today));
            strategy.Overrides[day] = false;
            draft.Overrides[day] = true;
            draft.Save();

            var window = OpenUi(root);
            try
            {
                ReadUi(window, "TEST");
                Assert((string)Ui<Button>(window, "Preview").Content == "Save to TAT", "Strategy saves always open review");
                DriveDialogs(window, () => ClickUi(window, "Preview"),
                    new UiDialogStep("PreviewDialog", dialog =>
                    {
                        var lines = Ui<StackPanel>(dialog, "PreviewChanges").Children.OfType<TextBlock>().Select(t => t.Text).ToArray();
                        Assert(lines.Length == 2 && lines.All(line => line.Contains("Jan 5, 2027")) &&
                            lines[0].StartsWith("Add") && lines[0].EndsWith("Global rules  #4") &&
                            lines[1].StartsWith("Remove managed") && lines[1].EndsWith("Morning  #1, #2"),
                            "Mixed directions list exactly the reviewed schedules for each action");
                        Assert(!Ui<Button>(dialog, "PermitWrite").IsEnabled, "Strategy review requires acknowledgement");
                        Ui<CheckBox>(dialog, "ConfirmInventory").IsChecked = true;
                        ClickUi(dialog, "PermitWrite");
                    }),
                    new UiDialogStep("ConfirmationDialog", dialog =>
                    {
                        SeeUi(dialog, "1 distinct date    ·    1 addition    ·    2 removals");
                        Ui<TextBox>(dialog, "ConfirmToken").Text = "TEST";
                        ClickUi(dialog, "CommitWrite");
                    }));
                WaitSave(window);
                store = OpenFixture(test);
                Assert(store.Managed(day) == 1 && store.Rows.Single(r => r.Id == 4).Owned.Contains(day) &&
                    store.Existing(First) == 1 && Values(live.Database) == liveBefore && !Directory.Exists(live.StateRoot),
                    "The confirmed mixed save writes only reviewed TEST changes");
                Assert(!new ChangeSet(store, new CalendarDraft(root, false), new CalendarCatalog(), Today).CanApply,
                    "No changes remain after reloading the reviewed mixed save");
            }
            finally { CloseUi(window); }
        }

        static void CheckStrategyUi(string root, string output)
        {
            var target = Fixture(root).First(t => !t.Live);
            Alter(target, "ALTER TABLE ScheduleMaster ADD COLUMN ScheduleName TEXT");
            Alter(target, "UPDATE ScheduleMaster SET ScheduleName=CASE ScheduleMasterID WHEN 1 THEN 'SPX 09:45' " +
                "WHEN 2 THEN 'SPX 11:15' ELSE 'SPX 14:30' END");
            var before = Values(target.Database);
            var window = OpenUi(root);
            try
            {
                ReadUi(window, "TEST");
                ClickUi(window, "NavRules");
                Assert(Ui<ComboBox>(window, "RuleScope").SelectedIndex == 0, "The default scope is global");
                DriveDialogs(window, () => ClickUi(window, "ManageStrategies"), new UiDialogStep("StrategiesDialog", dialog =>
                {
                    var name = Ui<TextBox>(dialog, "StrategyName");
                    name.Text = "Iron Condor";
                    ClickUi(dialog, "AddStrategy");
                    name.Text = "IRON CONDOR";
                    Assert(!Ui<Button>(dialog, "AddStrategy").IsEnabled, "An ambiguous name is blocked");
                    name.Text = "Put Spread";
                    ClickUi(dialog, "AddStrategy");
                    dialog.UpdateLayout();
                    var selectors = UiDescendants(Ui<StackPanel>(dialog, "AssignmentList")).OfType<ComboBox>().ToArray();
                    Assert(selectors.Length == 3 && selectors.All(p => p.SelectedIndex == 0), "All schedules start global");
                    selectors[2].SelectedIndex = 2;
                    selectors[0].SelectedIndex = selectors[1].SelectedIndex = 1;
                    CaptureUi(window, "34-assign-strategies", root, output, dialog);
                    ClickUi(dialog, "ApplyStrategies");
                }));
                Assert(Ui<ComboBox>(window, "RuleScope").SelectedIndex == 1 &&
                    Ui<ComboBox>(window, "Rule_cpi").SelectedIndex == 0, "New strategies inherit event rules");
                Ui<ComboBox>(window, "Rule_cpi").SelectedIndex = 2;
                CaptureUi(window, "35-strategy-rules", root, output);
                Ui<ComboBox>(window, "RuleScope").SelectedIndex = 0;
                Assert((string)Ui<Button>(window, "Rule_cpi").Content == "Normal", "The global CPI rule is unchanged");
                ClickUi(window, "NavUpcoming");
                Assert((string)Ui<Button>(window, "Status_20270113").Content == "No Trade 2/3", "The overview shows mixed coverage");
                DriveDialogs(window, () => ClickUi(window, "Status_20270113"), new UiDialogStep("DayDialog", dialog =>
                {
                    Ui<ComboBox>(dialog, "DayScope").SelectedIndex = 1;
                    Ui<ComboBox>(dialog, "DayRule").SelectedIndex = 1;
                    SeeUi(dialog, "Effective plan  ·  Normal");
                    CaptureUi(window, "36-strategy-date", root, output, dialog);
                    ClickUi(dialog, "DayStatus");
                }));
                var cpi = new DateTime(2027, 1, 13);
                var draft = new CalendarDraft(root, false);
                Assert(draft.Strategies[0].Rules["cpi"] && !draft.Strategies[0].Overrides[cpi] &&
                    !draft.Overrides.Any() && !draft.Strategies[1].Overrides.Any(), "Only one strategy date changed");
                ClickUi(window, "NavCalendar");
                GoToUiMonth(window, cpi);
                DriveDialogs(window, () => ClickUi(UiDay(window, cpi)), new UiDialogStep("DayDialog", dialog =>
                {
                    Ui<ComboBox>(dialog, "DayScope").SelectedIndex = 1;
                    Ui<ComboBox>(dialog, "DayRule").SelectedIndex = 0;
                    SeeUi(dialog, "Effective plan  ·  No Trade");
                    ClickUi(dialog, "DayStatus");
                }));
                Assert(!new CalendarDraft(root, false).Strategies[0].Overrides.Any(), "Calendar removes exactly the chosen date exception");
                DriveDialogs(window, () => ClickUi(window, "Preview"), new UiDialogStep("PreviewDialog", dialog =>
                {
                    SeeUi(dialog, "Iron Condor");
                    CaptureUi(window, "37-strategy-review", root, output, dialog);
                    CancelUi(dialog);
                }));
                ClickUi(window, "NavRules");
                Ui<ComboBox>(window, "RuleScope").SelectedIndex = 1;
                Ui<ComboBox>(window, "Rule_cpi").SelectedIndex = 0;
                Assert(!new CalendarDraft(root, false).Strategies[0].Rules.Any(), "Use global removes only the selected rule");
                DriveDialogs(window, () => ClickUi(window, "ManageStrategies"), new UiDialogStep("StrategiesDialog", dialog =>
                {
                    Ui<TextBox>(dialog, "StrategyName").Text = "Cancel me";
                    ClickUi(dialog, "AddStrategy");
                    CancelUi(dialog);
                }));
                Assert(new CalendarDraft(root, false).Strategies.Count == 2, "Cancel discards strategy edits");
                ClickUi(window, "NavUpcoming");
                var custom = First.AddDays(4);
                DriveDialogs(window, () => ClickUi(window, "AddBlackout"), new UiDialogStep("ManualBlackoutDialog", dialog =>
                {
                    Ui<ComboBox>(dialog, "DayScope").SelectedIndex = 2;
                    Ui<DatePicker>(dialog, "ManualDate").SelectedDate = custom;
                    ClickUi(dialog, "SaveBlackout");
                }));
                Ui<ComboBox>(window, "Filter").SelectedIndex = 1;
                Assert((string)Ui<Button>(window, "Status_20270105").Content == "No Trade 1/3" &&
                    new CalendarDraft(root, false).Strategies[1].Overrides[custom],
                    "The blackout filter includes a single-strategy manual date");
                ClickUi(window, "NavRules");
                Ui<ComboBox>(window, "RuleScope").SelectedIndex = 2;
                Ui<ComboBox>(window, "Rule_decision").SelectedIndex = 1;
                DriveDialogs(window, () => ClickUi(window, "RestoreDefaults"),
                    new UiDialogStep("RestoreDefaultsDialog", dialog => ClickUi(dialog, "ConfirmRestore")));
                draft = new CalendarDraft(root, false);
                Assert(draft.Strategies[1].Rules.Count == 0 && draft.Strategies[1].Overrides.Count == 0 &&
                    draft.Rules["decision"] && draft.Strategies[1].Schedules.Count == 1, "Strategy reset leaves assignments and globals intact");
                Assert(Values(target.Database) == before && !Directory.Exists(target.StateRoot),
                    "Strategy editing and cancelled reviews do not write schedules");
                Alter(target, "UPDATE ScheduleMaster SET ScheduleName='Replacement' WHERE ScheduleMasterID=2");
                ReadUi(window, "TEST", "Refresh");
                SeeUi(window, "Schedule #2 changed or is missing");
                DriveDialogs(window, () => ClickUi(window, "ManageStrategies"), new UiDialogStep("StrategiesDialog", dialog =>
                {
                    Assert(!Ui<Button>(dialog, "ApplyStrategies").IsEnabled, "Outdated links require review");
                    ClickUi(UiDescendants(Ui<StackPanel>(dialog, "AssignmentList")).OfType<Button>()
                        .Single(button => (string)button.Content == "Clear outdated links"));
                    ClickUi(dialog, "ApplyStrategies");
                }));
                draft = new CalendarDraft(root, false);
                Assert(draft.Strategies[0].Schedules.Keys.Single() == 1 && draft.Strategies[1].Schedules.Keys.Single() == 4,
                    "Explicitly clearing outdated links preserves verified assignments");
                DriveDialogs(window, () => ClickUi(window, "Live"),
                    new UiDialogStep("SwitchDialog", dialog => ClickUi(dialog, "KeepLocal")));
                Assert(Ui<ComboBox>(window, "RuleScope").Items.Count == 1 &&
                    Ui<ComboBox>(window, "RuleScope").SelectedIndex == 0, "Switching to LIVE clears TEST scope and assignments");
            }
            finally { CloseUi(window); }
        }
    }
}
#endif
