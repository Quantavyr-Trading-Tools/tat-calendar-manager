using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace TatCalendar
{
    internal sealed partial class MainWindow
    {
        const string ExpectedTatFolder = @"%LOCALAPPDATA%\Packages\TradeAutomationToolbox_*\LocalState";

        void ShowTatLocation()
        {
            var selected = snapshot != null ? snapshot.TargetDb : target;
            var dialog = new CalendarDialog(Window, "LocationDialog", "TAT location · " + AccessName,
                selected == null ? "No single database is selected. Use Find TAT to check again."
                    : "Use these paths to verify the selected database.", 650);
            string statusText = selected == null ? connection
                : snapshot == null ? "Detected · read access required" : "Last read from TAT  ·  " +
                    snapshot.ReadAt.ToString("MMM d, yyyy  HH:mm", English) + " (New York)";
            var status = Label(statusText, 14, selected == null ? Gold : Blue, true);
            status.Margin = new Thickness(0, 0, 0, 14);
            dialog.Register(status, "LocationStatus");
            dialog.Content.Children.Add(status);

            if (selected == null)
            {
                AddLocationField(dialog, "ExpectedFolder", "Expected data folder pattern", ExpectedTatFolder);
                AddLocationField(dialog, "ExpectedFile", "Expected database file", live ? "data.db3" : "test.db3");
            }
            else
            {
                AddLocationField(dialog, "DatabaseFolder", "Data folder", Path.GetDirectoryName(selected.Database));
                AddLocationField(dialog, "DatabasePath", "Database file", selected.Database);
            }

            var close = (Button)dialog.Window.FindName("Cancel");
            close.Content = "Close";
            close.IsDefault = true;
            dialog.Window.Loaded += delegate { close.Focus(); };
            dialog.Window.ShowDialog();
        }

        static void AddLocationField(CalendarDialog dialog, string name, string label, string path)
        {
            var caption = Label(label, 13, Slate, true);
            caption.Margin = new Thickness(0, 0, 0, 4);
            dialog.Content.Children.Add(caption);
            var field = new TextBox
            {
                Text = path, IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
                FontSize = 13, Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 0, 9),
                Background = Ink("#F4F7FB"), BorderBrush = LineBrush, Foreground = Navy
            };
            AutomationProperties.SetLabeledBy(field, caption);
            dialog.Register(field, name);
            dialog.Content.Children.Add(field);
        }
    }
}
