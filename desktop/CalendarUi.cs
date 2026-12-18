using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace TatCalendar
{
    internal sealed partial class MainWindow
    {
        bool starting, refreshing;
        string refreshError;
        internal Func<Feed, string> FetchCalendar = CalendarUpdates.Download;

        internal async void StartCalendar()
        {
            if (starting || sessionStarted) return;
            starting = true;
            if (updates.Automatic) await RefreshSources();
            BeginSession();
        }

        static string SourceName(Feed source)
        {
            return source == Feed.Cboe ? "Cboe · US options regular hours" :
                source == Feed.Fed ? "Federal Reserve · FOMC" : "Economy Facts · CPI and US jobs report (BLS)";
        }

        void RenderCalendarStatus()
        {
            bool issues = refreshError != null || updates.Warning;
            var button = Control<Button>("RefreshCalendar");
            Control<Button>("About").IsEnabled = !busy;
            button.IsEnabled = !busy;
            button.ToolTip = String.Join("\n", CalendarUpdates.Sources.Select(f => SourceName(f) + "\n" + updates.Status(f)));
            var status = Control<TextBlock>("CalendarStatus");
            status.Text = refreshing ? "Updating…" : issues ? "Check sources" :
                updates.HasCache ? "Saved updates" : "Built-in calendar";
            status.Foreground = issues ? Ink("#FFD790") : Ink("#AEC0DE");
        }

        async void ShowCalendarSources()
        {
            var dialog = new CalendarDialog(Window, "CalendarSourcesDialog", "Refresh Calendar",
                "Download public calendars directly from the selected providers. No TAT data is sent or changed.", 565);
            if (refreshError != null) dialog.Notice(refreshError);
            var boxes = new CheckBox[CalendarUpdates.Sources.Length];
            foreach (var source in CalendarUpdates.Sources)
            {
                var box = boxes[(int)source] = new CheckBox { Content = SourceName(source), FontWeight = FontWeights.SemiBold,
                    IsChecked = updates.Enabled[(int)source], Foreground = Navy, Margin = new Thickness(0, 0, 0, 3) };
                dialog.Register(box, "Include" + source);
                dialog.Content.Children.Add(box);
                var detail = Label(updates.Status(source), 13, Slate);
                detail.Margin = new Thickness(20, 0, 0, 12);
                dialog.Content.Children.Add(detail);
            }
            var startup = new CheckBox { Content = "Refresh automatically at startup", IsChecked = updates.Automatic,
                Margin = new Thickness(0, 6, 0, 12) };
            dialog.Register(startup, "AutoRefresh");
            dialog.Content.Children.Add(startup);
            dialog.Line("Turning off a source stops downloads and keeps its last valid dates on this PC. See About & Sources for details.");
            if (updates.Warning) dialog.Notice("Check the sources above. Refresh any unreadable cache before saving to TAT.");
            dialog.Line("Review any changes before saving to TAT. Check special closures with the exchange.");
            bool refresh = false;
            dialog.Button("SaveSources", "Save settings", delegate { }, false);
            var update = dialog.Button("UpdateSources", "Refresh now", () => refresh = true, true);
            Action enable = delegate
            {
                update.IsEnabled = startup.IsEnabled = boxes.Any(b => b.IsChecked == true);
                if (!startup.IsEnabled) startup.IsChecked = false;
            };
            foreach (var box in boxes)
            {
                box.Checked += delegate { enable(); };
                box.Unchecked += delegate { enable(); };
            }
            enable();
            if (dialog.Window.ShowDialog() != true) return;
            try
            {
                updates.Configure(startup.IsChecked == true, boxes.Select(b => b.IsChecked == true).ToArray());
                refreshError = null;
            }
            catch (Exception)
            {
                refreshError = "Could not save refresh settings. Check local permissions and close other windows.";
                RenderCalendarStatus();
                return;
            }
            if (refresh) await RefreshSources();
            else RenderCalendarStatus();
        }

        async Task RefreshSources()
        {
            busy = refreshing = true;
            var before = connection;
            connection = "Updating calendars…";
            Render();
            try
            {
                var day = today().Date;
                await Task.Run(() => updates.Refresh(day, FetchCalendar));
                catalog = updates.Catalog(today().Date);
                refreshError = null;
                if (!unsaved && draft.Persistent) notice = null;
            }
            catch (Exception)
            {
                refreshError = "Calendar refresh failed. Close other windows, check local permissions and restart.";
            }
            finally
            {
                busy = refreshing = false;
                connection = before;
                Render();
            }
        }
    }
}
