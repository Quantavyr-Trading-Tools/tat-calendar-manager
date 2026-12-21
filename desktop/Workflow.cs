using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace TatCalendar
{
    internal sealed partial class MainWindow
    {
        string initialPlan;
        readonly HashSet<bool> offeredRead = new HashSet<bool>();
        readonly Dictionary<DateTime, int> observed = new Dictionary<DateTime, int>();
        readonly HashSet<DateTime> manualDates = new HashSet<DateTime>();
        int selectedCount;
        bool sessionStarted, incompleteDates;

        // Invoked after the main window is visible. Starting a session never
        // grants permission, and TEST remains the starting instance.
        internal void BeginSession()
        {
            if (sessionStarted) return;
            sessionStarted = true;
            OfferRead();
        }

        void OfferRead()
        {
            if (sessionStarted && target != null && snapshot == null && !busy && offeredRead.Add(live))
                RequestRead();
        }

        void ReloadConnection()
        {
            if (busy) return;
            if (snapshot != null)
            {
                // Ask before discarding the last read. A cancelled reload leaves
                // the comparison and all local edits intact.
                RequestRead();
                return;
            }
            notice = null;
            Discover();
            Render();
            if (target != null) RequestRead();
        }

        // Compare user choices, independent of the current TAT snapshot. An
        // untouched local default or a refresh alone must never trigger a save on exit.
        string PlanIdentity()
        {
            return draft.PeriodDays + "|" + String.Join(",", draft.Rules.OrderBy(p => p.Key).Select(p => p.Key + "=" + p.Value)) + "|" +
                String.Join(",", draft.Overrides.OrderBy(p => p.Key).Select(p => p.Key.Ticks + "=" + p.Value)) + "|" + draft.StrategySection();
        }

        bool ReadyToSave(ChangeSet plan)
        {
            return plan.CanApply && draft.Persistent && !unsaved && !updates.Damaged;
        }

        void OnClosing(object sender, CancelEventArgs args)
        {
            args.Cancel = !MayLeaveInstance(null);
        }

        bool MayLeaveInstance(bool? next)
        {
            if (busy || !MayLeaveDraft()) return false;
            if (unsaved || snapshot == null || initialPlan == PlanIdentity()) return true;
            var plan = new ChangeSet(snapshot, draft, catalog, today().Date);
            if (!ReadyToSave(plan)) return true;

            bool switching = next.HasValue;
            var dialog = new CalendarDialog(Window, switching ? "SwitchDialog" : "ExitDialog",
                "Save to TAT " + AccessName + (switching ? " before switching?" : " before closing?"),
                "Your plan is saved on this computer. " + CountLabel(plan.Changes.Count, "date") +
                (plan.Changes.Count == 1 ? " differs" : " differ") + " from TAT " + AccessName + ".", 595);
            dialog.Line("Save period  ·  " + PeriodLabel(plan) + ". Dates outside this period stay unchanged.");
            bool review = false;
            dialog.Button("KeepLocal", switching ? "Switch without saving to TAT" : "Close without saving to TAT", delegate { }, false);
            dialog.Button("ReviewSave", "Review and save", () => review = true, true);
            if (dialog.Window.ShowDialog() != true) return false;
            if (!review) return true;
            Preview(delegate
            {
                if (switching) OpenInstance(next.Value);
                else Window.Close();
            });
            return false;
        }

        IEnumerable<DateTime> TatDates() { return observed.Keys; }
        bool HasTatDate(DateTime day) { return observed.ContainsKey(day); }

        string ActualStatus(DateTime day)
        {
            int count;
            if (!observed.TryGetValue(day, out count)) return "";
            if (incompleteDates) return CountLabel(count, "schedule") + " confirmed · some dates could not be verified";
            return count + " of " + CountLabel(selectedCount, "active schedule") +
                (manualDates.Contains(day) ? " · Manual dates stay in TAT" : "");
        }

        string Guide(ChangeSet plan)
        {
            if (busy) return "";
            if (!String.IsNullOrEmpty(notice)) return notice;
            if (!draft.Persistent || unsaved) return "The local plan could not be saved. Saving to TAT is unavailable.";
            if (updates.Damaged) return "Unreadable calendar cache. Refresh the affected source before saving to TAT.";
            if (snapshot == null || plan.NeedsSchedule || String.IsNullOrEmpty(plan.Block)) return "";
            return plan.Block;
        }

        void RenderConnection(ChangeSet plan)
        {
            // Derive both calendar views and the preview from the same scope.
            observed.Clear();
            manualDates.Clear();
            selectedCount = plan.Included.Count;
            incompleteDates = plan.Included.Any(row => !String.IsNullOrEmpty(row.Conflict)) ||
                (snapshot != null && !String.IsNullOrEmpty(snapshot.WriteBlockReason));
            foreach (var row in plan.Included)
                foreach (DateTime date in row.Dates.Where(plan.InPeriod))
                {
                    int count;
                    observed.TryGetValue(date, out count);
                    observed[date] = count + 1;
                    if (!incompleteDates && snapshot.OwnershipVerified && !row.Owned.Contains(date))
                        manualDates.Add(date);
                }

            bool connected = snapshot != null;
            bool available = ReadyToSave(plan);
            bool details = connected && !available && (snapshot.Rows.Count > 0 && !String.IsNullOrEmpty(plan.Block)
                || !String.IsNullOrEmpty(snapshot.WriteBlockReason) || unsaved || !draft.Persistent || updates.Damaged);
            var refresh = Control<Button>("Refresh");
            var read = Control<Button>("ReadAccess");
            var preview = Control<Button>("Preview");
            Control<Button>("TatLocation").IsEnabled = !busy;
            refresh.IsEnabled = !busy;
            refresh.Content = connected ? "Reload from TAT" : "Find TAT";
            refresh.ToolTip = connected
                ? "Read the current schedules and dates again. This keeps your local plan and never writes to TAT."
                : "Look for the local " + AccessName + " database. You decide whether to read it.";
            read.IsEnabled = !busy && target != null && !connected;
            read.Visibility = target != null && !connected ? Visibility.Visible : Visibility.Collapsed;
            refresh.Visibility = target == null || connected || !String.IsNullOrEmpty(notice)
                ? Visibility.Visible : Visibility.Collapsed;
            read.Style = (Style)Window.Resources["Primary"];
            preview.IsEnabled = !busy;
            bool direct = DirectTestSave(plan);
            preview.Content = direct ? "Save to TEST" : connected ? "Save to TAT" : "View dates";
            preview.Style = (Style)Window.Resources[connected ? (object)"Primary" : typeof(Button)];
            preview.ToolTip = direct ? "Update all active TEST schedules now. Choose Review dates to inspect changes first."
                : available ? "Review the changes for " + PeriodLabel(plan) + " before saving to TAT " + AccessName + "."
                : !connected ? "View your plan without changing TAT."
                : details || snapshot.Rows.Count == 0 ? "See why your plan cannot be saved to TAT."
                : "No updates needed based on the last read from TAT.";

            Control<TextBlock>("Connection").Text = connection;
            Control<TextBlock>("LocalState").Text = unsaved || !draft.Persistent ? "Local plan not saved" :
                draft.HasSavedDraft ? "Plan saved locally" : "Local plan";
            string summary;
            if (busy) summary = connection;
            else if (!connected) summary = CountLabel(plan.Desired.Count(p => p.Value), "planned blackout date") +
                "  ·  " + (target == null ? "Working offline" : "Read from TAT to compare dates");
            else if (details) summary = "Read only  ·  Select Save to TAT for details";
            else if (snapshot.Rows.Count == 0) summary = "Planning only  ·  No active schedules";
            else if (!available) summary = "No changes to save to TAT " + AccessName;
            else summary = "In this period  ·  " + CountLabel(plan.Changes.Count, "date") + " to update on " +
                CountLabel(plan.ChangedTemplates.Count, "schedule") + " in TAT " + AccessName;
            Control<TextBlock>("Pending").Text = summary;
        }
    }
}
