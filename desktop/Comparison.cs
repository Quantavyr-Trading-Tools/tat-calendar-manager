using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace TatCalendar
{
    internal sealed partial class MainWindow
    {
        static string ScheduleHeading(CalendarStore source)
        {
            return source.HasTradeSchedules ? "No active trade schedules." : "No trade schedules configured.";
        }

        static string ScheduleStep(CalendarStore source)
        {
            return (source.HasTradeSchedules ? "Enable a trade schedule in TAT " :
                "Create and enable a trade schedule in TAT ") + source.TargetDb.Name;
        }

        // Use the effective changes from the same comparison used by Save to TAT.
        // One day missing on multiple schedules is still one new blackout date.
        FrameworkElement ComparisonBanner(ChangeSet plan, string confirmation)
        {
            string title, details, action = null;
            Brush background, foreground;
            if (plan.NeedsSchedule)
            {
                title = ScheduleHeading(plan.Source) + "  ·  Local planning only";
                details = ScheduleStep(plan.Source) + ", then choose Reload from TAT.";
                action = "How to save";
                background = SoftGold;
                foreground = Gold;
            }
            else if (!plan.CanApply && plan.End > catalog.Through)
            {
                title = "No updates planned for TAT " + AccessName;
                details = confirmation ?? "The comparison uses available events and your local overrides.";
                background = SoftBlue;
                foreground = Blue;
            }
            else if (!plan.CanApply)
            {
                title = "Blackout dates are up to date in TAT " + AccessName;
                details = confirmation ?? "No changes needed for this save period.";
                background = SoftGreen;
                foreground = Green;
            }
            else
            {
                var additions = plan.Changes.Keys.Where(plan.IsAddition).ToArray();
                int removals = plan.Changes.Values.Count(change => change.Remove.Count != 0);
                title = additions.Length == 0 ? CountLabel(removals, "blackout date") + " to remove" :
                    CountLabel(additions.Length, "new blackout date") + (removals == 0 ? "" : "  ·  " + removals + " to remove");
                title += "  ·  TAT " + AccessName;
                var dates = additions.Length > 0 ? additions : plan.Changes.Keys.ToArray();
                details = String.Join("   ·   ", dates.Take(6).Select(d => d.ToString("MMM d", English)));
                if (dates.Length > 6) details += "   +" + (dates.Length - 6) + " more";
                details += additions.Length == 0 ? "   ·   Only dates added by Calendar Manager can be removed."
                    : "   ·   Missing on one or more active schedules.";
                action = "Review dates";
                background = SoftBlue;
                foreground = Blue;
            }

            var panel = new DockPanel();
            if (action != null)
            {
                var review = Register(plan.NeedsSchedule ? "ScheduleHelp" : "ReviewDates",
                    MakeButton(action, () => Preview(null)));
                review.Margin = new Thickness(12, 0, 0, 0);
                review.VerticalAlignment = VerticalAlignment.Center;
                review.ToolTip = plan.NeedsSchedule ? "See how to set up a trade schedule in TAT." :
                    "Review all changes before deciding whether to save. Nothing is written automatically.";
                DockPanel.SetDock(review, Dock.Right);
                panel.Children.Add(review);
            }
            var text = new StackPanel();
            var heading = Register("CheckTitle", Label(title, 15, foreground, true));
            AutomationProperties.SetLiveSetting(heading, AutomationLiveSetting.Polite);
            text.Children.Add(heading);
            var description = Register("CheckDetails", Label(details, 13, Navy));
            description.Margin = new Thickness(0, 2, 0, 0);
            text.Children.Add(description);
            panel.Children.Add(text);
            return new Border
            {
                Child = panel, Background = background, BorderBrush = foreground,
                BorderThickness = new Thickness(3, 0, 0, 0), CornerRadius = new CornerRadius(4),
                Margin = new Thickness(0, 7, 0, 0), Padding = new Thickness(12, 7, 12, 8)
            };
        }

        void ExplainSchedules(ChangeSet plan)
        {
            var dialog = new CalendarDialog(Window, "PreviewDialog", "Saving to TAT " + AccessName + " is unavailable",
                CountLabel(plan.Desired.Count(pair => pair.Value), "planned blackout date") + "  ·  " + PeriodLabel(plan), 605);
            string warning = CatalogWarning(plan);
            if (warning != null) dialog.Notice(warning);
            var reason = new StackPanel();
            reason.Children.Add(Label(ScheduleHeading(plan.Source), 17, Gold, true));
            var explanation = Label(plan.Source.HasTradeSchedules
                ? "All trade schedules are inactive. Calendar Manager only updates active trade schedules."
                : "A trade template defines a strategy. TAT stores blackout dates on the schedule that runs it.", 14, Navy);
            explanation.Margin = new Thickness(0, 5, 0, 0);
            reason.Children.Add(explanation);
            dialog.Content.Children.Add(new Border
            {
                Child = reason, Background = SoftGold, Padding = new Thickness(14),
                CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 0, 15)
            });
            dialog.Line("1.  " + ScheduleStep(plan.Source) + ".");
            dialog.Line("2.  Choose Reload from TAT here and allow the calendar to read the schedules.");
            dialog.Line("3.  Review your blackout dates and choose Save to TAT when ready.");
            dialog.Line("You can keep planning locally. Nothing has been written to TAT.");
            dialog.PathLine(plan.Source.TargetDb.Database);
            ((Button)dialog.Window.FindName("Cancel")).Content = "Close";
            dialog.Button("ReloadSchedules", "Reload from TAT", delegate { }, true);
            if (dialog.Window.ShowDialog() == true) RequestRead();
        }
    }
}
