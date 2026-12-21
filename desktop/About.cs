using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace TatCalendar
{
    internal sealed partial class MainWindow
    {
        // Only fixed project URLs are opened, and only on a user's click.
        static Hyperlink SourceLink(string caption, string address)
        {
            var link = new Hyperlink(new Run(caption))
            {
                NavigateUri = new Uri(address), ToolTip = address, Foreground = Blue
            };
            link.Click += delegate
            {
                try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
                catch (Exception)
                {
                    MessageBox.Show("Open this address in your browser.\n\n" + address,
                        "Could not open link", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            };
            return link;
        }

        void AboutSource(CalendarDialog dialog, Feed source, string heading, string description, string page)
        {
            var section = new StackPanel();
            var title = Label(heading, 14, Navy, true);
            title.Inlines.Add(new Run("     "));
            title.Inlines.Add(SourceLink("Source", page));
            title.Inlines.Add(new Run("   "));
            title.Inlines.Add(SourceLink("Feed", CalendarUpdates.Url(source)));
            section.Children.Add(title);
            var text = Label(description, 13, Navy);
            text.Margin = new Thickness(0, 3, 0, 3);
            section.Children.Add(text);
            string mode = !updates.Enabled[(int)source] ? "Downloads off" : updates.Automatic ? "At startup" : "Manual refresh";
            section.Children.Add(Label(mode + "  ·  " + updates.Status(source), 12, Slate));
            dialog.Content.Children.Add(new Border
            {
                Background = Ink("#F3F6FB"), CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 0, 8), Child = section
            });
        }

        void ShowAbout()
        {
            string version = typeof(MainWindow).Assembly.GetName().Version.ToString(3);
            var dialog = new CalendarDialog(Window, "AboutDialog", "TAT Calendar Manager",
                "Version " + version + "  ·  Windows x64 beta  ·  Independent of Trade Automation Toolbox\n" +
                "Plan blackout dates in New York time. Calendar updates never change TAT.", 645);
            ((Button)dialog.Window.FindName("Cancel")).Content = "Close";
            AddAppUpdates(dialog);
            AboutSource(dialog, Feed.EconomyFacts, "CPI and US employment",
                "Economy Facts publishes the Bureau of Labor Statistics (BLS) schedule. We use only the Consumer Price Index and Employment Situation dates.",
                "https://economyfacts.us/calendar/sources");
            AboutSource(dialog, Feed.Fed, "Federal Reserve meetings",
                "The Federal Reserve lists FOMC meetings. We distinguish the first day, rate decisions and strategy meetings.",
                "https://www.federalreserve.gov/monetarypolicy/fomc.htm");
            AboutSource(dialog, Feed.Cboe, "US options trading days",
                "Local rules cover standard holidays and early closes. The optional Cboe CSV covers regular sessions. Check special hours for your product.",
                "https://www.cboe.com/about/hours/us-options/");
            var credit = Label("Bureau of Labor Statistics via ", 13, Navy);
            credit.Inlines.Add(SourceLink("Economy Facts", "https://economyfacts.us/"));
            credit.Inlines.Add(new Run("  ·  "));
            credit.Inlines.Add(SourceLink("CC BY 4.0", "https://creativecommons.org/licenses/by/4.0/"));
            credit.Inlines.Add(new Run("  ·  Filtered and converted to New York dates."));
            credit.Margin = new Thickness(0, 5, 0, 6);
            dialog.Content.Children.Add(credit);
            dialog.Content.Children.Add(Label("BLS.gov cannot vouch for the data or analyses derived from these data after the data have been retrieved from BLS.gov.", 12, Slate));
            using (var reader = new StreamReader(typeof(MainWindow).Assembly.GetManifestResourceStream("LICENSE")))
            {
                var license = new Expander
                {
                    Header = "App license  ·  MIT  ·  Copyright (c) 2026 mablass",
                    FontSize = 13, Foreground = Navy, Margin = new Thickness(0, 10, 0, 0),
                    Content = Label(reader.ReadToEnd().Trim(), 12, Slate)
                };
                dialog.Register(license, "AppLicense");
                dialog.Content.Children.Add(license);
            }
            dialog.Window.ShowDialog();
        }
    }
}
