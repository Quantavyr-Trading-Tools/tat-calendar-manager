using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace TatCalendar
{
    internal sealed partial class MainWindow
    {
        bool busy;
        Target target;
        CalendarStore snapshot;
        string connection;
        string AccessName { get { return live ? "LIVE" : "TEST"; } }
        const string ActivationNote = "Today's tasks stay unchanged. Check the dates in TAT after a TAT restart or the next midnight reset (computer time).";

        static string CountLabel(int count, string singular)
        {
            return count + " " + singular + (count == 1 ? "" : "s");
        }

        bool AllowRead(Target selected)
        {
            bool reload = snapshot != null;
            var dialog = new CalendarDialog(Window, "ReadDialog",
                (reload ? "Reload from TAT " : "Read from TAT ") + selected.Name,
                "Read current schedules and blackout dates from TAT " + selected.Name + "?", 550);
            dialog.PathLine(selected.Database);
            dialog.Line(reload
                ? "This reloads the TAT dates shown in the calendar. Your local edits stay in place. Nothing is written to TAT."
                : "Compare TAT dates with your local plan. You decide later whether to save.");
            if (!reload) ((Button)dialog.Window.FindName("Cancel")).Content = "Work offline";
            dialog.Button("AllowRead", "Read from TAT", delegate { }, true);
            return dialog.Window.ShowDialog() == true;
        }

        static string AccessError(Exception error)
        {
            if (error is UnauthorizedAccessException)
                return "Windows denied access. Check the user account and file permissions.";
            if (error is FileNotFoundException || error is DirectoryNotFoundException)
                return "The selected file is no longer available. Find TAT again.";
            if (error is InvalidDataException || (error is IOException && error.HResult == unchecked((int)0x80131620)))
                return error.Message;
            return "Unable to verify TAT data. Check the database format, file permissions and available storage.";
        }

        void Discover()
        {
            if (busy) return;
            target = null;
            snapshot = null;
            try
            {
                var matches = Target.Find(local, live);
                if (matches.Count == 0) connection = "No " + AccessName + " database found";
                else if (matches.Count > 1) connection = "Multiple " + AccessName + " databases found";
                else
                {
                    target = matches[0];
                    connection = "Detected · access required";
                }
            }
            catch (Exception error) { connection = "TAT unavailable"; notice = AccessError(error); }
        }

        void ValidateTarget(Target selected)
        {
            var files = Target.Find(local, selected.Live);
            Target.Require(files.Count == 1 && String.Equals(files[0].Database, selected.Database,
                StringComparison.OrdinalIgnoreCase), "The TAT database path changed or became ambiguous. Find TAT again.");
        }

        async void RequestRead()
        {
            if (busy || target == null) return;
            var selected = target;
            offeredRead.Add(live);
            if (!AllowRead(selected)) return;
            await AccessDatabase(selected, null);
        }

        async Task<bool> AccessDatabase(Target selected, ChangeSet plan)
        {
            busy = true;
            bool saved = false;
            CalendarStore refreshed = null;
            string message = null;
            connection = plan == null ? "Reading TAT…" : "Verifying changes…";
            notice = null;
            Render();
            try
            {
                if (plan != null)
                {
                    await Task.Run(() =>
                    {
                        ValidateTarget(selected);
                        using (updates.HoldCurrent())
                        using (draft.HoldCurrent())
                        {
                            Target.Require(plan.End == draft.PeriodEnd(plan.Day), "The save period changed. Review the dates again.");
                            plan.Source.Save(plan);
                        }
                    });
                    saved = true;
                }
                refreshed = await Task.Run(() =>
                {
                    ValidateTarget(selected);
                    return new CalendarStore(selected, today);
                });
                if (saved) message = "Saved and verified " + CountLabel(plan.Changes.Count, "date") +
                    " on " + CountLabel(plan.ChangedTemplates.Count, "schedule") + " in TAT " + selected.Name +
                    ". Backup verified. " + ActivationNote;
            }
            catch (Exception error)
            {
                message = (saved ? "Changes were verified, but reloading failed. " + ActivationNote + " " :
                    plan == null ? "" : "Save to TAT " + selected.Name + " could not be verified. ") + AccessError(error);
            }
            finally
            {
                Window.Dispatcher.Invoke(new Action(delegate
                {
                    busy = false;
                    snapshot = refreshed;
                    if (snapshot == null)
                    {
                        // The file may have moved or become ambiguous during access.
                        // Only refresh discovery metadata. A new read needs consent.
                        Discover();
                    }
                    else connection = "Connected · " + CountLabel(snapshot.Rows.Count, "active schedule");
                    if (saved) { initialPlan = PlanIdentity(); strategyReview = false; }
                    notice = message;
                    Render();
                }));
            }
            if (plan != null)
            {
                if (saved && refreshed != null)
                    SaveResult("Saved to TAT " + selected.Name, "Updated " + CountLabel(plan.Changes.Count, "date") +
                        " on " + CountLabel(plan.ChangedTemplates.Count, "schedule") + ". Changes verified.");
                else SaveResult(saved ? "Saved, but reload failed" : "Save not verified", message);
            }
            return saved && refreshed != null;
        }

        static string AccessDate(DateTime date)
        {
            return date.ToString("ddd, MMM d, yyyy", CultureInfo.InvariantCulture);
        }

        static TabItem AccessTab(string title, string name, IEnumerable<string> lines, CalendarDialog dialog)
        {
            var panel = new StackPanel();
            dialog.Register(panel, name);
            foreach (string line in lines)
            {
                panel.Children.Add(new TextBlock { Text = line, TextWrapping = TextWrapping.Wrap, FontSize = 14,
                    Margin = new Thickness(10, 7, 10, 7), Foreground = new SolidColorBrush(Color.FromRgb(23,32,51)) });
            }
            if (panel.Children.Count == 0) panel.Children.Add(new TextBlock { Text = "None", Margin = new Thickness(10) });
            return new TabItem { Header = title, Padding = new Thickness(12, 6, 12, 6),
                Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = panel } };
        }

        IEnumerable<string> AccessInventory(ChangeSet plan)
        {
            foreach (var row in plan.Included)
            {
                string info = ChangeSet.Describe(row) + (plan.HasStrategies ? "    ·    " + plan.StrategyLabel(row) : "");
                if (!String.IsNullOrEmpty(row.Conflict)) info += "\nNeeds attention: " + row.Conflict;
                yield return info;
            }
        }

        IEnumerable<string> UpdateLines(ChangeSet plan)
        {
            foreach (var pair in plan.Changes)
                foreach (var ids in new[] { pair.Value.Add, pair.Value.Remove })
                {
                    if (ids.Count == 0) continue;
                    var rows = plan.Included.Where(r => ids.Contains(r.Id));
                    string action = (ids == pair.Value.Add ? "Add" : "Remove managed") + "    ·    " + AccessDate(pair.Key);
                    if (plan.HasStrategies)
                    {
                        yield return action + "    ·    " + String.Join("    ·    ", rows.GroupBy(plan.StrategyLabel)
                            .Select(g => g.Key + "  " + String.Join(", ", g.Select(r => "#" + r.Key))));
                        continue;
                    }
                    string names = String.Join(", ", rows.Select(r => r.Name).Where(name => !String.IsNullOrWhiteSpace(name)));
                    yield return action + (names.Length == 0 ? "" : "    ·    " + names) +
                        "    ·    Schedule IDs: " + String.Join(", ", ids);
                }
        }

        IEnumerable<string> LocalLines(ChangeSet plan)
        {
            foreach (var entry in plan.Desired.Where(p => p.Value))
            {
                string reason = draft.Overrides.ContainsKey(entry.Key) ? "Manual Override" :
                    String.Join(" / ", catalog.On(entry.Key).Select(s => s.Title));
                if (plan.HasStrategies)
                {
                    if (plan.Source == null)
                        reason = String.Join(", ", new Strategy[] { null }.Concat(draft.Strategies)
                            .Where(s => draft.IsBlocked(entry.Key, catalog, s))
                            .Select(s => s == null ? CalendarDraft.Global : s.Name));
                    else if (plan.PlannedCount(entry.Key) < 0) reason = CalendarDraft.Global;
                    else reason = String.Join(", ", plan.Included.Where(row =>
                    {
                        Strategy strategy;
                        plan.Assignments.TryGetValue(row.Id, out strategy);
                        return draft.IsBlocked(entry.Key, catalog, strategy);
                    }).Select(plan.StrategyLabel).Distinct());
                }
                yield return AccessDate(entry.Key) + "    ·    " + reason;
            }
        }

        bool ReviewPlan(ChangeSet plan)
        {
            if (plan.NeedsSchedule)
            {
                ExplainSchedules(plan);
                return false;
            }
            bool online = plan.Source != null;
            bool saving = ReadyToSave(plan);
            bool verified = online && plan.Source.OwnershipVerified;
            bool showSchedules = online && plan.Source.Rows.Count > 0;
            string title = !online ? "Local Calendar Preview" : saving ? "Review before saving" :
                showSchedules && !String.IsNullOrEmpty(plan.Block) ? "Review schedules" : "Blackout dates";
            var dialog = new CalendarDialog(Window, "PreviewDialog", title + "   ·   " + AccessName,
                saving ? CountLabel(plan.Changes.Count, "date") + " to update on " +
                    CountLabel(plan.ChangedTemplates.Count, "schedule") + "    ·    " + plan.Scope
                    : CountLabel(plan.Desired.Count(p => p.Value), "planned blackout date") + "    ·    " + plan.Scope, 790);
            dialog.Line("Save period  ·  " + PeriodLabel(plan) + "    ·    Dates outside this period stay unchanged.");
            string warning = CatalogWarning(plan);
            if (warning != null) dialog.Notice(warning);
            if (online) dialog.PathLine(plan.Source.TargetDb.Database);

            if (!online) dialog.Line("Only your local plan is shown. TAT will stay unchanged.");
            else if (updates.Damaged) dialog.Notice("Refresh the unreadable calendar source before saving to TAT.");
            else if (!String.IsNullOrEmpty(plan.Block)) dialog.Notice(plan.Block);
            else if (!draft.Persistent || unsaved) dialog.Notice("The local plan could not be saved. Saving to TAT is unavailable.");
            else if (!saving) dialog.Line("There are no updates to save. Existing manual dates stay in TAT.");
            else if (plan.PreviouslyLimited)
                dialog.Notice("Your previous selection covered only some schedules. This version updates all active trade schedules. Check the list before continuing.");
            if (!updates.Damaged && (updates.Warning || refreshError != null))
                dialog.Notice("Check calendar sources. Some dates use earlier updates or built-in data.");
            if (showSchedules)
            {
                var details = new List<string> { CountLabel(plan.Included.Count, "active schedule") };
                if (!verified) details.Add("Ownership unknown");
                if (plan.Preserved > 0) details.Add(plan.Preserved + (plan.Preserved == 1 ?
                    " manual entry preserved" : " manual entries preserved"));
                dialog.Line(String.Join("    ·    ", details));
            }

            var tabs = new TabControl { Height = Math.Max(135, Math.Min(290, SystemParameters.WorkArea.Height - 430)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(216,225,237)) };
            if (saving)
            {
                tabs.Items.Add(AccessTab("Dates to update", "PreviewChanges", UpdateLines(plan), dialog));
            }
            if (showSchedules)
            {
                tabs.Items.Add(AccessTab("Schedules", "PreviewInventory", AccessInventory(plan), dialog));
                if (!verified) tabs.Items.Add(AccessTab("Existing dates", "PreviewExisting", plan.Source.Rows.SelectMany(r =>
                    r.Dates.Where(plan.InPeriod).Select(d => "Ownership unknown    ·    " +
                    AccessDate(d) + "    ·    " + ChangeSet.Describe(r))), dialog));
                else if (plan.Preserved > 0) tabs.Items.Add(AccessTab("Dates kept", "PreviewManual", plan.Included.SelectMany(r =>
                    r.Dates.Where(d => plan.InPeriod(d) && !r.Owned.Contains(d)).Select(d =>
                    "Keep    ·    " + AccessDate(d) + "    ·    " + ChangeSet.Describe(r))), dialog));
            }
            if (!saving)
            {
                tabs.Items.Add(AccessTab("Local plan", "PreviewPlan", LocalLines(plan), dialog));
                if (String.IsNullOrEmpty(plan.Block)) tabs.SelectedIndex = tabs.Items.Count - 1;
            }
            dialog.Content.Children.Add(tabs);
            if (!saving)
            {
                ((Button)dialog.Window.FindName("Cancel")).Content = "Close";
                dialog.Window.ShowDialog();
                return false;
            }
            var agree = new CheckBox { Content = "I have reviewed all active schedules and the dates to update in " + AccessName + ".",
                Margin = new Thickness(0, 14, 0, 0) };
            dialog.Register(agree, "ConfirmInventory");
            dialog.Footer.Children.Add(agree);
            var allow = dialog.Button("PermitWrite", "Allow Write Access", delegate { }, true);
            allow.IsEnabled = false;
            agree.Checked += delegate { allow.IsEnabled = true; };
            agree.Unchecked += delegate { allow.IsEnabled = false; };
            return dialog.Window.ShowDialog() == true && agree.IsChecked == true && ReadyToSave(plan);
        }

        bool ConfirmPlan(ChangeSet plan)
        {
            string token = plan.Source.TargetDb.Name;
            var dialog = new CalendarDialog(Window, "ConfirmationDialog", "Save to TAT " + token + "?",
                "Update " + CountLabel(plan.ChangedTemplates.Count, "schedule") +
                " in the " + token + " database?", 590);
            dialog.PathLine(plan.Source.TargetDb.Database);
            dialog.Line("Save period  ·  " + PeriodLabel(plan) + " (New York)");
            string warning = CatalogWarning(plan);
            if (warning != null) dialog.Notice(warning);
            int additions = plan.Changes.Values.Sum(p => p.Add.Count);
            int removals = plan.Changes.Values.Sum(p => p.Remove.Count);
            dialog.Line(CountLabel(plan.Changes.Count, "distinct date") + "    ·    " +
                CountLabel(additions, "addition") + "    ·    " + CountLabel(removals, "removal"));
            dialog.Line("A full database backup will be verified before saving.");
            dialog.Notice(ActivationNote + " Calendar Manager will not restart TAT.");
            dialog.Line("Make sure no other tool manages these dates. Type " + token + " to confirm.");
            var field = new TextBox { Padding = new Thickness(9), MaxLength = 12 };
            AutomationProperties.SetName(field, "Type " + token + " to confirm");
            dialog.Register(field, "ConfirmToken");
            dialog.Content.Children.Add(field);
            var apply = dialog.Button("CommitWrite", "Save to TAT", delegate { }, true);
            apply.IsEnabled = false;
            field.TextChanged += delegate { apply.IsEnabled = field.Text == token; };
            dialog.Window.Loaded += delegate { field.Focus(); };
            return dialog.Window.ShowDialog() == true && field.Text == token;
        }

        void SaveResult(string title, string details)
        {
            var dialog = new CalendarDialog(Window, "SaveResultDialog", title, details, 455);
            var ok = (Button)dialog.Window.FindName("Cancel");
            ok.Content = "OK";
            ok.IsDefault = true;
            ok.Style = (Style)Window.Resources["Primary"];
            dialog.Window.ShowDialog();
        }

        bool DirectTestSave(ChangeSet plan)
        {
            return ReadyToSave(plan) && !live && target != null && !target.Live &&
                plan.Source.TargetDb == target && plan.Source.OwnershipVerified &&
                !plan.HasStrategies && !strategyReview && !plan.PreviouslyLimited && CatalogWarning(plan) == null &&
                !updates.Warning && refreshError == null;
        }

        async void Preview(Action afterSave, bool saveButton = false)
        {
            if (busy) return;
            var plan = new ChangeSet(snapshot, draft, catalog, today().Date);
            if (afterSave != null && !ReadyToSave(plan)) return;
            if (plan.Source != null && plan.Source.OwnershipVerified && String.IsNullOrEmpty(plan.Block) &&
                plan.Changes.Count == 0 && draft.Persistent && !unsaved && !updates.Damaged)
            {
                notice = "Nothing changed in TAT " + AccessName + ". No updates needed for " +
                    PeriodLabel(plan) + " based on the last read.";
                Render();
                SaveResult("Nothing to save", "No changes for TAT " + AccessName + " since the last read.");
                return;
            }
            bool direct = saveButton && afterSave == null && DirectTestSave(plan);
            if (!direct && !ReviewPlan(plan)) return;
            try { draft.CheckCurrent(); }
            catch (Exception error) { notice = AccessError(error); Render(); SaveResult("Not saved", notice); return; }
            if (!direct && !ConfirmPlan(plan)) return;
            if (snapshot != plan.Source || target != snapshot.TargetDb || today().Date != plan.Day ||
                draft.PeriodEnd(plan.Day) != plan.End)
            {
                notice = "The target or save period changed. Reload from TAT and review the plan again.";
                Render();
                SaveResult("Not saved", notice);
                return;
            }
            bool saved = await AccessDatabase(target, plan);
            if (saved && afterSave != null && Window.IsVisible && !busy)
            {
                await Window.Dispatcher.InvokeAsync(delegate
                {
                    if (!busy && Window.IsVisible && target == plan.Source.TargetDb && snapshot != null &&
                        initialPlan == PlanIdentity()) afterSave();
                });
            }
        }
    }
}
