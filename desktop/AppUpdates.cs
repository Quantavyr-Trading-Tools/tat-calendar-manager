using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace TatCalendar
{
    [DataContract]
    internal sealed class AppRelease
    {
        const int PageSize = 30;
        internal static readonly string Api = "https://api.github.com/repos/Quantavyr-Trading-Tools/tat-calendar-manager/releases?per_page=" + PageSize;
        [DataMember(Name = "tag_name")] public string Tag { get; set; }
        [DataMember(Name = "draft")] public bool? Draft { get; set; }

        internal static Version Latest(string json)
        {
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                var releases = (AppRelease[])new DataContractJsonSerializer(typeof(AppRelease[])).ReadObject(stream);
                if (releases == null) return null;
                Version latest = null;
                // Published betas use the same numeric tags as stable releases.
                foreach (var release in releases.Take(PageSize))
                {
                    Version version;
                    if (release == null || release.Draft != false ||
                        !Regex.IsMatch(release.Tag ?? "", @"\Av[0-9]+\.[0-9]+\.[0-9]+\z") ||
                        !Version.TryParse(release.Tag.Substring(1), out version) ||
                        "v" + version != release.Tag) continue;
                    if (latest == null || version > latest) latest = version;
                }
                return latest;
            }
        }
    }

    internal sealed partial class MainWindow
    {
        const string ReleasePage = "https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/tag/v";
        string CheckFile { get { return Path.Combine(local, "TAT Calendar Manager", "check-app-updates"); } }
        bool AppChecksEnabled()
        {
            try
            {
                Target.CheckPath(CheckFile);
                return File.ReadAllText(CheckFile).Trim() == "enabled";
            }
            catch (FileNotFoundException) { return true; }
            catch (DirectoryNotFoundException) { return true; }
            catch (InvalidDataException) { return false; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        string checkStatus = "Changes apply at the next start. No automatic installation.";
        TextBlock openCheckStatus;
        bool checkStarted;

        internal Func<string> FetchRelease = () => CalendarUpdates.DownloadText(AppRelease.Api);

        internal async void StartAppCheck()
        {
            if (checkStarted) return;
            checkStarted = true;
            if (!AppChecksEnabled()) return;
            checkStatus = "Checking GitHub for app updates...";
            var latest = await Task.Run(() => CheckRelease(FetchRelease));
            if (!Window.IsVisible) return;
            ShowRelease(latest);
        }

        internal static Version CheckRelease(Func<string> fetch)
        {
            try { return AppRelease.Latest(fetch()); }
            catch (Exception) { return null; }
        }

        internal void ShowRelease(Version latest)
        {
            if (latest == null) checkStatus = "Could not check GitHub for app updates.";
            else if (latest <= typeof(MainWindow).Assembly.GetName().Version)
                checkStatus = "No newer release found on GitHub.";
            else
            {
                checkStatus = "Version " + latest + " available. Use the sidebar link to view the release.";
                var label = Control<TextBlock>("AppVersion");
                var link = SourceLink("Update available · " + latest, ReleasePage + latest);
                link.Foreground = Ink("#BDEAFF");
                label.Inlines.Clear();
                label.Inlines.Add(link);
            }
            if (openCheckStatus != null) openCheckStatus.Text = checkStatus;
        }

        void AddAppUpdates(CalendarDialog dialog)
        {
            var option = new CheckBox {
                Content = "Check GitHub for updates at startup", Foreground = Navy,
                IsChecked = AppChecksEnabled()
            };
            dialog.Register(option, "CheckAppUpdates");
            dialog.Content.Children.Add(option);
            var status = Label(checkStatus, 12, Slate);
            status.Margin = new Thickness(0, 3, 0, 10);
            dialog.Content.Children.Add(status);
            openCheckStatus = status;
            dialog.Window.Closed += delegate { openCheckStatus = null; };
            option.Click += delegate
            {
                try
                {
                    CalendarUpdates.WriteSetting(CheckFile, option.IsChecked == true ? "enabled" : "disabled");
                    status.Text = "Saved for the next start. No automatic installation.";
                }
                catch (Exception)
                {
                    option.IsChecked = AppChecksEnabled();
                    status.Text = "Could not save this setting. Check folder permissions.";
                }
            };
        }
    }
}
