#if CHECK_UI
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace TatCalendar
{
    internal static partial class Tests
    {
        static T Ui<T>(Window window, string name) where T : FrameworkElement
        {
            var element = window.FindName(name) as T;
            if (element != null) return element;
            window.UpdateLayout();
            return UiDescendants(window).OfType<T>().Single(item => item.Name == name);
        }

        static void ClickUi(ButtonBase button)
        {
            Assert(button.IsEnabled, "Enabled control: " + button.Name);
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
        }

        static void ClickUi(Window window, string name)
        {
            ClickUi(Ui<ButtonBase>(window, name));
        }

        static void CancelUi(Window dialog)
        {
            Assert(Ui<Button>(dialog, "Cancel").IsCancel, "Cancel is available");
            dialog.DialogResult = false;
        }

        static Button UiDay(Window window, DateTime date)
        {
            return Ui<UniformGrid>(window, "Days").Children.OfType<Button>()
                .Single(button => date.Equals(button.Tag));
        }

        static void GoToUiMonth(Window window, DateTime date)
        {
            ClickUi(window, "Now");
            DateTime start = Today.AddDays(1);
            int months = (date.Year - start.Year) * 12 + date.Month - start.Month;
            for (int step = 0; step < months; step++) ClickUi(window, "Next");
            Assert(Ui<TextBlock>(window, "Month").Text == date.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
                "Calendar shows the requested month");
        }

        static IEnumerable<DependencyObject> UiDescendants(DependencyObject parent)
        {
            yield return parent;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
                foreach (var child in UiDescendants(VisualTreeHelper.GetChild(parent, i)))
                    yield return child;
        }

        static string UiText(DependencyObject element)
        {
            return String.Join("\n", UiDescendants(element).OfType<TextBlock>().Select(block => block.Text));
        }

        static void SeeUi(Window window, string message)
        {
            window.UpdateLayout();
            Assert(UiText(window).Contains(message), "Visible WPF text: " + message);
        }

        static void WaitUi(Window window)
        {
            var refresh = Ui<Button>(window, "Refresh");
            WaitUi(window, () => refresh.IsEnabled, "TAT access completed");
        }

        static void WaitUi(Window window, Func<bool> completed, string description)
        {
            var frame = new DispatcherFrame();
            var deadline = DateTime.UtcNow.AddSeconds(15);
            var timer = new DispatcherTimer(DispatcherPriority.Background, window.Dispatcher);
            timer.Interval = TimeSpan.FromMilliseconds(20);
            timer.Tick += delegate { frame.Continue = !completed() && DateTime.UtcNow < deadline; };
            timer.Start();
            try { Dispatcher.PushFrame(frame); }
            finally { timer.Stop(); }
            Assert(completed(), description);
        }

        sealed class UiDialogStep
        {
            internal readonly string Name;
            internal readonly Action<Window> Run;

            internal UiDialogStep(string name, Action<Window> run)
            {
                Name = name;
                Run = run;
            }
        }

        static void DriveDialogs(Window owner, Action open, params UiDialogStep[] steps)
        {
            Exception failure = null;
            DispatcherOperation pending = null;
            int completed = 0;
            Action queueNext = null;
            queueNext = delegate
            {
                pending = owner.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
                {
                    try
                    {
                        var dialog = owner.OwnedWindows.Cast<Window>().Single(item => item.IsVisible);
                        Assert(completed < steps.Length, "Unexpected WPF dialog: " + dialog.Name);
                        var step = steps[completed];
                        Assert(dialog.Name == step.Name, "WPF dialog " + step.Name);
                        dialog.Opacity = 0;
                        dialog.Left = owner.Left;
                        dialog.Top = owner.Top;
                        completed++;
                        if (completed < steps.Length) queueNext();
                        step.Run(dialog);
                        Assert(!dialog.IsVisible, "WPF dialog closed: " + step.Name);
                    }
                    catch (Exception error)
                    {
                        failure = error;
                        if (pending != null) pending.Abort();
                        foreach (Window item in owner.OwnedWindows.Cast<Window>().Where(item => item.IsVisible).ToArray())
                            item.Close();
                    }
                }));
            };
            var timeout = new DispatcherTimer(DispatcherPriority.Send, owner.Dispatcher);
            timeout.Interval = TimeSpan.FromSeconds(15);
            timeout.Tick += delegate
            {
                failure = new TimeoutException("WPF dialog did not close.");
                foreach (Window item in owner.OwnedWindows.Cast<Window>().Where(item => item.IsVisible).ToArray())
                    item.Close();
            };
            queueNext();
            timeout.Start();
            try { open(); }
            finally
            {
                timeout.Stop();
                if (pending != null) pending.Abort();
            }
            if (failure != null) throw new InvalidOperationException("WPF dialog test failed.", failure);
            Assert(completed == steps.Length, "All expected WPF dialogs opened");
        }

        static void CloseUi(Window window)
        {
            if (!window.IsVisible) return;
            var dismiss = window.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
            {
                var dialog = window.OwnedWindows.Cast<Window>().SingleOrDefault(item => item.IsVisible);
                if (dialog == null) return;
                var button = (dialog.FindName("KeepLocal") ?? dialog.FindName("Discard")) as Button;
                if (button != null) ClickUi(button);
                else dialog.Close();
            }));
            try { window.Close(); }
            finally { dismiss.Abort(); }
        }


        static void CaptureUi(Window owner, string scenario, string root, string output, Window dialog = null)
        {
            var content = (FrameworkElement)owner.Content;
            owner.UpdateLayout();
            if (dialog != null) dialog.UpdateLayout();

            // Paths come from a synthetic fixture below the test root. Mask that
            // prefix before measuring so it cannot affect wrapping or leak metadata.
            var elements = UiDescendants(owner);
            if (dialog != null) elements = elements.Concat(UiDescendants(dialog));
            var controls = elements.ToArray();
            var privateText = controls.OfType<TextBlock>().Where(block => block.Text.Contains(root))
                .ToDictionary(block => block, block => block.Text);
            var privateFields = controls.OfType<TextBox>().Where(field => field.Text.Contains(root))
                .ToDictionary(field => field, field => field.Text);
            try
            {
                foreach (var original in privateText)
                    original.Key.Text = original.Value.Replace(root, "%LOCALAPPDATA%");
                foreach (var original in privateFields)
                    original.Key.Text = original.Value.Replace(root, "%LOCALAPPDATA%");

                foreach (var size in new[] { new Size(1366, 768), new Size(1920, 1080) })
                {
                    if (dialog != null) dialog.UpdateLayout();
                    content.Measure(size);
                    content.Arrange(new Rect(size));
                    var visual = new DrawingVisual();
                    using (var drawing = visual.RenderOpen())
                    {
                        var bounds = new Rect(size);
                        drawing.DrawRectangle(owner.Background, null, bounds);
                        drawing.DrawRectangle(new VisualBrush(content) { Stretch = Stretch.Fill }, null, bounds);
                        if (dialog != null)
                        {
                            var panel = (FrameworkElement)dialog.Content;
                            var dialogSize = new Size(panel.ActualWidth + panel.Margin.Left + panel.Margin.Right,
                                panel.ActualHeight + panel.Margin.Top + panel.Margin.Bottom);
                            Assert(dialogSize.Width > 0 && dialogSize.Height > 0
                                && dialogSize.Width < size.Width && dialogSize.Height < size.Height, "Dialog fits the screenshot");
                            var frame = new Rect((size.Width - dialogSize.Width) / 2, (size.Height - dialogSize.Height) / 2,
                                dialogSize.Width, dialogSize.Height);
                            drawing.DrawRectangle(new SolidColorBrush(Color.FromArgb(85, 23, 32, 51)), null, bounds);
                            drawing.DrawRoundedRectangle(dialog.Background, new Pen(Brushes.SlateGray, 1), frame, 8, 8);
                            frame = new Rect(frame.X + panel.Margin.Left, frame.Y + panel.Margin.Top,
                                panel.ActualWidth, panel.ActualHeight);
                            drawing.DrawRectangle(new VisualBrush(panel) { Stretch = Stretch.Fill }, null, frame);
                        }
                    }

                    var bitmap = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(visual);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    string folder = Path.Combine(output, ((int)size.Width).ToString());
                    Directory.CreateDirectory(folder);
                    using (var file = File.Create(Path.Combine(folder, scenario + ".png")))
                        encoder.Save(file);
                }
            }
            finally
            {
                foreach (var original in privateText) original.Key.Text = original.Value;
                foreach (var original in privateFields) original.Key.Text = original.Value;
                content.InvalidateMeasure();
                owner.UpdateLayout();
            }
        }

        static Window OpenUi(string root)
        {
            MainWindow desktop;
            return OpenUi(root, out desktop);
        }

        static Window OpenUi(string root, out MainWindow desktop, Func<DateTime> today = null)
        {
            desktop = new MainWindow(root, today ?? (() => Today));
            var window = desktop.Window;
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -20000;
            window.Top = -20000;
            window.Opacity = 0;
            window.ShowActivated = false;
            window.ShowInTaskbar = false;
            window.Show();
            return window;
        }

        static UiDialogStep UiReadQuestion(string instance, Action<Window> choose, bool reloading = false)
        {
            return new UiDialogStep("ReadDialog", dialog =>
            {
                Assert(dialog.Title.Contains(instance), "Read permission identifies " + instance);
                SeeUi(dialog, "Read current schedules and blackout dates from TAT " + instance + "?");
                Assert((string)Ui<Button>(dialog, "AllowRead").Content == "Read from TAT", "English permission button");
                Assert((string)Ui<Button>(dialog, "Cancel").Content == (reloading ? "Cancel" : "Work offline"),
                    "Read permission offers a way to decline");
                choose(dialog);
            });
        }

        static void ReadUi(Window window, string instance, string button = "ReadAccess")
        {
            bool reloading = button == "Refresh" && Ui<TextBlock>(window, "Connection").Text.StartsWith("Connected");
            DriveDialogs(window, () => ClickUi(window, button),
                UiReadQuestion(instance, d => ClickUi(d, "AllowRead"), reloading));
            WaitUi(window);
            Assert(Ui<TextBlock>(window, "Connection").Text.StartsWith("Connected"), "Connected to " + instance);
        }

        static void OpenReadOnlyPreview(Window window, string buttonLabel, Action<Window> inspect = null)
        {
            var preview = Ui<Button>(window, "Preview");
            Assert(preview.IsVisible && (string)preview.Content == buttonLabel, "Visible preview action: " + buttonLabel);
            DriveDialogs(window, () => ClickUi(window, "Preview"), new UiDialogStep("PreviewDialog", dialog =>
            {
                Assert(dialog.FindName("PermitWrite") == null && dialog.FindName("ConfirmInventory") == null &&
                    dialog.FindName("CommitWrite") == null,
                    "Read-only preview has no write controls");
                if (inspect != null) inspect(dialog);
                CancelUi(dialog);
            }));
        }

        static string CheckTitle(Window window)
        {
            var title = window.FindName("CheckTitle") as TextBlock;
            return title == null ? "" : title.Text;
        }

        static void SeeCheck(Window window, string text)
        {
            Assert(CheckTitle(window).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0,
                "TAT comparison reads: " + text);
        }

        static void NoCheckClaim(Window window)
        {
            string title = CheckTitle(window);
            Assert(title.IndexOf("new blackout date", StringComparison.OrdinalIgnoreCase) < 0 &&
                title.IndexOf("up to date", StringComparison.OrdinalIgnoreCase) < 0 &&
                title.IndexOf("blackout date to remove", StringComparison.OrdinalIgnoreCase) < 0 &&
                title.IndexOf("blackout dates to remove", StringComparison.OrdinalIgnoreCase) < 0,
                "TAT comparison does not claim changes or matching dates without a verified snapshot");
        }

        static bool HasNewBadge(Window window, DateTime date)
        {
            window.UpdateLayout();
            var row = Ui<StackPanel>(window, "UpcomingRows").Children.OfType<Border>()
                .Single(item => date.Equals(item.Tag));
            return UiDescendants(row).OfType<TextBlock>().Any(item => item.Text == "New");
        }

        static void InspectLocation(Window window, string instance, string status, Action<Window> inspect)
        {
            DriveDialogs(window, () => ClickUi(window, "TatLocation"), new UiDialogStep("LocationDialog", dialog =>
            {
                Assert(dialog.Title.Contains(instance), "TAT location uses the selected instance");
                SeeUi(dialog, status);
                inspect(dialog);
                Assert(Ui<Button>(dialog, "Cancel").Content.Equals("Close"), "Location needs only a close action");
                CancelUi(dialog);
            }));
        }

        static void CheckExactLocation(Window dialog, string database)
        {
            var folder = Ui<TextBox>(dialog, "DatabaseFolder");
            var file = Ui<TextBox>(dialog, "DatabasePath");
            Assert(folder.IsReadOnly && file.IsReadOnly && folder.Text == Path.GetDirectoryName(database) &&
                file.Text == database, "Location exposes the exact detected folder and database in read-only fields");
        }

        static void CheckExpectedLocation(Window dialog, string fileName)
        {
            Assert(dialog.FindName("DatabaseFolder") == null && dialog.FindName("DatabasePath") == null,
                "Location does not present an exact path without a unique target");
            var folder = Ui<TextBox>(dialog, "ExpectedFolder");
            var file = Ui<TextBox>(dialog, "ExpectedFile");
            Assert(folder.IsReadOnly && file.IsReadOnly && folder.Text.Contains("LocalState") &&
                file.Text.EndsWith(fileName, StringComparison.OrdinalIgnoreCase),
                "Location gives the expected folder and filename for this instance");
        }

        static void CheckUiOffline(string root, string output)
        {
            var window = OpenUi(root);
            try
            {
                SeeUi(window, "No TEST database found");
                NoCheckClaim(window);
                InspectLocation(window, "TEST", "No TEST database found", dialog =>
                {
                    CheckExpectedLocation(dialog, "test.db3");
                    CaptureUi(window, "25-location-no-target", root, output, dialog);
                });
                Assert(!Ui<Button>(window, "ReadAccess").IsEnabled, "Read requires a database");
                Assert((string)Ui<Button>(window, "Refresh").Content == "Find TAT", "Offline discovery action");
                Assert(window.FindName("NavSettings") == null, "Settings navigation has been removed");
                Assert(window.FindName("HidePast") == null && window.FindName("Next") == null,
                    "Upcoming list always shows the shared future period");
                CaptureUi(window, "01-upcoming-events", root, output);

                OpenReadOnlyPreview(window, "View dates", dialog =>
                {
                    SeeUi(dialog, "Local Calendar Preview");
                    CaptureUi(window, "07-offline-dates-preview", root, output, dialog);
                });

                ClickUi(window, "NavUpcoming");
                Assert((string)Ui<Button>(window, "Status_20270127").Content == "No Trade", "Default FOMC status");
                ClickUi(window, "Status_20270127");
                Assert((string)Ui<Button>(window, "Status_20270127").Content == "Normal", "One click overrides the rule");
                SeeUi(window, "Manual Override");
                Ui<ComboBox>(window, "Filter").SelectedIndex = 1;
                Assert(window.FindName("Status_20270127") == null, "Blackout filter respects override");
                Ui<ComboBox>(window, "Filter").SelectedIndex = 0;

                ClickUi(window, "NavCalendar");
                var adjacent = UiDay(window, new DateTime(2027, 1, 2));
                var disabled = UiDay(window, Today);
                SeeUiDay(window, new DateTime(2027, 1, 2), "Jan 2");
                SeeUiDay(window, First, "Jan 1", "No Trade");
                Assert(adjacent.IsEnabled && adjacent.Background == Brushes.White &&
                    !disabled.IsEnabled && disabled.Background.ToString() == "#FFD0D9E5",
                    "An active day in the next month is white while unavailable days stay gray");
                Assert(UiDay(window, First).IsEnabled && UiDay(window, First).Background.ToString() == "#FFFDEBEC",
                    "An active holiday in the next month stays red");
                ClickUi(window, "Next");
                Assert(Ui<TextBlock>(window, "Month").Text == "January 2027", "English month heading");
                Assert(AutomationProperties.GetName(UiDay(window, Second)).Contains("Normal · Manual Override"),
                    "Calendar immediately reflects upcoming list edits");
                CaptureUi(window, "02-monthly-calendar", root, output);
                DriveDialogs(window, () => ClickUi(UiDay(window, Second)), new UiDialogStep("DayDialog", dialog =>
                {
                    Assert(dialog.Title == "Wednesday, Jan 27, 2027", "English day title");
                    SeeUi(dialog, "Manual Override");
                    CaptureUi(window, "05-individual-override", root, output, dialog);
                    ClickUi(dialog, "DayClear");
                }));
                ClickUi(window, "NavUpcoming");
                Assert((string)Ui<Button>(window, "Status_20270127").Content == "No Trade", "List reflects calendar reset");
                Assert((string)Ui<Button>(window, "Status_20270316").Content == "Normal", "FOMC meeting starts as a normal date");
                Assert((string)Ui<Button>(window, "Status_20270317").Content == "No Trade", "FOMC decision is a blackout in the 90-day period");

                AddUiBlackout(window, new DateTime(2027, 1, 21));
                SeeUi(window, "Local blackout date");
                Assert((string)Ui<Button>(window, "Status_20270121").Content == "No Trade", "Manual blackout is listed");
                ClickUi(window, "NavCalendar");
                Assert(AutomationProperties.GetName(UiDay(window, new DateTime(2027, 1, 21))).Contains("Manual Override"),
                    "Manual date also appears in the calendar");
                ClickUi(window, "NavRules");
                var defaults = new Dictionary<string, string> { { "decision", "No Trade" }, { "closed", "No Trade" },
                    { "first", "Normal" }, { "strategy", "Normal" }, { "short", "Normal" }, { "cpi", "Normal" }, { "jobs", "Normal" } };
                foreach (var entry in defaults)
                    Assert((string)Ui<Button>(window, "Rule_" + entry.Key).Content == entry.Value, "Default " + entry.Key);
                CaptureUi(window, "03-trading-rules", root, output);
                ClickUi(window, "Rule_decision");
                DriveDialogs(window, () => ClickUi(window, "RestoreDefaults"),
                    new UiDialogStep("RestoreDefaultsDialog", CancelUi));
                var draft = new CalendarDraft(root, false);
                Assert(!draft.Rules["decision"] && draft.Overrides.Count == 1, "Restore cancellation keeps persisted settings");
                ClickUi(window, "Live");
                Assert((string)Ui<Button>(window, "Rule_decision").Content == "No Trade", "LIVE has separate default rules");
                ClickUi(window, "Test");
                Assert((string)Ui<Button>(window, "Rule_decision").Content == "Normal", "TEST rules survive an instance switch");
                DriveDialogs(window, () => ClickUi(window, "RestoreDefaults"),
                    new UiDialogStep("RestoreDefaultsDialog", dialog => ClickUi(dialog, "ConfirmRestore")));
                draft = new CalendarDraft(root, false);
                Assert(draft.Rules["decision"] && draft.Overrides.Count == 0, "Confirmed restore persists defaults");

                ClickUi(window, "Rule_cpi");
                ClickUi(window, "NavUpcoming");
                Ui<ComboBox>(window, "Range").SelectedIndex = 3;
                var overlap = new DateTime(2027, 9, 14);
                var row = Ui<StackPanel>(window, "UpcomingRows").Children.OfType<Border>().Single(item => overlap.Equals(item.Tag));
                window.UpdateLayout();
                var events = new CalendarCatalog().On(overlap).ToArray();
                Assert(events.Length == 2 && events.All(item => UiText(row).Contains(item.Title)), "Both same-day events are visible");
                Assert((string)Ui<Button>(window, "Status_20270914").Content == "No Trade", "A blackout rule wins on a shared day");
                ClickUi(window, "Status_20270914");
                Assert((string)Ui<Button>(window, "Status_20270914").Content == "Normal", "An override wins over both events");
                ClickUi(window, "Reset_20270914");
                Assert((string)Ui<Button>(window, "Status_20270914").Content == "No Trade", "Row reset restores the blackout rule");
                CaptureUi(window, "04-365-day-events", root, output);

                ClickUi(window, "NavRules");
                ClickUi(window, "Rule_cpi");
                ClickUi(window, "NavCalendar");
                var holiday = new DateTime(2027, 6, 18);
                GoToUiMonth(window, holiday);
                SeeUiDay(window, holiday, "Closed", "No Trade");
                var redDay = UiDay(window, holiday).Background.ToString();
                Assert(redDay == "#FFFDEBEC", "The June holiday has a red No Trade background");
                CaptureUi(window, "16-june-calendar", root, output);
                Ui<ComboBox>(window, "Range").SelectedIndex = 2;
                Assert(!UiDay(window, holiday).IsEnabled && !Ui<Button>(window, "Next").IsEnabled,
                    "Shortening the period while viewing June disables June 18 and later months");
                CaptureUi(window, "19-june-write-boundary", root, output);
                Ui<ComboBox>(window, "Range").SelectedIndex = 3;
                Assert(UiDay(window, holiday).IsEnabled && UiDay(window, holiday).Background.ToString() == redDay,
                    "The June holiday becomes red and selectable again when the save period includes it");
                ClickUi(window, "NavRules");
                ClickUi(window, "Rule_closed");
                ClickUi(window, "NavCalendar");
                SeeUiDay(window, holiday, "Closed", "Normal");
                ClickUi(window, "NavRules");
                ClickUi(window, "Rule_closed");
                ClickUi(window, "NavCalendar");
                SeeUiDay(window, holiday, "Closed", "No Trade");
                DriveDialogs(window, () => ClickUi(UiDay(window, holiday)),
                    new UiDialogStep("DayDialog", dialog => ClickUi(dialog, "DayStatus")));
                SeeUiDay(window, holiday, "Closed", "Normal", "Manual Override");
                Assert(UiDay(window, holiday).Background.ToString() != redDay,
                    "A manual Normal override leaves the Closed label without a red background");
                CaptureUi(window, "17-holiday-normal-override", root, output);
                DriveDialogs(window, () => ClickUi(UiDay(window, holiday)),
                    new UiDialogStep("DayDialog", dialog => ClickUi(dialog, "DayStatus")));
                SeeUiDay(window, holiday, "Closed", "No Trade", "Manual Override");
                Assert(UiDay(window, holiday).Background.ToString() == redDay, "Manual No Trade is also red");
                DriveDialogs(window, () => ClickUi(UiDay(window, holiday)),
                    new UiDialogStep("DayDialog", dialog => ClickUi(dialog, "DayClear")));
                SeeUiDay(window, holiday, "Closed", "No Trade");
            }
            finally { CloseUi(window); }
        }

        static void SeeUiDay(Window window, DateTime date, params string[] labels)
        {
            window.UpdateLayout();
            var texts = UiDescendants((StackPanel)UiDay(window, date).Content).OfType<TextBlock>()
                .Select(block => block.Text).ToArray();
            foreach (string label in labels)
                Assert(texts.Contains(label), date.ToShortDateString() + " displays " + label);
        }

        static string UiPeriodDates(int days, DateTime? day = null)
        {
            DateTime current = day ?? Today;
            return current.AddDays(1).ToString("MMM d, yyyy", CultureInfo.InvariantCulture) + " – " +
                current.AddDays(days).ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
        }

        static void CheckUiWritePeriod(string root, string output)
        {
            var draft = new CalendarDraft(root, false);
            int[] ranges = { 30, 90, 180, 365 };
            var holiday = new DateTime(2027, 6, 18);
            foreach (int offset in ranges.SelectMany(days => new[] { days, days + 1 }).Concat(new[] { 0, 1 }))
                draft.Overrides[Today.AddDays(offset)] = true;
            draft.Save();
            var window = OpenUi(root);
            try
            {
                var range = Ui<ComboBox>(window, "Range");
                Assert(range.Items.Cast<string>().SequenceEqual(ranges.Select(days => days + " days")), "Write period choices");
                Assert(range.SelectedIndex == 1, "90 days is the default write period");
                for (int index = 0; index < ranges.Length; index++)
                {
                    int days = ranges[index];
                    Ui<ComboBox>(window, "Range").SelectedIndex = index;
                    DateTime start = Today.AddDays(1), end = Today.AddDays(days);
                    Assert(Ui<TextBlock>(window, "PeriodDates").Text == UiPeriodDates(days), "Header shows the exact inclusive write period");
                    var dates = Ui<StackPanel>(window, "UpcomingRows").Children.OfType<Border>()
                        .Select(row => (DateTime)row.Tag).ToArray();
                    Assert(dates.First() == start && dates.Last() == end && dates.All(date => date >= start && date <= end),
                        days + "-day view starts tomorrow and ends inclusively");
                    Assert(dates.Contains(holiday) == (days == 365), "June 18 appears only in the 365-day period");
                    if (days == 365) Assert(dates.Any(date => date.Year > Today.Year), "365-day write period crosses into the next year");
                    DriveDialogs(window, () => ClickUi(window, "AddBlackout"), new UiDialogStep("ManualBlackoutDialog", dialog =>
                    {
                        var picker = Ui<DatePicker>(dialog, "ManualDate");
                        Assert(picker.DisplayDateStart == start && picker.DisplayDateEnd == end,
                            "Manual blackout picker uses the same inclusive period");
                        CancelUi(dialog);
                    }));

                    ClickUi(window, "NavCalendar");
                    ClickUi(window, "Now");
                    Assert(!Ui<Button>(window, "Prev").IsEnabled && !UiDay(window, Today).IsEnabled,
                        "Calendar cannot edit or navigate before the write period");
                    for (int step = 0; step < 12 && Ui<Button>(window, "Next").IsEnabled; step++) ClickUi(window, "Next");
                    Assert(!Ui<Button>(window, "Next").IsEnabled &&
                        Ui<TextBlock>(window, "Month").Text == end.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
                        "Calendar cannot navigate beyond the last month of the write period");
                    var outside = UiDay(window, end.AddDays(1));
                    Assert(UiDay(window, end).IsEnabled && !outside.IsEnabled &&
                        AutomationProperties.GetName(outside).Contains("Outside save period"),
                        "Calendar enables the final day and blocks the next day");
                    if (days == 180)
                    {
                        Assert(!UiDay(window, holiday).IsEnabled, "June 18 cannot be edited in the 180-day period");
                    }
                    ClickUi(window, "NavUpcoming");
                }

                var testDraft = new CalendarDraft(root, false);
                Assert(testDraft.PeriodDays == 365 && draft.Overrides.OrderBy(item => item.Key)
                    .SequenceEqual(testDraft.Overrides.OrderBy(item => item.Key)), "Changing write period preserves dormant overrides");
                ClickUi(window, "Live");
                Assert(Ui<ComboBox>(window, "Range").SelectedIndex == 1, "LIVE has a separate default write period");
                ClickUi(window, "Test");
                Assert(Ui<ComboBox>(window, "Range").SelectedIndex == 3, "TEST restores its saved write period");
                Ui<ComboBox>(window, "Range").SelectedIndex = 1;
                ClickUi(window, "NavRules");
                DriveDialogs(window, () => ClickUi(window, "RestoreDefaults"),
                    new UiDialogStep("RestoreDefaultsDialog", dialog => ClickUi(dialog, "ConfirmRestore")));
                var restored = new CalendarDraft(root, false);
                var dormant = draft.Overrides.Where(item => item.Key <= Today || item.Key > Today.AddDays(90))
                    .OrderBy(item => item.Key);
                Assert(restored.PeriodDays == 90 && dormant.SequenceEqual(restored.Overrides.OrderBy(item => item.Key)),
                    "Restoring trading rules preserves the period and out-of-period overrides");
            }
            finally { CloseUi(window); }
        }

        static void CheckUiEmpty(string root, string output)
        {
            var test = Fixture(root).Single(target => !target.Live);
            Alter(test, "DELETE FROM Settings");
            Alter(test, "DELETE FROM ScheduleMaster");
            var window = OpenUi(root);
            try
            {
                ReadUi(window, "TEST");
                SeeUi(window, "No trade schedules configured.");
                Assert((string)Ui<Button>(window, "Refresh").Content == "Reload from TAT", "Empty setup offers reload");
                NoCheckClaim(window);
                CaptureUi(window, "15-planning-without-schedules", root, output);
                OpenReadOnlyPreview(window, "Save to TAT", dialog =>
                {
                    SeeUi(dialog, "No trade schedules configured.");
                    Assert((string)Ui<Button>(dialog, "ReloadSchedules").Content == "Reload from TAT",
                        "Empty setup offers reload from its save review");
                    CaptureUi(window, "06-empty-tat-save-explanation", root, output, dialog);
                });
                Assert(!Directory.Exists(test.StateRoot), "Empty inventory and preview create no write state");
                Alter(test, "INSERT INTO ScheduleMaster VALUES(6,0,0,'Trade',NULL,NULL)");
                ReadUi(window, "TEST", "Refresh");
                SeeUi(window, "No active trade schedules.");
                Assert((string)Ui<Button>(window, "Refresh").Content == "Reload from TAT", "Inactive setup offers reload");
                NoCheckClaim(window);
                Assert(!UiText(window).Contains("No trade schedules configured."), "Inactive schedules are distinguished from an empty setup");
                OpenReadOnlyPreview(window, "Save to TAT", dialog =>
                {
                    SeeUi(dialog, "No active trade schedules.");
                    Assert((string)Ui<Button>(dialog, "ReloadSchedules").Content == "Reload from TAT",
                        "Inactive setup offers reload from its save review");
                    CaptureUi(window, "29-inactive-schedules", root, output, dialog);
                });
                DriveDialogs(window, () => ClickUi(window, "Preview"),
                    new UiDialogStep("PreviewDialog", dialog => ClickUi(dialog, "ReloadSchedules")),
                    UiReadQuestion("TEST", CancelUi, true));
                SeeUi(window, "No active trade schedules.");
                Alter(test, "INSERT INTO ScheduleMaster VALUES(5,NULL,1,'Trade',NULL,NULL)");
                ReadUi(window, "TEST", "Refresh");
                SeeUi(window, "Inventory incomplete.");
                NoCheckClaim(window);
                Assert(!HasNewBadge(window, First), "Incomplete inventory cannot mark dates as new");
                Assert(Ui<TextBlock>(window, "Pending").Text.Contains("Read only"),
                    "Unidentifiable schedules do not appear as an empty inventory");
                OpenReadOnlyPreview(window, "Save to TAT", dialog => SeeUi(dialog, "Inventory incomplete."));
            }
            finally { CloseUi(window); }
        }

        static void CheckUiRestoreAtMidnight(string root)
        {
            DateTime current = Today;
            var draft = new CalendarDraft(root, false);
            draft.Rules["decision"] = false;
            draft.Overrides[Today.AddDays(1)] = true;
            draft.Overrides[Today.AddDays(2)] = false;
            draft.Overrides[Today.AddDays(91)] = true;
            draft.Save();
            MainWindow desktop;
            var window = OpenUi(root, out desktop, () => current);
            try
            {
                ClickUi(window, "NavRules");
                DriveDialogs(window, () => ClickUi(window, "RestoreDefaults"),
                    new UiDialogStep("RestoreDefaultsDialog", dialog =>
                    {
                        current = current.AddDays(1);
                        desktop.RefreshDay();
                        ClickUi(dialog, "ConfirmRestore");
                    }));
                desktop.RefreshDay();
                Assert(Ui<TextBlock>(window, "PeriodDates").Text == UiPeriodDates(90, current),
                    "The save period advances with the New York date after the dialog closes");
                Assert((string)Ui<Button>(window, "Rule_decision").Content == "Normal",
                    "A restore confirmed after midnight preserves in-memory rules");
                var saved = new CalendarDraft(root, false);
                Assert(!saved.Rules["decision"] && draft.Overrides.OrderBy(item => item.Key)
                    .SequenceEqual(saved.Overrides.OrderBy(item => item.Key)),
                    "A restore confirmed after midnight preserves saved rules and overrides in both periods");
            }
            finally { CloseUi(window); }
        }

        static void CheckUiRollingPeriod(string root, string output)
        {
            var targets = Fixture(root);
            var test = targets.Single(target => !target.Live);
            var live = targets.Single(target => target.Live);
            string initialTest = Values(test.Database), initialLive = Values(live.Database);
            DateTime current = Today;
            DateTime entering = Today.AddDays(91);
            var draft = new CalendarDraft(root, false);
            draft.Rules["decision"] = false;
            draft.Rules["closed"] = false;
            draft.Overrides[entering] = true;
            draft.Save();

            MainWindow desktop;
            var window = OpenUi(root, out desktop, () => current);
            try
            {
                ReadUi(window, "TEST");
                SeeCheck(window, "up to date");
                Ui<ComboBox>(window, "Range").SelectedIndex = 2;
                SeeCheck(window, "1 new blackout date");
                Assert(HasNewBadge(window, entering), "Expanding the period marks an uncovered date as New");
                Ui<ComboBox>(window, "Range").SelectedIndex = 1;
                SeeCheck(window, "up to date");
                Assert(!Ui<StackPanel>(window, "UpcomingRows").Children.OfType<Border>().Any(row => entering.Equals(row.Tag)),
                    "Shrinking the period hides the date before it enters the rolling period");

                current = current.AddDays(1);
                desktop.RefreshDay();
                Assert(Ui<TextBlock>(window, "PeriodDates").Text == UiPeriodDates(90, current), "Rolling period reaches its new final date");
                NoCheckClaim(window);
                Assert(!HasNewBadge(window, entering), "The old snapshot cannot mark a date New after New York midnight");
                DriveDialogs(window, () => ClickUi(window, "Refresh"), UiReadQuestion("TEST", CancelUi, true));
                NoCheckClaim(window);
                ReadUi(window, "TEST", "Refresh");
                SeeCheck(window, "1 new blackout date");
                Ui<ComboBox>(window, "Filter").SelectedIndex = 1;
                Assert(HasNewBadge(window, entering), "Approved reload marks the newly in-range date");
                CaptureUi(window, "24-rolling-period-new-date", root, output);

                using (File.Open(test.Database, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    DriveDialogs(window, () => ClickUi(window, "Refresh"), UiReadQuestion("TEST", d => ClickUi(d, "AllowRead"), true));
                    WaitUi(window);
                    NoCheckClaim(window);
                    Assert(!HasNewBadge(window, entering), "An unreadable database clears the prior New marker");
                }
                ReadUi(window, "TEST");
                SeeCheck(window, "1 new blackout date");
                Assert(Values(test.Database) == initialTest && Values(live.Database) == initialLive &&
                    !Directory.Exists(test.StateRoot) && !Directory.Exists(live.StateRoot),
                    "Period changes, day rollover and reloads leave both databases and write state untouched");
            }
            finally { CloseUi(window); }
        }

        static void CheckUnavailableDraft(string root)
        {
            var target = Fixture(root).Single(t => !t.Live);
            string path = Path.Combine(root, "TAT Calendar Manager", "Drafts", "test.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "Invalid local plan");
            string initial = Values(target.Database);
            var window = OpenUi(root);
            try
            {
                ReadUi(window, "TEST");
                NoCheckClaim(window);
                Assert(!HasNewBadge(window, First) && window.FindName("ReviewDates") == null,
                    "A damaged draft never announces additions based on the fallback rules");
                ClickUi(window, "NavCalendar");
                GoToUiMonth(window, First);
                Assert(!AutomationProperties.GetName(UiDay(window, First)).Contains("New blackout date"),
                    "The calendar suppresses new markers when the local draft cannot be used");
                OpenReadOnlyPreview(window, "Save to TAT");
                Assert(Values(target.Database) == initial && !Directory.Exists(target.StateRoot),
                    "Missing local plan cannot change TAT or create write state");
            }
            finally { CloseUi(window); }
        }

        static void CheckUnsavedDraft(string root)
        {
            var window = OpenUi(root);
            try
            {
                var other = new CalendarDraft(root, false);
                other.Rules["cpi"] = true;
                other.Save();
                ClickUi(window, "NavRules");
                ClickUi(window, "Rule_decision");
                SeeUi(window, "Local settings could not be saved.");
                DriveDialogs(window, () => ClickUi(window, "Live"), new UiDialogStep("UnsavedDialog", CancelUi));
                Assert((string)Ui<Button>(window, "Rule_decision").Content == "Normal",
                    "Cancelled switch retains unsaved edits");
                DriveDialogs(window, () => ClickUi(window, "Live"),
                    new UiDialogStep("UnsavedDialog", d => ClickUi(d, "Discard")));
                ClickUi(window, "Test");
                Assert((string)Ui<Button>(window, "Rule_decision").Content == "No Trade" &&
                    (string)Ui<Button>(window, "Rule_cpi").Content == "No Trade",
                    "Explicit discard preserves the other window's saved settings");
            }
            finally { CloseUi(window); }
        }

        static void CheckUiTargetResolution(string root, string output)
        {
            var test = Fixture(root).Single(target => !target.Live);
            var alternateState = Path.Combine(root, "Packages", "TradeAutomationToolbox_AlternateFixture", "LocalState");
            Directory.CreateDirectory(alternateState);
            var alternate = Path.Combine(alternateState, test.FileName);
            File.Copy(test.Database, alternate);
            var window = OpenUi(root);
            try
            {
                SeeUi(window, "Multiple TEST databases found");
                NoCheckClaim(window);
                Assert(!Ui<Button>(window, "ReadAccess").IsEnabled, "Ambiguous discovery blocks access");
                InspectLocation(window, "TEST", "Multiple TEST databases found", dialog =>
                {
                    CheckExpectedLocation(dialog, test.FileName);
                    CaptureUi(window, "28-location-ambiguous", root, output, dialog);
                });
                File.Delete(alternate);
                DriveDialogs(window, () => ClickUi(window, "Refresh"), UiReadQuestion("TEST", dialog =>
                {
                    File.Move(test.Database, alternate);
                    ClickUi(dialog, "AllowRead");
                }));
                WaitUi(window);
                SeeUi(window, "The TAT database path changed or became ambiguous.");
                NoCheckClaim(window);
                InspectLocation(window, "TEST", "Detected · read access required", dialog => CheckExactLocation(dialog, alternate));
                ReadUi(window, "TEST", "Refresh");
                InspectLocation(window, "TEST", "Last read from TAT", dialog => CheckExactLocation(dialog, alternate));
                Assert(!Directory.Exists(test.StateRoot), "Discovery and read create no write state");
            }
            finally { CloseUi(window); }
        }

        static void CheckUiStartup(string root, string output)
        {
            var targets = Fixture(root);
            var test = targets.Single(target => !target.Live);
            var live = targets.Single(target => target.Live);
            var tatOnly = new DateTime(2027, 1, 21);
            Assert(!new CalendarCatalog().On(tatOnly).Any(), "TAT-only fixture date has no catalog event");
            Alter(test, "UPDATE ScheduleMaster SET TradeBlackoutDates = TradeBlackoutDates || ',2027-01-21' WHERE ScheduleMasterID = 1");
            string initialTest = Values(test.Database), initialLive = Values(live.Database);
            MainWindow desktop;
            var window = OpenUi(root, out desktop);
            try
            {
                DriveDialogs(window, desktop.BeginSession, UiReadQuestion("TEST", dialog =>
                {
                    CaptureUi(window, "12-startup-read-question", root, output, dialog);
                    CancelUi(dialog);
                }));
                SeeUi(window, "Detected · access required");
                NoCheckClaim(window);
                Assert(!HasNewBadge(window, First), "Declining startup read leaves dates unverified");
                InspectLocation(window, "TEST", "Detected · read access required", dialog =>
                {
                    CheckExactLocation(dialog, test.Database);
                    CaptureUi(window, "26-location-detected", root, output, dialog);
                });
                DriveDialogs(window, desktop.BeginSession);
                ReadUi(window, "TEST");
                SeeUi(window, "Connected · 3 active schedules");
                SeeCheck(window, "6 new blackout dates");
                Assert(HasNewBadge(window, First) && HasNewBadge(window, Second) && !HasNewBadge(window, tatOnly),
                    "Only dates with missing coverage receive the New badge");
                var partial = Ui<StackPanel>(window, "UpcomingRows").Children.OfType<Border>().Single(item => First.Equals(item.Tag));
                Assert(UiText(partial).Contains("Missing on 2 of 3 schedules"), "January 1 shows partial blackout coverage");
                CaptureUi(window, "21-new-blackout-dates", root, output);
                InspectLocation(window, "TEST", "Last read from TAT", dialog =>
                {
                    CheckExactLocation(dialog, test.Database);
                    SeeUi(dialog, "Dec 18, 2026  00:00 (New York)");
                    CaptureUi(window, "27-location-after-read", root, output, dialog);
                });
                DriveDialogs(window, () => ClickUi(window, "ReviewDates"),
                    UiReview(window, "TEST", "All active schedules", "2, 4", root, output, false, false, dialog =>
                    {
                        var changes = Ui<StackPanel>(dialog, "PreviewChanges").Children.OfType<TextBlock>().ToArray();
                        Assert(changes.Length == 6 &&
                            changes.Any(line => line.Text.Contains("Jan 1, 2027") && line.Text.EndsWith("Schedule IDs: 2, 4")),
                            "Review Dates opens the standard six-date preview and identifies the two missing schedules for January 1");
                        CaptureUi(window, "22-review-new-blackout-dates", root, output, dialog);
                    }));
                Assert(Values(test.Database) == initialTest && !Directory.Exists(test.StateRoot),
                    "Opening the banner review never saves automatically");
                var row = Ui<StackPanel>(window, "UpcomingRows").Children.OfType<Border>().Single(item => tatOnly.Equals(item.Tag));
                window.UpdateLayout();
                Assert(UiText(row).Contains("TAT blackout · 1 of 3 active schedules"), "Upcoming events include a TAT-only date");
                Assert(UiText(row).Contains("Manual dates stay in TAT"), "Manual TAT entries are identified as protected");
                Assert((string)Ui<Button>(window, "Status_20270121").Content == "Normal", "The TAT-only date keeps the local status");
                Ui<ComboBox>(window, "Filter").SelectedIndex = 1;
                Assert(window.FindName("Status_20270121") != null, "Blackout filtering includes TAT-only dates");
                CaptureUi(window, "14-current-tat-dates", root, output);
                ClickUi(window, "NavCalendar");
                GoToUiMonth(window, tatOnly);
                Assert(AutomationProperties.GetName(UiDay(window, tatOnly)).Contains("TAT blackout: 1 of 3 active schedules"),
                    "Calendar identifies the same TAT-only date and scope");

                DriveDialogs(window, () => ClickUi(window, "Live"), UiReadQuestion("LIVE", d => ClickUi(d, "AllowRead")));
                WaitUi(window);
                SeeUi(window, "Connected · 3 active schedules");
                SeeCheck(window, "6 new blackout dates");
                InspectLocation(window, "LIVE", "Last read from TAT", dialog => CheckExactLocation(dialog, live.Database));
                GoToUiMonth(window, tatOnly);
                Assert(!AutomationProperties.GetName(UiDay(window, tatOnly)).Contains("TAT blackout"),
                    "A TEST-only date does not appear on the LIVE calendar");
                DriveDialogs(window, () => ClickUi(window, "Test"));
                SeeUi(window, "Detected · access required");
                NoCheckClaim(window);
                InspectLocation(window, "TEST", "Detected · read access required", dialog => CheckExactLocation(dialog, test.Database));
                DriveDialogs(window, () => ClickUi(window, "Live"));
                SeeUi(window, "Detected · access required");
                NoCheckClaim(window);
                ReadUi(window, "LIVE");
                DriveDialogs(window, window.Close);
                Assert(!window.IsVisible, "A connected session without edits closes without a save prompt");
                Assert(Values(test.Database) == initialTest && Values(live.Database) == initialLive &&
                    !Directory.Exists(test.StateRoot) && !Directory.Exists(live.StateRoot), "Session reads leave both databases unchanged");
            }
            finally { CloseUi(window); }
        }

        static void AddUiBlackout(Window window, DateTime date)
        {
            DriveDialogs(window, () => ClickUi(window, "AddBlackout"), new UiDialogStep("ManualBlackoutDialog", dialog =>
            {
                Ui<DatePicker>(dialog, "ManualDate").SelectedDate = date;
                ClickUi(dialog, "SaveBlackout");
            }));
        }

        static void WaitSave(Window window, string title = "Saved to TAT TEST", bool direct = false)
        {
            string result = null;
            string dialogName = null;
            // A fast save (including a locked database) can finish before ClickUi returns.
            // Observe the modal result from the same dispatcher loop in both cases.
            if (direct)
                window.Dispatcher.BeginInvoke(new Action(() => ClickUi(window, "Preview")));
            WaitUi(window, () =>
            {
                if (result != null) return true;
                var dialog = window.OwnedWindows.Cast<Window>().FirstOrDefault(w => w.IsVisible);
                if (dialog != null)
                {
                    dialogName = dialog.Name;
                    result = UiText(dialog);
                    dialog.DialogResult = false;
                }
                return result != null;
            }, "Save result appeared");
            Assert(dialogName == "SaveResultDialog", "Expected save result, got " + dialogName);
            Assert(result.Contains(title), "Save result identifies outcome and instance: " + title);
            if (title.StartsWith("Saved to"))
                Assert(result.Contains("Updated ") && result.Contains("schedule") && result.Contains("Changes verified."),
                    "Result reports verified counts");
        }

        static void CheckDirectSave(string root)
        {
            var targets = Fixture(root);
            var test = targets.Single(t => !t.Live);
            var live = targets.Single(t => t.Live);
            string originalLive = Values(live.Database);
            var day = new DateTime(2027, 1, 21);
            var window = OpenUi(root);
            try
            {
                ReadUi(window, "TEST");
                AddUiBlackout(window, day);
                Assert((string)Ui<Button>(window, "Preview").Content == "Save to TEST", "Direct save identifies TEST");
                WaitSave(window, direct: true);
                SeeUi(window, "Saved and verified");
                Assert(new CalendarStore(test, () => Today).Managed(day) == 3, "Direct TEST save adds the blackout");
                ClickUi(window, "Reset_20270121");
                WaitSave(window, direct: true);
                SeeUi(window, "Saved and verified");
                Assert(new CalendarStore(test, () => Today).Existing(day) == 0, "Direct TEST save removes the managed blackout");
                AddUiBlackout(window, day);
                using (File.Open(test.Database, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    WaitSave(window, "Save not verified", direct: true);
                }
                Assert(new CalendarStore(test, () => Today).Existing(day) == 0, "Failed write leaves TEST unchanged");
                Assert(originalLive == Values(live.Database) && !Directory.Exists(live.StateRoot), "Direct save leaves LIVE untouched");
            }
            finally { CloseUi(window); }
        }

        static void CheckUiExit(string root, string output)
        {
            var targets = Fixture(root);
            var test = targets.Single(target => !target.Live);
            var live = targets.Single(target => target.Live);
            string initialTest = Values(test.Database), initialLive = Values(live.Database);
            var localDate = new DateTime(2027, 1, 21);
            var addedDate = new DateTime(2027, 1, 22);
            var window = OpenUi(root);
            try
            {
                ReadUi(window, "TEST");
                AddUiBlackout(window, localDate);
                DriveDialogs(window, window.Close, new UiDialogStep("ExitDialog", dialog =>
                {
                    Assert(dialog.Title.Contains("TEST"), "Exit review identifies the target");
                    Assert((string)Ui<Button>(dialog, "KeepLocal").Content == "Close without saving to TAT", "Exit offers local-only close");
                    Assert((string)Ui<Button>(dialog, "ReviewSave").Content == "Review and save", "Exit offers write review");
                    CaptureUi(window, "13-exit-review", root, output, dialog);
                    CancelUi(dialog);
                }));
                Assert(window.IsVisible, "Cancelling exit keeps the plan open");
                var review = new UiDialogStep("ExitDialog", d => ClickUi(d, "ReviewSave"));
                DriveDialogs(window, window.Close, review,
                    UiReview(window, "TEST", "All active schedules", "1, 2, 4", root, output, false, false));
                Assert(window.IsVisible, "Cancelling exit preview keeps the plan open");
                DriveDialogs(window, window.Close, review,
                    UiReview(window, "TEST", "All active schedules", "1, 2, 4", root, output, true, false),
                    UiConfirm(window, "TEST", root, output, false, false));
                Assert(window.IsVisible, "Cancelling exit confirmation keeps the plan open");
                DriveDialogs(window, window.Close, new UiDialogStep("ExitDialog", d => ClickUi(d, "KeepLocal")));
                Assert(!window.IsVisible && new CalendarDraft(root, false).Overrides.ContainsKey(localDate),
                    "Local-only exit closes and preserves the local edit");
                Assert(Values(test.Database) == initialTest && Values(live.Database) == initialLive &&
                    !Directory.Exists(test.StateRoot) && !Directory.Exists(live.StateRoot), "Exit cancellations and local-only close create no writes");

                window = OpenUi(root);
                ReadUi(window, "TEST");
                AddUiBlackout(window, addedDate);
                DriveDialogs(window, window.Close, review,
                    UiReview(window, "TEST", "All active schedules", "1, 2, 4", root, output, true, false),
                    UiConfirm(window, "TEST", root, output, true, false));
                WaitSave(window);
                WaitUi(window, () => !window.IsVisible, "Verified exit save closes the window");
                var store = new CalendarStore(test, () => Today);
                Assert(store.Managed(localDate) == 3 && store.Managed(addedDate) == 3 &&
                    Values(live.Database) == initialLive && !Directory.Exists(live.StateRoot), "Exit saves both TEST dates and leaves LIVE untouched");
            }
            finally { CloseUi(window); }
        }

        static void CheckUiSwitch(string root, string output)
        {
            var targets = Fixture(root);
            var test = targets.Single(target => !target.Live);
            var live = targets.Single(target => target.Live);
            string initialTest = Values(test.Database), initialLive = Values(live.Database);
            var localDate = new DateTime(2027, 1, 21);
            var addedDate = new DateTime(2027, 1, 22);
            var window = OpenUi(root);
            try
            {
                ReadUi(window, "TEST");
                AddUiBlackout(window, localDate);
                DriveDialogs(window, () => ClickUi(window, "Live"), new UiDialogStep("SwitchDialog", CancelUi));
                Assert(Ui<TextBlock>(window, "State").Text == "TEST", "Cancelling a switch keeps TEST active");
                DriveDialogs(window, () => ClickUi(window, "Live"),
                    new UiDialogStep("SwitchDialog", d => ClickUi(d, "KeepLocal")));
                Assert(Ui<TextBlock>(window, "State").Text == "LIVE" && new CalendarDraft(root, false).Overrides.ContainsKey(localDate),
                    "Local-only switch retains the TEST edit and activates LIVE");
                Assert(Values(test.Database) == initialTest && Values(live.Database) == initialLive &&
                    !Directory.Exists(test.StateRoot) && !Directory.Exists(live.StateRoot), "Cancel and local-only switch create no writes");

                DriveDialogs(window, () => ClickUi(window, "Test"));
                ReadUi(window, "TEST");
                DriveDialogs(window, window.Close);
                Assert(!window.IsVisible, "A previously reviewed local plan does not prompt again at exit");

                window = OpenUi(root);
                ReadUi(window, "TEST");
                AddUiBlackout(window, addedDate);
                DriveDialogs(window, () => ClickUi(window, "Live"),
                    new UiDialogStep("SwitchDialog", d => ClickUi(d, "ReviewSave")),
                    UiReview(window, "TEST", "All active schedules", "1, 2, 4", root, output, true, false),
                    UiConfirm(window, "TEST", root, output, true, false));
                WaitSave(window);
                WaitUi(window, () => Ui<TextBlock>(window, "State").Text == "LIVE", "Verified TEST save completes the switch to LIVE");
                var store = new CalendarStore(test, () => Today);
                Assert(store.Managed(localDate) == 3 && store.Managed(addedDate) == 3 &&
                    Values(live.Database) == initialLive && !Directory.Exists(live.StateRoot), "The switch saves both dates only in TEST");
            }
            finally { CloseUi(window); }
        }

        static void ConfigureUiFixture(Target target)
        {
            using (var db = new Sqlite(target.Database, true))
            {
                db.Exec("DELETE FROM Settings");
                db.Exec("CREATE TABLE ScheduleGroup(ScheduleGroupID INTEGER PRIMARY KEY, ScheduleGroupName TEXT)");
                db.Exec("INSERT INTO ScheduleGroup VALUES(0,'Index Strategies'),(43,'Income Strategies')");
                db.Exec("ALTER TABLE ScheduleMaster ADD COLUMN ScheduleName TEXT");
                db.Exec("UPDATE ScheduleMaster SET ScheduleGroupID=CASE WHEN ScheduleMasterID=4 THEN 43 ELSE 0 END");
                db.Exec(@"UPDATE ScheduleMaster SET ScheduleName=CASE ScheduleMasterID WHEN 1 THEN 'SPX Iron Condor'
                    WHEN 2 THEN 'SPX Credit Spread' WHEN 4 THEN 'SPX Butterfly' ELSE 'Other' END");
            }
        }

        static UiDialogStep UiReview(Window window, string instance, string scope, string ids,
            string root, string output, bool advance, bool capture, Action<Window> inspect = null)
        {
            return new UiDialogStep("PreviewDialog", dialog =>
            {
                Assert(dialog.Title.Contains(instance), "Preview identifies " + instance);
                SeeUi(dialog, scope);
                SeeUi(dialog, Ui<TextBlock>(window, "PeriodDates").Text);
                var changes = Ui<StackPanel>(dialog, "PreviewChanges");
                Assert(changes.Children.OfType<TextBlock>().Any(line => line.Text.EndsWith("Schedule IDs: " + ids)),
                    "Preview names the affected schedule IDs: " + ids);
                var permit = Ui<Button>(dialog, "PermitWrite");
                var inventory = Ui<CheckBox>(dialog, "ConfirmInventory");
                Assert(!permit.IsEnabled && inventory.IsEnabled, "Inventory acknowledgement is required");
                if (inspect != null) inspect(dialog);
                if (capture) CaptureUi(window, "10-database-change-preview", root, output, dialog);
                if (!advance)
                {
                    CancelUi(dialog);
                    return;
                }
                inventory.IsChecked = true;
                Assert(permit.IsEnabled, "Inventory acknowledgement enables the next stage");
                ClickUi(permit);
            });
        }

        static UiDialogStep UiConfirm(Window window, string instance, string root, string output, bool commit, bool capture)
        {
            return new UiDialogStep("ConfirmationDialog", dialog =>
            {
                Assert(dialog.Title.Contains(instance), "Final confirmation identifies " + instance);
                SeeUi(dialog, Ui<TextBlock>(window, "PeriodDates").Text);
                var text = UiText(dialog).ToLowerInvariant();
                Assert(text.Contains("restart") && text.Contains("midnight"),
                    "Final confirmation mentions restarting TAT and midnight");
                var token = Ui<TextBox>(dialog, "ConfirmToken");
                var apply = Ui<Button>(dialog, "CommitWrite");
                Assert((string)apply.Content == "Save to TAT" && !apply.IsEnabled, "Empty confirmation is disabled");
                token.Text = instance == "TEST" ? "LIVE" : "TEST";
                Assert(!apply.IsEnabled, "Other instance token is rejected");
                token.Text = instance.ToLowerInvariant();
                Assert(!apply.IsEnabled, "Confirmation requires the exact token");
                token.Text = instance;
                Assert(apply.IsEnabled, "Exact instance token is accepted");
                if (capture) CaptureUi(window, "11-final-confirmation", root, output, dialog);
                if (commit) ClickUi(apply);
                else CancelUi(dialog);
            });
        }

        static void CheckUiConnected(string root, string output)
        {
            var targets = Fixture(root);
            foreach (var target in targets) ConfigureUiFixture(target);
            var test = targets.Single(target => !target.Live);
            var live = targets.Single(target => target.Live);
            string initialTest = Values(test.Database), initialLive = Values(live.Database);
            var laterDate = new DateTime(2027, 1, 21);
            var holiday = new DateTime(2027, 6, 18);
            var christmas = new DateTime(2026, 12, 25);
            string draftPath = Path.Combine(root, "TAT Calendar Manager", "Drafts", "test.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(draftPath));
            File.WriteAllText(draftPath, "TAT Calendar Draft 1 test\nTemplates\n\n2\n" +
                "decision=1,closed=1,first=0,strategy=0,short=0,cpi=0,jobs=0");

            Window window;
            using (File.Open(test.Database, FileMode.Open, FileAccess.Read, FileShare.None))
                window = OpenUi(root);
            try
            {
                SeeUi(window, "Detected · access required");
                Assert(!UiText(window).Contains("SPX Iron Condor"), "Inventory stays hidden before permission");
                DriveDialogs(window, () => ClickUi(window, "ReadAccess"), UiReadQuestion("TEST", CancelUi));
                Assert(Ui<Button>(window, "ReadAccess").IsEnabled, "Cancelled read retains the permission gate");
                ReadUi(window, "TEST");
                SeeUi(window, "Connected · 3 active schedules");
                Assert(Ui<ComboBox>(window, "Range").SelectedIndex == 1, "Version 1 drafts use the default 90-day period");
                Assert((string)Ui<Button>(window, "Preview").Content == "Save to TAT", "Connected changes can be reviewed and saved");
                Assert(!Directory.Exists(test.StateRoot), "Read does not create write state");
                CaptureUi(window, "08-test-connection", root, output);

                AddUiBlackout(window, laterDate);
                SeeCheck(window, "7 new blackout dates");
                Assert(HasNewBadge(window, laterDate), "A local blackout edit is immediately identified as New");
                var beforeReload = File.ReadAllText(draftPath);
                Assert((string)Ui<Button>(window, "Refresh").Content == "Reload from TAT", "Connected reload action");
                DriveDialogs(window, () => ClickUi(window, "Refresh"), UiReadQuestion("TEST", CancelUi, true));
                SeeUi(window, "Connected · 3 active schedules");
                Assert(File.ReadAllText(draftPath) == beforeReload, "Cancelling reload keeps the local draft");
                ReadUi(window, "TEST", "Refresh");
                SeeCheck(window, "7 new blackout dates");
                Assert(File.ReadAllText(draftPath) == beforeReload &&
                    (string)Ui<Button>(window, "Status_20270121").Content == "No Trade", "Reload preserves the draft and visible local edit");
                Ui<ComboBox>(window, "Range").SelectedIndex = 0;
                Assert(window.FindName("Status_20270121") == null &&
                    new CalendarDraft(root, false).Overrides.ContainsKey(laterDate), "The short write period preserves dormant overrides");
                string shortDraft = File.ReadAllText(draftPath);
                Ui<ComboBox>(window, "Filter").SelectedIndex = 1;
                DriveDialogs(window, () => ClickUi(window, "Preview"),
                    UiReview(window, "TEST", "All active schedules", "1, 2, 4", root, output, true, true, dialog =>
                    {
                        Assert(UiText(dialog).IndexOf("previous selection", StringComparison.OrdinalIgnoreCase) >= 0,
                            "Legacy selection change is disclosed in save review");
                        Assert(Ui<StackPanel>(dialog, "PreviewChanges").Children.OfType<TextBlock>()
                            .All(line => !line.Text.Contains("Jan 21, 2027") && !line.Text.Contains("Jun 18, 2027")),
                            "30-day preview excludes later blackouts");
                        var inventory = Ui<StackPanel>(dialog, "PreviewInventory").Children.OfType<TextBlock>()
                            .Select(line => line.Text).ToArray();
                        Assert(inventory.Length == 3 && inventory.Any(line => line.Contains("SPX Iron Condor")) &&
                            inventory.Any(line => line.Contains("Income Strategies")), "Review identifies all three active schedules across groups");
                    }),
                    UiConfirm(window, "TEST", root, output, false, true));
                Assert(Values(test.Database) == initialTest && Values(live.Database) == initialLive
                    && !Directory.Exists(test.StateRoot) && !Directory.Exists(live.StateRoot), "Cancellations produce no database writes");
                Assert(File.ReadAllText(draftPath) == shortDraft, "List filtering and save review preserve the local draft");
                DriveDialogs(window, () => ClickUi(window, "Preview"),
                    UiReview(window, "TEST", "All active schedules", "1, 2, 4", root, output, true, false),
                    UiConfirm(window, "TEST", root, output, true, false));
                WaitSave(window);
                SeeUi(window, "Saved and verified");
                SeeCheck(window, "up to date");
                var shortSave = new CalendarStore(test, () => Today);
                Assert(shortSave.Managed(christmas) == 3 && shortSave.Managed(laterDate) == 0 &&
                    shortSave.Managed(holiday) == 0, "30-day save writes only dates inside the period");

                Ui<ComboBox>(window, "Range").SelectedIndex = 3;
                DriveDialogs(window, () => ClickUi(window, "Preview"),
                    UiReview(window, "TEST", "All active schedules", "1, 2, 4", root, output, true, false, dialog =>
                    {
                        var changes = Ui<StackPanel>(dialog, "PreviewChanges").Children.OfType<TextBlock>()
                            .Select(line => line.Text).ToArray();
                        Assert(changes.Any(line => line.Contains("Jan 21, 2027") && line.EndsWith("Schedule IDs: 1, 2, 4")) &&
                            changes.Any(line => line.Contains("Jun 18, 2027") && line.EndsWith("Schedule IDs: 1, 2, 4")),
                            "Expanding the write period includes the preserved local override and June holiday");
                        CaptureUi(window, "20-expanded-write-preview", root, output, dialog);
                    }),
                    UiConfirm(window, "TEST", root, output, true, false));
                WaitSave(window);
                SeeUi(window, "Saved and verified");
                SeeCheck(window, "up to date");
                Assert(!HasNewBadge(window, holiday), "Verified save clears the New marker on a covered date");
                string unchanged = Values(test.Database);
                DriveDialogs(window, () => ClickUi(window, "Preview"), new UiDialogStep("SaveResultDialog", dialog =>
                {
                    SeeUi(dialog, "Nothing to save");
                    SeeUi(dialog, "No changes for TAT TEST");
                    Assert((string)Ui<Button>(dialog, "Cancel").Content == "OK", "One OK button");
                    CancelUi(dialog);
                }));
                SeeUi(window, "Nothing changed in TAT TEST. No updates needed");
                Assert(Values(test.Database) == unchanged, "Repeated Save leaves TEST unchanged after the result dialog");
                CaptureUi(window, "18-no-updates-to-save", root, output);
                var savedTest = new CalendarStore(test, () => Today);
                Assert(savedTest.Managed(Second) == 3 && savedTest.Managed(laterDate) == 3 && savedTest.Managed(holiday) == 3 &&
                    savedTest.Managed(First) == 2 && savedTest.Existing(First) == 3 &&
                    !savedTest.Rows.Single(row => row.Id == 1).Owned.Contains(First),
                    "The expanded write period saves dates across groups and preserves the manual blackout");
                Assert(Values(live.Database) == initialLive && !Directory.Exists(live.StateRoot), "TEST write leaves LIVE intact");

                string beforeRemoval = Values(test.Database);
                ClickUi(window, "Status_20261225");
                SeeCheck(window, "1 blackout date to remove");
                Assert(CheckTitle(window).IndexOf("new blackout date", StringComparison.OrdinalIgnoreCase) < 0,
                    "A removal-only plan reports no new dates");
                CaptureUi(window, "23-removal-only", root, output);
                AddUiBlackout(window, new DateTime(2026, 12, 28));
                SeeCheck(window, "1 new blackout date");
                SeeCheck(window, "1 to remove");
                Assert(!HasNewBadge(window, christmas) && HasNewBadge(window, new DateTime(2026, 12, 28)),
                    "In a mixed plan only the new blackout gets the New badge");
                ClickUi(window, "Reset_20261228");
                ClickUi(window, "Reset_20261225");
                SeeCheck(window, "up to date");
                Assert(Values(test.Database) == beforeRemoval, "Local removal and reset do not save to TAT");

                Ui<ComboBox>(window, "Range").SelectedIndex = 0;
                ClickUi(window, "NavRules");
                ClickUi(window, "Rule_decision");
                ClickUi(window, "Rule_closed");
                DriveDialogs(window, () => ClickUi(window, "Preview"),
                    new UiDialogStep("PreviewDialog", dialog =>
                    {
                        SeeUi(dialog, "All active schedules");
                        SeeUi(dialog, UiPeriodDates(30));
                        var changes = Ui<StackPanel>(dialog, "PreviewChanges").Children.OfType<TextBlock>().ToArray();
                        Assert(changes.Length > 0 && changes.All(line => line.Text.StartsWith("Remove managed")) &&
                            changes.Any(line => line.Text.Contains("Jan 1, 2027") && line.Text.EndsWith("Schedule IDs: 2, 4")) &&
                            changes.Any(line => line.Text.Contains("Dec 25, 2026") && line.Text.EndsWith("Schedule IDs: 1, 2, 4")) &&
                            changes.All(line => !line.Text.Contains("Jan 21, 2027") && !line.Text.Contains("Jun 18, 2027")),
                            "Removal spans all active schedules and skips manual and out-of-period dates");
                        Ui<CheckBox>(dialog, "ConfirmInventory").IsChecked = true;
                        ClickUi(dialog, "PermitWrite");
                    }),
                    UiConfirm(window, "TEST", root, output, true, false));
                WaitSave(window);
                var reduced = new CalendarStore(test, () => Today);
                Assert(reduced.Managed(christmas) == 0 && reduced.Managed(First) == 0 && reduced.Existing(First) == 1 &&
                    reduced.Managed(laterDate) == 3 && reduced.Managed(holiday) == 3 &&
                    new CalendarDraft(root, false).Overrides.ContainsKey(laterDate),
                    "30-day removal preserves manual TAT entries and out-of-period overrides and managed entries");
                ClickUi(window, "Live");
                Assert(Ui<Button>(window, "ReadAccess").IsEnabled, "LIVE has separate read permission");
                ReadUi(window, "LIVE");
                CaptureUi(window, "09-live-connection", root, output);
                string beforeLive = Values(test.Database);
                DriveDialogs(window, () => ClickUi(window, "Preview"),
                    UiReview(window, "LIVE", "All active schedules", "1, 2, 4", root, output, true, false),
                    UiConfirm(window, "LIVE", root, output, true, false));
                WaitSave(window, "Saved to TAT LIVE");
                SeeUi(window, "Saved and verified");
                Assert(new CalendarStore(live, () => Today).Managed(Second) == 3 && Values(test.Database) == beforeLive,
                    "LIVE write only changes LIVE fixtures");
                ClickUi(window, "Test");
                Assert(Ui<Button>(window, "ReadAccess").IsEnabled && Ui<ComboBox>(window, "Range").SelectedIndex == 0,
                    "Returning to TEST restores its write period and requires read permission");
            }
            finally { CloseUi(window); }
        }

        static void CheckBulkCalendar(string root)
        {
            var test = Fixture(root).Single(target => !target.Live);
            Alter(test, @"WITH RECURSIVE ids(id) AS (SELECT 6 UNION ALL SELECT id+1 FROM ids WHERE id<26)
                INSERT INTO ScheduleMaster SELECT id,1,1,'Trade',NULL,NULL FROM ids");
            var catalog = new CalendarCatalog();
            var draft = new CalendarDraft { PeriodDays = 365 };
            var snapshot = new CalendarStore(test, () => Today);
            var plan = new ChangeSet(snapshot, draft, catalog, Today);
            Assert(plan.Changes.Count == 17 && plan.ChangedTemplates.Count == 24, "365-day bulk preview covers 17 dates and 24 schedules");
            snapshot.Save(plan);
            snapshot = new CalendarStore(test, () => Today);
            Assert(snapshot.Rows.All(row => row.Owned.Count == (row.Id == 1 ? 16 : 17))
                && snapshot.Managed(First) == 23 && snapshot.Existing(First) == 24, "Bulk apply preserves one existing manual entry");
            draft.Rules["closed"] = false;
            draft.Rules["decision"] = false;
            plan = new ChangeSet(snapshot, draft, catalog, Today);
            snapshot.Save(plan);
            snapshot = new CalendarStore(test, () => Today);
            Assert(snapshot.Rows.All(row => row.Owned.Count == 0) && snapshot.Existing(First) == 1,
                "Bulk rollback removes only owned entries");
        }

        static void CheckUiCatalog(string root, string output)
        {
            const string partial = "Event catalog ends Dec 31, 2027. Check later dates manually.";
            const string expired = "Event catalog expired Dec 31, 2027. Check all dates in this period manually.";
            var targets = Fixture(root);
            var test = targets.Single(t => !t.Live);
            var live = targets.Single(t => t.Live);
            string beforeTest = Values(test.Database), beforeLive = Values(live.Database);
            DateTime day = new DateTime(2027, 12, 1);
            MainWindow desktop;
            var window = OpenUi(root, out desktop, () => day);
            try
            {
                SeeUi(window, partial);
                Ui<ComboBox>(window, "Range").SelectedIndex = 0;
                Assert(window.FindName("CatalogWarning") == null && Ui<TextBlock>(window, "PeriodDates").Text == UiPeriodDates(30, day),
                    "Coverage includes the last reviewed date");
                day = day.AddDays(1);
                desktop.RefreshDay();
                SeeUi(window, partial);
                Assert((string)Ui<Button>(window, "Status_20271224").Content == "No Trade",
                    "A partial period retains reviewed holidays");
                CaptureUi(window, "30-partial-catalog", root, output);
                OpenReadOnlyPreview(window, "View dates", dialog => SeeUi(dialog, partial));
                ClickUi(window, "NavRules");
                SeeUi(window, partial);
                ClickUi(window, "NavCalendar");
                SeeUi(window, partial);
                day = CalendarCatalog.End;
                desktop.RefreshDay();
                SeeUi(window, expired);
                Assert(AutomationProperties.GetName(UiDay(window, day.AddDays(1))).Contains("Outside event catalog"),
                    "An uncovered day does not claim that no events exist");
                ClickUi(window, "NavUpcoming");
                day = day.AddDays(1);
                desktop.RefreshDay();
                ReadUi(window, "TEST");
                SeeUi(window, expired);
                SeeUi(window, "No dates listed for this period");
                SeeCheck(window, "No updates planned");
                NoCheckClaim(window);
                CaptureUi(window, "31-expired-catalog", root, output);
                AddUiBlackout(window, day.AddDays(1));
                SeeUi(window, expired);
                SeeCheck(window, "1 new blackout date");
                DriveDialogs(window, () => ClickUi(window, "Preview"),
                    UiReview(window, "TEST", "All active schedules", "1, 2, 4", root, output, true, false,
                        dialog => SeeUi(dialog, expired)),
                    new UiDialogStep("ConfirmationDialog", dialog =>
                    {
                        SeeUi(dialog, expired);
                        Assert(!Ui<Button>(dialog, "CommitWrite").IsEnabled, "An exact confirmation is still required");
                        CancelUi(dialog);
                    }));
                Assert(Values(test.Database) == beforeTest && Values(live.Database) == beforeLive &&
                    !Directory.Exists(test.StateRoot) && !Directory.Exists(live.StateRoot),
                    "Expiration and cancelled review do not write to either instance");
            }
            finally { CloseUi(window); }
        }

        static void CheckUi(string root)
        {
            string output = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "screenshots");
            Assert(Thread.CurrentThread.GetApartmentState() == ApartmentState.STA, "WPF runs in an STA");
            var context = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            try
            {
                CheckMixedStrategySave(Path.Combine(root, "StrategySave"));
                CheckStrategyUi(Path.Combine(root, "Strategies"), output);
                CheckUiOffline(Path.Combine(root, "Offline"), output);
                CheckUiFeeds(Path.Combine(root, "Feeds"), output);
                CheckUiWritePeriod(Path.Combine(root, "WritePeriod"), output);
                CheckUiRestoreAtMidnight(Path.Combine(root, "RestoreAtMidnight"));
                CheckUiEmpty(Path.Combine(root, "Empty"), output);
                CheckUnavailableDraft(Path.Combine(root, "BadDraft"));
                CheckUnsavedDraft(Path.Combine(root, "Unsaved"));
                CheckUiTargetResolution(Path.Combine(root, "Discovery"), output);
                CheckDirectSave(Path.Combine(root, "DirectSave"));
                CheckUiStartup(Path.Combine(root, "Startup"), output);
                CheckUiRollingPeriod(Path.Combine(root, "RollingPeriod"), output);
                CheckUiCatalog(Path.Combine(root, "Catalog"), output);
                CheckUiExit(Path.Combine(root, "Exit"), output);
                CheckUiSwitch(Path.Combine(root, "Switch"), output);
                CheckUiConnected(Path.Combine(root, "Connected"), output);
                CheckBulkCalendar(Path.Combine(root, "BulkCalendar"));
            }
            finally { SynchronizationContext.SetSynchronizationContext(context); }
        }
    }
}
#endif
