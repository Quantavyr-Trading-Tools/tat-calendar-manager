using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace TatCalendar
{
    internal sealed partial class MainWindow
    {
        Strategy selectedStrategy;
        bool strategyReview;

        static string[] ScopeNames(IEnumerable<Strategy> strategies)
        {
            return new[] { CalendarDraft.Global }.Concat(strategies.Select(s => s.Name)).ToArray();
        }

        static int Choice<TKey>(Dictionary<TKey, bool> values, TKey key)
        {
            bool value;
            return !values.TryGetValue(key, out value) ? 0 : value ? 2 : 1;
        }

        static void SetChoice<TKey>(Dictionary<TKey, bool> values, TKey key, int index)
        {
            if (index == 0) values.Remove(key);
            else values[key] = index == 2;
        }

        FrameworkElement StrategyBar()
        {
            var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var manage = Register("ManageStrategies", MakeButton("Manage strategies…", ManageStrategies));
            DockPanel.SetDock(manage, Dock.Right);
            bar.Children.Add(manage);
            bar.Children.Add(Label("Rules for   ", 13, Navy, true));
            var scope = Pick("RuleScope", "Rules for", ScopeNames(draft.Strategies),
                draft.Strategies.IndexOf(selectedStrategy) + 1, index => ChangeViewPage(delegate
                {
                    selectedStrategy = index == 0 ? null : draft.Strategies[index - 1];
                }));
            scope.Width = 228;
            scope.HorizontalAlignment = HorizontalAlignment.Left;
            scope.ToolTip = selectedStrategy == null ? "Default for every schedule" : selectedStrategy.Name;
            bar.Children.Add(scope);
            if (selectedStrategy != null)
                bar.Children.Add(Label(CountLabel(selectedStrategy.Schedules.Count, "schedule") + "  ·  " +
                    CountLabel(selectedStrategy.Rules.Count, "custom rule"), 12,
                    selectedStrategy.Schedules.Count == 0 ? Gold : Slate));
            return bar;
        }

        static ComboBox DialogPick(string title, string[] options, int index)
        {
            var picker = new ComboBox
            {
                MinHeight = 32, Padding = new Thickness(7, 3, 6, 3), VerticalContentAlignment = VerticalAlignment.Center,
                ItemsSource = options, SelectedIndex = index, Margin = new Thickness(0, 3, 0, 5)
            };
            AutomationProperties.SetName(picker, title);
            return picker;
        }

        void ManageStrategies()
        {
            var dialog = new CalendarDialog(Window, "StrategiesDialog", "Manage strategies   ·   " + AccessName,
                "Choose one strategy per active schedule. Unassigned schedules follow global rules.", 695);
            var working = draft.Strategies.Select(s => s.Copy()).ToList();
            var active = selectedStrategy == null ? null : working[draft.Strategies.IndexOf(selectedStrategy)];
            var name = new TextBox { MaxLength = 48, Padding = new Thickness(7, 5, 7, 5), MinWidth = 210 };
            AutomationProperties.SetName(name, "New strategy name");
            dialog.Register(name, "StrategyName");
            var create = new DockPanel();
            var add = new Button { Content = "Add strategy" };
            dialog.Register(add, "AddStrategy");
            add.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(add, Dock.Right);
            create.Children.Add(add);
            create.Children.Add(Label("New strategy name   ", 13, Navy, true));
            create.Children.Add(name);
            dialog.Content.Children.Add(create);
            var help = Label("", 12, Red);
            dialog.Content.Children.Add(help);
            var list = new StackPanel();
            dialog.Register(list, "AssignmentList");
            dialog.Content.Children.Add(list);
            var apply = dialog.Button("ApplyStrategies", "Apply locally", null, true);
            bool connected = snapshot != null && snapshot.OwnershipVerified &&
                String.IsNullOrEmpty(snapshot.WriteBlockReason) && draft.MatchesInstance(snapshot.TargetDb);
            var rows = connected ? snapshot.Rows.ToDictionary(r => r.Id) : new Dictionary<long, Template>();
            var removed = new List<string>();
            bool outdated = false;
            Action render = null;
            render = delegate
            {
                list.Children.Clear();
                var stale = working.SelectMany(s => s.Schedules.Keys.Where(id => connected &&
                    (!rows.ContainsKey(id) || !s.Matches(snapshot, rows[id])))).ToArray();
                outdated = stale.Length != 0;
                apply.IsEnabled = !outdated && String.IsNullOrWhiteSpace(name.Text);
                if (stale.Length > 0)
                {
                    list.Children.Add(Label("Changed or missing schedules  ·  #" + String.Join(", #", stale) +
                        ". Clear these links and review the assignments before applying.", 13, Gold, true));
                    var clear = MakeButton("Clear outdated links", delegate
                    {
                        foreach (var s in working) foreach (var id in stale) s.Schedules.Remove(id);
                        render();
                    });
                    clear.HorizontalAlignment = HorizontalAlignment.Left;
                    list.Children.Add(clear);
                }
                else if (rows.Count == 0)
                    list.Children.Add(Label("Read active schedules from TAT to assign strategies. You can edit rules locally.", 13, Slate));
                else
                {
                    list.Children.Add(Label("Active schedules", 14, Navy, true));
                    foreach (var row in snapshot.Rows)
                    {
                        var line = new DockPanel();
                        var picker = DialogPick("Strategy for " + ChangeSet.Describe(row), ScopeNames(working),
                            working.FindIndex(s => s.Schedules.ContainsKey(row.Id)) + 1);
                        picker.Width = 234;
                        picker.SelectionChanged += delegate
                        {
                            if (picker.SelectedIndex < 0) return;
                            foreach (var s in working) s.Schedules.Remove(row.Id);
                            if (picker.SelectedIndex > 0)
                            {
                                active = working[picker.SelectedIndex - 1];
                                active.Schedules.Add(row.Id, Strategy.Binding(snapshot, row));
                            }
                        };
                        DockPanel.SetDock(picker, Dock.Right);
                        line.Children.Add(picker);
                        line.Children.Add(Label(ChangeSet.Describe(row), 13, Navy));
                        list.Children.Add(line);
                    }
                }
                if (working.Count > 0) list.Children.Add(Label("Local strategies", 14, Navy, true));
                foreach (var strategy in working)
                {
                    var line = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
                    var remove = MakeButton("Remove", delegate
                    {
                        working.Remove(strategy);
                        if (active == strategy) active = null;
                        removed.Add(strategy.Name);
                        render();
                    }, "Remove " + strategy.Name);
                    remove.IsEnabled = connected || strategy.Schedules.Count == 0;
                    remove.MinHeight = 27;
                    DockPanel.SetDock(remove, Dock.Right);
                    line.Children.Add(remove);
                    line.Children.Add(Label(strategy.Name, 13, Navy));
                    list.Children.Add(line);
                }
                if (removed.Count != 0)
                    list.Children.Add(Label("Applying will delete local rules, dates and links for " +
                        String.Join(", ", removed) + ". Cancel to undo.", 13, Gold));
            };
            name.TextChanged += delegate
            {
                string value = name.Text.Trim();
                add.IsEnabled = Strategy.ValidName(value) &&
                    !working.Any(s => String.Equals(s.Name, value, StringComparison.OrdinalIgnoreCase));
                help.Text = value.Length != 0 && !add.IsEnabled ? "Choose a unique strategy name." : "";
                apply.IsEnabled = !outdated && value.Length == 0;
            };
            add.IsEnabled = false;
            add.Click += delegate
            {
                if (!add.IsEnabled) return;
                active = new Strategy(name.Text.Trim());
                working.Add(active);
                name.Clear();
                render();
            };
            apply.Click += delegate { if (apply.IsEnabled) dialog.Window.DialogResult = true; };
            render();
            if (dialog.Window.ShowDialog() != true) return;
            string before = draft.StrategySection();
            draft.Strategies.Clear();
            draft.Strategies.AddRange(working);
            selectedStrategy = active;
            if (draft.StrategySection() == before) { Render(); return; }
            strategyReview = true;
            SaveDraft();
        }

        ComboBox DayScope(CalendarDialog dialog)
        {
            dialog.Content.Children.Add(Label("Applies to", 13, Navy, true));
            var scope = DialogPick("Applies to", ScopeNames(draft.Strategies), draft.Strategies.IndexOf(selectedStrategy) + 1);
            dialog.Register(scope, "DayScope");
            dialog.Content.Children.Add(scope);
            return scope;
        }

        Dictionary<DateTime, bool> DayValues(int index)
        {
            return index == 0 ? draft.Overrides : draft.Strategies[index - 1].Overrides;
        }

        void StrategyDay(DateTime day)
        {
            var dialog = new CalendarDialog(Window, "DayDialog", Date(day),
                "A strategy date takes priority over a global date. Both take priority over event rules.", 525);
            foreach (var entry in catalog.On(day)) dialog.Line(entry.Title);
            if (HasTatDate(day)) dialog.Line("TAT blackout  ·  " + ActualStatus(day) + ". Manual dates stay in TAT.");
            var scope = DayScope(dialog);
            var options = new[] { "Inherit", "Normal", "No Trade" };
            var choices = Enumerable.Range(0, draft.Strategies.Count + 1).Select(i => Choice(DayValues(i), day)).ToArray();
            dialog.Content.Children.Add(Label("This date only", 13, Navy, true));
            var rule = DialogPick("This date only", options, choices[scope.SelectedIndex]);
            dialog.Register(rule, "DayRule");
            dialog.Content.Children.Add(rule);
            var summary = Label("", 13, Blue, true);
            dialog.Register(summary, "DayEffective");
            dialog.Content.Children.Add(summary);
            var breakdown = Label("", 13, Slate);
            breakdown.Margin = new Thickness(0, 10, 0, 0);
            dialog.Content.Children.Add(breakdown);
            Func<int, bool> inherit = i => i > 0 && choices[0] != 0 ? choices[0] == 2 :
                draft.EventDecision(day, catalog, i == 0 ? null : draft.Strategies[i - 1]);
            Func<int, bool> effective = i => choices[i] == 0 ? inherit(i) : choices[i] == 2;
            Action update = delegate
            {
                int index = scope.SelectedIndex;
                bool globalDay = index > 0 && choices[0] != 0;
                summary.Text = "Effective plan  ·  " + Status(effective(index)) + "     |     Inherit  ·  " +
                    Status(inherit(index)) + (globalDay ? " from global date" : " from event rules");
                breakdown.Text = String.Join("\n", ScopeNames(draft.Strategies).Select((title, i) =>
                    title + "   ·   " + Status(effective(i)) + (i == 0 ? "" :
                        "   ·   " + CountLabel(draft.Strategies[i - 1].Schedules.Count, "schedule")) +
                    (choices[i] == 0 ? "" : "   ·   Date override")));
            };
            scope.SelectionChanged += delegate
            {
                if (scope.SelectedIndex < 0) return;
                rule.SelectedIndex = choices[scope.SelectedIndex];
                update();
            };
            rule.SelectionChanged += delegate
            {
                if (rule.SelectedIndex < 0) return;
                choices[scope.SelectedIndex] = rule.SelectedIndex;
                update();
            };
            update();
            dialog.Button("DayStatus", "Apply locally", delegate { }, true);
            if (dialog.Window.ShowDialog() != true || !IsInSavePeriod(day)) return;
            for (int i = 0; i < choices.Length; i++) SetChoice(DayValues(i), day, choices[i]);
            SaveDraft();
        }

        string PlannedStatus(DateTime day, ChangeSet plan)
        {
            int count = plan.PlannedCount(day);
            if (count < 0)
            {
                bool global = draft.IsBlocked(day, catalog);
                if (plan.Source == null && draft.Strategies.Any(s => draft.IsBlocked(day, catalog, s) != global))
                    return "Varies";
                return Status(global);
            }
            if (count > 0 && count < plan.Included.Count) return "No Trade " + count + "/" + plan.Included.Count;
            return Status(count != 0);
        }
    }
}
