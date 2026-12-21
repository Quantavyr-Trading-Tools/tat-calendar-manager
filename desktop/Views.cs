using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace TatCalendar
{
    internal sealed partial class MainWindow
    {
        static readonly DateTime LastCalendarDate = DateTime.MaxValue.Date;
        static readonly Brush OutsidePeriod = Ink("#D0D9E5");

        static TextBlock Label(string text, double size, Brush brush, bool emphasis = false)
        {
            return new TextBlock
            {
                Text = text, FontSize = size, Foreground = brush, TextWrapping = TextWrapping.Wrap,
                FontWeight = emphasis ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center
            };
        }

        static Border Badge(string text, Brush background, Brush foreground)
        {
            return new Border
            {
                Padding = new Thickness(7, 3, 7, 4), CornerRadius = new CornerRadius(4),
                Background = background, Child = Label(text, 11, foreground, true)
            };
        }

        static Border Surface(UIElement child)
        {
            return new Border
            {
                Background = Brushes.White, BorderBrush = LineBrush, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9), Child = child
            };
        }

        static Button MakeButton(string label, Action click, string accessibleName = null)
        {
            var button = new Button { Content = label };
            if (accessibleName != null) AutomationProperties.SetName(button, accessibleName);
            button.Click += delegate { click(); };
            return button;
        }

        static void AtTop(DockPanel parent, UIElement child)
        {
            DockPanel.SetDock(child, Dock.Top);
            parent.Children.Add(child);
        }

        static void AtBottom(DockPanel parent, UIElement child)
        {
            DockPanel.SetDock(child, Dock.Bottom);
            parent.Children.Add(child);
        }

        FrameworkElement Scroll(UIElement child)
        {
            viewScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                PanningMode = PanningMode.VerticalOnly, Content = child
            };
            return viewScroll;
        }

        FrameworkElement CatalogFootnote()
        {
            var note = Label("Event catalog  ·  Coverage through " +
                catalog.Through.ToString("MMM yyyy", English) + "  ·  See About & Sources for providers and update times", 12, Slate);
            note.Margin = new Thickness(1, 8, 0, 0);
            return note;
        }

        ComboBox Pick(string name, string accessibleName, string[] options, int index, Action<int> onSelect)
        {
            var box = Register(name, new ComboBox
            {
                MinHeight = 32, MinWidth = 122, Padding = new Thickness(7, 2, 6, 2), Margin = new Thickness(0, 0, 7, 0),
                ItemsSource = options, SelectedIndex = index, VerticalContentAlignment = VerticalAlignment.Center
            });
            AutomationProperties.SetName(box, accessibleName);
            box.SelectionChanged += delegate { if (box.SelectedIndex >= 0) onSelect(box.SelectedIndex); };
            return box;
        }

        void ChangeViewPage(Action change)
        {
            change();
            viewScroll = null;
            Render();
        }

        StackPanel CalendarNavigation(DateTime firstMonth, DateTime lastMonth, bool hasDates)
        {
            var nav = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var back = Register("Prev", MakeButton("‹", () => ChangeViewPage(() => month = month.AddMonths(-1)), "Previous month"));
            var now = Register("Now", MakeButton("First month", () => ChangeViewPage(() => month = firstMonth),
                "Go to the first month of the save period"));
            var forward = Register("Next", MakeButton("›", () => ChangeViewPage(() => month = month.AddMonths(1)), "Next month"));
            back.IsEnabled = hasDates && month > firstMonth;
            now.IsEnabled = hasDates;
            forward.IsEnabled = hasDates && month < lastMonth;
            back.ToolTip = "Previous month";
            now.ToolTip = "Go to the first month of the save period";
            forward.ToolTip = "Next month";
            back.FontSize = forward.FontSize = 19;
            back.Padding = forward.Padding = new Thickness(11, 0, 11, 2);
            now.Margin = new Thickness(5, 0, 5, 0);
            nav.Children.Add(back);
            nav.Children.Add(now);
            nav.Children.Add(forward);
            return nav;
        }

        FrameworkElement BuildUpcoming(ChangeSet plan)
        {
            DateTime current = displayedDay;
            DateTime last = draft.PeriodEnd(current);
            var events = catalog.Series.SelectMany(item => item.Dates).Concat(draft.CustomDates()).Concat(TatDates()).Distinct()
                .Where(day => day > current && day <= last)
                .Where(day => !blackoutOnly || plan.Desired.ContainsKey(day) && plan.Desired[day] || HasTatDate(day)).OrderBy(day => day).ToArray();

            var output = new DockPanel();
            var controls = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var add = Register("AddBlackout", MakeButton("+  Add Blackout Date", AddManualDate));
            add.IsEnabled = current < last;
            DockPanel.SetDock(add, Dock.Right);
            controls.Children.Add(add);
            var filters = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var filterLabel = Label("List filter", 12, Slate, true);
            filterLabel.Margin = new Thickness(0, 0, 7, 0);
            filters.Children.Add(filterLabel);
            var filter = Pick("Filter", "Event filter", new[] { "All events", "Blackout dates" },
                blackoutOnly ? 1 : 0, index => ChangeViewPage(delegate { blackoutOnly = index == 1; }));
            filter.ToolTip = "Only changes the dates shown in Upcoming Events.";
            AutomationProperties.SetHelpText(filter, (string)filter.ToolTip);
            filters.Children.Add(filter);
            var count = Register("DatesShown", Label(events.Length == 1 ? "1 date shown" : events.Length + " dates shown", 12, Slate));
            count.Margin = new Thickness(5, 0, 0, 0);
            filters.Children.Add(count);
            controls.Children.Add(filters);
            AtTop(output, controls);
            AtBottom(output, CatalogFootnote());

            var table = new DockPanel();
            var header = EventColumns();
            Put(header, 0, Label("Date", 12, Slate, true));
            Put(header, 1, Label("Event or TAT blackout", 12, Slate, true));
            Put(header, 2, Label("Edit local plan", 12, Slate, true));
            Put(header, 3, Label("Plan reason", 12, Slate, true));
            AtTop(table, new Border
            {
                Child = header, Background = Ink("#F2F6FB"), BorderBrush = LineBrush,
                BorderThickness = new Thickness(0, 1, 0, 1), Padding = new Thickness(13, 7, 13, 7)
            });
            var rows = Register("UpcomingRows", new StackPanel());
            foreach (DateTime day in events)
                rows.Children.Add(EventRow(day, plan));
            if (events.Length == 0)
            {
                var empty = new StackPanel { Margin = new Thickness(16, 20, 16, 20) };
                bool incomplete = plan.End > catalog.Through;
                empty.Children.Add(Label(blackoutOnly ? "No blackout dates in this period" :
                    incomplete ? "No dates listed for this period" : "No events in this period", 16, Navy, true));
                var tip = Label(incomplete ? "Check dates beyond the event catalog and add any blackout dates manually."
                    : blackoutOnly ? "Switch to All events to see other dates in the save period."
                    : "Extend the save period or add a blackout date.", 13, Slate);
                tip.Margin = new Thickness(0, 5, 0, 0);
                empty.Children.Add(tip);
                rows.Children.Add(empty);
            }
            table.Children.Add(Scroll(rows));
            output.Children.Add(Surface(table));
            return output;
        }

        static Grid EventColumns()
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(133) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(121) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(167) });
            return grid;
        }

        static void Put(Grid grid, int column, UIElement item)
        {
            Grid.SetColumn(item, column);
            grid.Children.Add(item);
        }

        static string Status(bool blackout) { return blackout ? "No Trade" : "Normal"; }

        Button StatusButton(string name, bool blackout, Action click, string context)
        {
            var button = MakeButton(Status(blackout), click, context + ": " + Status(blackout)
                + ". Change to " + Status(!blackout));
            Register(name, button);
            button.HorizontalAlignment = HorizontalAlignment.Left;
            button.VerticalAlignment = VerticalAlignment.Center;
            button.Background = blackout ? SoftRed : SoftGreen;
            button.Foreground = blackout ? Red : Green;
            button.BorderBrush = Ink(blackout ? "#ECB6BE" : "#B5D9C6");
            button.ContentTemplate = (DataTemplate)Window.Resources["EditableStatus"];
            button.FontSize = 12;
            button.MinWidth = 99;
            button.Padding = new Thickness(9, 4, 9, 4);
            button.MinHeight = 28;
            button.ToolTip = "Change to " + Status(!blackout);
            ToolTipService.SetShowOnDisabled(button, true);
            return button;
        }

        bool IsInSavePeriod(DateTime day)
        {
            DateTime current = today().Date;
            return current == displayedDay && CalendarDraft.InPeriod(day, current, draft.PeriodEnd(current));
        }

        void ToggleDay(DateTime day)
        {
            if (busy || !IsInSavePeriod(day)) return;
            if (draft.Strategies.Count > 0) { ShowDay(day); return; }
            draft.Overrides[day] = !draft.IsBlocked(day, catalog);
            SaveDraft();
        }

        void ResetDay(DateTime day)
        {
            if (busy || !IsInSavePeriod(day) || !draft.Overrides.Remove(day)) return;
            SaveDraft();
        }

        string Reason(DateTime day)
        {
            if (draft.Overrides.ContainsKey(day)) return "Manual Override";
            var events = catalog.On(day).ToArray();
            if (day > catalog.Through && events.Length == 0) return "Outside event catalog";
            if (events.Length == 0) return "No calendar events";
            return draft.IsBlocked(day, catalog) ? "Blackout rule" : "Event rules";
        }

        FrameworkElement EventRow(DateTime day, ChangeSet plan)
        {
            var row = EventColumns();
            row.Tag = day;
            var date = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            bool pending = !busy && ReadyToSave(plan) && plan.IsAddition(day);
            var dateLine = new StackPanel { Orientation = Orientation.Horizontal };
            dateLine.Children.Add(Label(day.ToString("MMM d, yyyy", English), 14, Navy, true));
            if (pending)
            {
                var badge = Badge("New", Blue, Brushes.White);
                badge.Padding = new Thickness(5, 1, 5, 2);
                badge.Margin = new Thickness(5, 0, 0, 0);
                dateLine.Children.Add(badge);
            }
            date.Children.Add(dateLine);
            date.Children.Add(Label(day.ToString("dddd", English), 12, Slate));
            Put(row, 0, date);

            var details = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var entries = catalog.On(day).ToArray();
            bool overridden = draft.Overrides.ContainsKey(day) || draft.Strategies.Any(s => s.Overrides.ContainsKey(day));
            bool blackout = plan.Desired.ContainsKey(day) && plan.Desired[day];
            bool tatDate = HasTatDate(day);
            foreach (var item in entries)
            {
                var tag = Badge(item.Label, SoftBlue, Blue);
                tag.Margin = new Thickness(0, 0, 7, 0);
                var title = Label(item.Title, 13, Navy);
                // DockPanel lets the event title wrap at smaller window widths.
                var entry = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
                DockPanel.SetDock(tag, Dock.Left);
                tag.VerticalAlignment = VerticalAlignment.Center;
                entry.Children.Add(tag);
                entry.Children.Add(title);
                details.Children.Add(entry);
            }
            if (entries.Length == 0 && overridden)
                details.Children.Add(Label(blackout ? "Local blackout date" : "Local date", 13, Navy));
            if (tatDate)
                details.Children.Add(Label("TAT blackout · " + ActualStatus(day), 12, Blue, true));
            Put(row, 1, details);
            string suffix = day.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            var status = StatusButton("Status_" + suffix, blackout, () => ToggleDay(day), Date(day) + " local plan");
            if (tatDate && !blackout)
            {
                status.Background = SoftBlue;
                status.Foreground = Blue;
                status.BorderBrush = LineBrush;
            }
            status.ToolTip = "Change the local plan to " + Status(!blackout);
            if (plan.HasStrategies)
            {
                status.Content = PlannedStatus(day, plan);
                status.ToolTip = "Edit global or strategy settings for this date";
                AutomationProperties.SetName(status, Date(day) + " · " + status.Content + " · " + status.ToolTip);
            }
            Put(row, 2, status);

            var reason = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            bool custom = draft.Strategies.Any(s => s.Overrides.ContainsKey(day) ||
                entries.Any(entry => s.Rules.ContainsKey(entry.Key)));
            var marker = Label(custom ? "Strategy settings" : Reason(day), 12, overridden ? Gold : Slate, overridden);
            var explanation = new DockPanel();
            if (overridden && !plan.HasStrategies)
            {
                var reset = Register("Reset_" + suffix, MakeButton("Reset", () => ResetDay(day), "Reset override for " + Date(day)));
                reset.ToolTip = "Use the event rules for this date";
                reset.MinHeight = 25;
                reset.Padding = new Thickness(6, 2, 6, 2);
                reset.FontSize = 11;
                DockPanel.SetDock(reset, Dock.Right);
                explanation.Children.Add(reset);
            }
            explanation.Children.Add(marker);
            reason.Children.Add(explanation);
            if (pending)
            {
                int missing = plan.Changes[day].Add.Count;
                reason.Children.Add(Label(missing == plan.Included.Count ? "Missing in TAT" :
                    "Missing on " + missing + " of " + plan.Included.Count + " schedules", 12, Blue, true));
            }
            Put(row, 3, reason);
            return new Border
            {
                Tag = day, Padding = new Thickness(13, 8, 13, 8), BorderBrush = LineBrush,
                BorderThickness = new Thickness(0, 0, 0, 1), MinHeight = 54, Child = row
            };
        }

        void AddManualDate()
        {
            DateTime current = today().Date;
            DateTime latest = draft.PeriodEnd(current);
            if (current >= latest) return;
            DateTime earliest = PeriodStart(current);
            var dialog = new CalendarDialog(Window, "ManualBlackoutDialog", "Add Blackout Date",
                "Choose a New York trading date in the save period to mark as No Trade.", 500);
            var scope = draft.Strategies.Count == 0 ? null : DayScope(dialog);
            var picker = new DatePicker
            {
                SelectedDateFormat = DatePickerFormat.Long, DisplayDate = earliest,
                DisplayDateStart = earliest, DisplayDateEnd = latest, SelectedDate = earliest,
                Language = System.Windows.Markup.XmlLanguage.GetLanguage("en-US"),
                HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 235
            };
            dialog.Register(picker, "ManualDate");
            AutomationProperties.SetName(picker, "Blackout date in the save period");
            dialog.Content.Children.Add(picker);
            var validation = Label("", 12, Red);
            validation.Visibility = Visibility.Collapsed;
            validation.Margin = new Thickness(0, 5, 0, 0);
            dialog.Content.Children.Add(validation);
            var save = dialog.Button("SaveBlackout", "Add Blackout Date", null, true);
            Action showInvalidDate = delegate
            {
                validation.Text = "Choose a date between " + earliest.ToString("MMM d, yyyy", English) + " and "
                    + latest.ToString("MMM d, yyyy", English) + ".";
                validation.Visibility = Visibility.Visible;
                save.IsEnabled = false;
            };
            Func<bool> isValid = () => picker.SelectedDate.HasValue && IsInSavePeriod(picker.SelectedDate.Value);
            save.Click += delegate
            {
                if (!isValid())
                {
                    showInvalidDate();
                    picker.Focus();
                    return;
                }
                DayValues(scope == null ? 0 : scope.SelectedIndex)[picker.SelectedDate.Value.Date] = true;
                month = First(picker.SelectedDate.Value);
                dialog.Window.DialogResult = true;
            };
            picker.DateValidationError += delegate(object sender, DatePickerDateValidationErrorEventArgs args)
            {
                args.ThrowException = false;
                showInvalidDate();
            };
            picker.SelectedDateChanged += delegate
            {
                if (isValid())
                {
                    validation.Visibility = Visibility.Collapsed;
                    save.IsEnabled = true;
                }
                else showInvalidDate();
            };
            if (dialog.Window.ShowDialog() == true)
            {
                viewScroll = null;
                SaveDraft();
            }
        }

        FrameworkElement BuildCalendar(ChangeSet plan)
        {
            DateTime current = displayedDay;
            DateTime last = draft.PeriodEnd(current);
            bool hasDates = current < last;
            DateTime firstMonth = First(PeriodStart(current));
            var output = new DockPanel();
            var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var add = Register("AddBlackout", MakeButton("+  Add Blackout Date", AddManualDate));
            add.IsEnabled = hasDates;
            add.Margin = new Thickness(0, 0, 9, 0);
            actions.Children.Add(add);
            actions.Children.Add(CalendarNavigation(firstMonth, First(last), hasDates));
            DockPanel.SetDock(actions, Dock.Right);
            bar.Children.Add(actions);
            bar.Children.Add(Register("Month", Label(month.ToString("MMMM yyyy", English), 20, Navy, true)));
            AtTop(output, bar);
            AtBottom(output, CatalogFootnote());

            var shell = new DockPanel();
            var week = new UniformGrid { Columns = 7, Rows = 1, Margin = new Thickness(8, 0, 8, 0) };
            foreach (string day in new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" })
            {
                var label = Label(day, 12, Slate, true);
                label.Margin = new Thickness(9, 7, 0, 7);
                week.Children.Add(label);
            }
            AtTop(shell, week);

            var legend = new WrapPanel { Margin = new Thickness(8, 7, 8, 8) };
            // Match the disabled button surface in Main.xaml while keeping the legend text legible.
            var outsideFill = OutsidePeriod.Clone();
            outsideFill.Opacity = 0.52;
            foreach (var item in new[] { Badge("No Trade · local plan", SoftRed, Red), Badge("Manual Override", SoftGold, Gold),
                Badge("Calendar event", SoftBlue, Blue), Badge("Outside save period", outsideFill, Slate) })
            {
                item.Margin = new Thickness(0, 0, 6, 0);
                legend.Children.Add(item);
            }
            if (snapshot != null)
                legend.Children.Add(Badge("TAT blackout · already in TAT", Ink("#E8EDF4"), Navy));
            AtBottom(shell, legend);
            var days = Register("Days", new UniformGrid { Columns = 7, Rows = 6, Margin = new Thickness(8, 0, 8, 0) });
            DateTime first = month.AddDays(-((int)month.DayOfWeek + 6) % 7);
            int remaining = (LastCalendarDate - first).Days;
            for (int i = 0; i < 42; i++)
                days.Children.Add(i <= remaining ? (UIElement)CalendarDay(first.AddDays(i), plan) : new Border());
            shell.Children.Add(Scroll(days));
            output.Children.Add(Surface(shell));
            return output;
        }

        Button CalendarDay(DateTime day, ChangeSet comparison)
        {
            if (!comparison.InPeriod(day))
            {
                string outside = Date(day) + " · Outside save period";
                var disabled = new Button
                {
                    Content = day.Day.ToString(English), Tag = day, IsEnabled = false,
                    Background = OutsidePeriod, Foreground = Navy, BorderBrush = LineBrush,
                    ToolTip = outside
                };
                AutomationProperties.SetName(disabled, outside);
                ToolTipService.SetShowOnDisabled(disabled, true);
                StyleCalendarDay(disabled);
                return disabled;
            }
            var events = catalog.On(day).ToArray();
            bool overridden = draft.Overrides.ContainsKey(day) || draft.Strategies.Any(s => s.Overrides.ContainsKey(day));
            bool blackout = comparison.Desired.ContainsKey(day) && comparison.Desired[day];
            bool tatDate = HasTatDate(day);
            var stack = new StackPanel();
            var number = new DockPanel();
            bool pending = !busy && ReadyToSave(comparison) && comparison.IsAddition(day);
            if (pending)
            {
                var badge = CalendarChip("New", Blue, Brushes.White);
                DockPanel.SetDock(badge, Dock.Right);
                number.Children.Add(badge);
            }
            number.Children.Add(day.Month == month.Month
                ? Label(day.Day.ToString(English), 14, Navy, true)
                : Label(day.ToString("MMM d", English), 12, Navy, true));
            stack.Children.Add(number);
            if (blackout || overridden || tatDate || events.Length != 0)
            {
                var plan = new WrapPanel();
                var status = Label(PlannedStatus(day, comparison), 11, blackout ? Red : Navy, true);
                status.Margin = new Thickness(0, 0, 5, 0);
                plan.Children.Add(status);
                if (overridden) plan.Children.Add(CalendarChip("Manual Override", SoftGold, Gold));
                stack.Children.Add(plan);
            }
            if (events.Length != 0 || tatDate)
            {
                var tags = new WrapPanel { Margin = new Thickness(0, 1, 0, 0) };
                foreach (var entry in events) tags.Children.Add(CalendarChip(entry.Label, SoftBlue, Blue));
                if (tatDate) tags.Children.Add(CalendarChip("TAT blackout", Ink("#E8EDF4"), Navy));
                stack.Children.Add(tags);
            }
            string accessible = Date(day) + " · Local plan: " + PlannedStatus(day, comparison) +
                (comparison.HasStrategies ? " · Edit global or strategy settings" : " · " + Reason(day));
            if (pending) accessible += " · New blackout date for TAT";
            if (tatDate) accessible += " · TAT blackout: " + ActualStatus(day);
            if (events.Length > 0) accessible += " · " + String.Join(" · ", events.Select(item => item.Title));
            var button = MakeButton("", () => ShowDay(day), accessible);
            button.Content = stack;
            button.Tag = day;
            StyleCalendarDay(button);
            button.Background = blackout ? SoftRed : Brushes.White;
            button.BorderBrush = blackout ? Ink("#ECB6BE") : LineBrush;
            button.ToolTip = accessible;
            return button;
        }

        static void StyleCalendarDay(Button button)
        {
            button.MinHeight = 62;
            button.VerticalContentAlignment = VerticalAlignment.Top;
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.Padding = new Thickness(7, 3, 7, 3);
            button.Margin = new Thickness(1);
        }

        static Border CalendarChip(string text, Brush background, Brush foreground)
        {
            var chip = Badge(text, background, foreground);
            chip.Padding = new Thickness(3, 0, 3, 0);
            chip.Margin = new Thickness(0, 0, 3, 1);
            return chip;
        }

        void ShowDay(DateTime day)
        {
            if (busy || !IsInSavePeriod(day)) return;
            if (draft.Strategies.Count > 0) { StrategyDay(day); return; }
            bool blackout = draft.IsBlocked(day, catalog);
            bool overridden = draft.Overrides.ContainsKey(day);
            var dialog = new CalendarDialog(Window, "DayDialog", Date(day),
                "Local plan  ·  " + Status(blackout) + "  ·  " + Reason(day), 505);
            var events = catalog.On(day).ToArray();
            foreach (var entry in events) dialog.Line(entry.Title + "  ·  " + Status(draft.Rules[entry.Key]) + " rule");
            if (!blackout && events.Any(item => item.Key == "closed"))
            {
                dialog.Line(overridden && events.Any(item => draft.Rules[item.Key])
                    ? "Choose Reset Override to use the event rules and block this date."
                    : "Choose Change to No Trade to block only this date.");
            }
            if (HasTatDate(day))
            {
                dialog.Line("TAT blackout  ·  " + ActualStatus(day));
                dialog.Line("Editing the local plan leaves TAT as it is. Dates entered outside Calendar Manager stay in TAT when you save.");
            }
            var change = dialog.Button("DayStatus", "Change to " + Status(!blackout), delegate
            {
                if (IsInSavePeriod(day)) draft.Overrides[day] = !blackout;
            }, true);
            change.ToolTip = "Set a manual override in the local calendar";
            if (overridden)
                dialog.Button("DayClear", "Reset Override", delegate
                {
                    if (IsInSavePeriod(day)) draft.Overrides.Remove(day);
                }, false);
            if (dialog.Window.ShowDialog() == true) SaveDraft();
        }

        FrameworkElement BuildRules()
        {
            var output = new DockPanel { MinWidth = 700, MaxWidth = 820, HorizontalAlignment = HorizontalAlignment.Left };
            var controls = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            AtTop(output, StrategyBar());
            var strategy = selectedStrategy;
            var restore = Register("RestoreDefaults", MakeButton(strategy == null ? "Restore Defaults" : "Reset strategy", RestoreRules));
            DockPanel.SetDock(restore, Dock.Right);
            controls.Children.Add(restore);
            DateTime current = displayedDay;
            DateTime last = draft.PeriodEnd(current);
            int planned = draft.Plan(catalog, current, strategy).Count(item => item.Value);
            int overrides = (strategy == null ? draft.Overrides : strategy.Overrides).Keys.Count(day => day > current && day <= last);
            controls.Children.Add(Label(planned + (planned == 1 ? " blackout date" : " blackout dates")
                + "  ·  " + overrides + (overrides == 1 ? " manual override" : " manual overrides") + " in the save period", 13, Slate));
            AtTop(output, controls);

            var table = new DockPanel();
            var header = RuleColumns();
            Put(header, 0, Label("Event category", 12, Slate, true));
            Put(header, 1, Label(strategy == null ? "Default rule" : "Global rule", 12, Slate, true));
            Put(header, 2, Label(strategy == null ? "Edit global rule" : "Strategy rule", 12, Slate, true));
            AtTop(table, new Border
            {
                Background = Ink("#F2F6FB"), Child = header, BorderBrush = LineBrush, BorderThickness = new Thickness(0, 0, 0, 1),
                CornerRadius = new CornerRadius(8, 8, 0, 0)
            });
            var rules = Register("RulesList", new StackPanel());
            var defaults = new CalendarDraft().Rules;
            foreach (string key in new[] { "decision", "closed", "first", "strategy", "short", "cpi", "jobs" })
            {
                var series = catalog.Series.Single(item => item.Key == key);
                var rule = RuleColumns();
                var category = new DockPanel();
                var tag = Badge(series.Label, SoftBlue, Blue);
                tag.Margin = new Thickness(0, 0, 8, 0);
                DockPanel.SetDock(tag, Dock.Left);
                category.Children.Add(tag);
                category.Children.Add(Label(series.Title, 14, Navy, true));
                category.VerticalAlignment = VerticalAlignment.Center;
                Put(rule, 0, category);
                Put(rule, 1, Label(Status(strategy == null ? defaults[key] : draft.Rules[key]), 13, Slate));
                if (strategy == null)
                    Put(rule, 2, StatusButton("Rule_" + key, draft.Rules[key], delegate
                    {
                        draft.Rules[key] = !draft.Rules[key];
                        SaveDraft();
                    }, series.Title));
                else
                {
                    int choice = Choice(strategy.Rules, key);
                    var picker = Pick("Rule_" + key, series.Title + " for " + strategy.Name,
                        new[] { "Use global", "Normal", "No Trade" }, choice, index =>
                        {
                            SetChoice(strategy.Rules, key, index);
                            SaveDraft();
                        });
                    if (choice != 0) picker.Foreground = choice == 2 ? Red : Green;
                    Put(rule, 2, picker);
                }
                rules.Children.Add(new Border { Child = rule, BorderBrush = LineBrush, BorderThickness = new Thickness(0, 0, 0, 1), MinHeight = 50 });
            }
            table.Children.Add(Scroll(rules));
            var card = Surface(table);
            card.VerticalAlignment = VerticalAlignment.Top;
            output.Children.Add(card);
            return output;
        }

        static Grid RuleColumns()
        {
            var grid = new Grid { Margin = new Thickness(13, 7, 13, 7) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(155) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(148) });
            return grid;
        }

        void RestoreRules()
        {
            DateTime reviewedDay = displayedDay;
            var strategy = selectedStrategy;
            string title = strategy == null ? "Restore Defaults" : "Reset strategy";
            var dialog = new CalendarDialog(Window, "RestoreDefaultsDialog", title,
                strategy == null ? "Restore the seven global event rules for " + AccessName +
                " and clear global overrides in the save period. Strategy exceptions stay in place." :
                "Reset all event rules and dates in the save period for " + strategy.Name +
                " to follow global settings. Other strategies stay unchanged.", 520);
            dialog.Button("ConfirmRestore", title, delegate { }, true);
            if (dialog.Window.ShowDialog() != true) return;
            if (today().Date != reviewedDay)
            {
                notice = "The New York date changed. Review the new save period before restoring defaults.";
                Render();
                return;
            }
            if (strategy == null) draft.RestoreDefaults(reviewedDay);
            else
            {
                strategy.Rules.Clear();
                foreach (var date in strategy.Overrides.Keys.Where(IsInSavePeriod).ToArray())
                    strategy.Overrides.Remove(date);
            }
            SaveDraft();
        }
    }
}
