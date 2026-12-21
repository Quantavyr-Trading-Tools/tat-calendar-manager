#if CHECK_UI
using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Controls;
using System.Windows.Documents;

namespace TatCalendar
{
    internal static partial class Tests
    {
        static string OptionsFixture(int last)
        {
            var csv = new StringBuilder("# Fixture\n#\n##\r\nHoliday Name,Date,Regular Trading Hours,Global Trading Hours\r\n");
            for (int year = 2026; year <= last; year++)
                foreach (var day in MarketDays.Year(year))
                    csv.Append("\"Sample, holiday\"," + day.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "," +
                        (day.Value == "closed" ? "None" : "09:30:00 - 13:00:00") + ",ignored\r\n");
            return csv.ToString();
        }

        static string MeetingFixture()
        {
            var html = new StringBuilder();
            foreach (int year in new[] { 2026, 2027 })
            {
                html.Append(year + " FOMC Meetings</h4>");
                foreach (int month in new[] { 1, 3, 4, 6, 7, 9, 10, 11 })
                {
                    var day = new DateTime(year, month, 1);
                    while (day.DayOfWeek != DayOfWeek.Tuesday) day = day.AddDays(1);
                    html.Append("<div class=\"fomc-meeting__month\"><strong>" +
                        day.ToString("MMMM", CultureInfo.InvariantCulture) + "</strong></div>");
                    html.Append("<div class=\"fomc-meeting__date\">" + day.Day + "-" + (day.Day + 1) + "*</div>");
                    if (month == 10 && year == 2027) html.Append("Monetary Policy Strategy Meeting");
                }
            }
            return html.ToString();
        }

        static string ReleaseEvent(string key, string date, string utc)
        {
            return "{\"slug\":\"" + key + "\",\"date\":\"" + date + "\",\"agency\":\"BLS\",\"dateSource\":\"BLS\"," +
                "\"status\":\"official\",\"at\":\"" + date + "T" + utc + "\"}";
        }

        static string ReleaseList(params string[] items)
        {
            return "{\"items\":[" + String.Join(",", items) + "]}";
        }

        static readonly string Cpi = ReleaseEvent("cpi", "2027-01-12", "13:30:00.000Z");
        static readonly string Jobs = ReleaseEvent("jobs", "2027-01-08", "13:30:00Z");
        static readonly string ReleaseFixture = ReleaseList(Cpi, Jobs, "{\"slug\":\"jobless-claims\"}", "{\"slug\":\"ppi\"}");

        static string FeedFixture(Feed source)
        {
            return source == Feed.Cboe ? OptionsFixture(2027) : source == Feed.Fed ? MeetingFixture() : ReleaseFixture;
        }

        static void CheckCalendarFeeds(string root)
        {
            var csv = OptionsFixture(2027);
            var options = CalendarFeed.Parse(Feed.Cboe, csv, Today);
            string normalized = String.Join("\n", options.Dates.Select(d =>
                d.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "|" + d.Value));
            using (var sha = System.Security.Cryptography.SHA256.Create())
                Assert(BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(normalized))).Replace("-", "") ==
                    "38711FF354157DF1EC43B1969DC1BBD174CA7A45E37AA668BD62C40079912658",
                    "Independent session rules match the 23 date and RTH classifications reviewed on 2026-12-18");
            Assert(options.Dates.Count == 23 && options.Dates.Count(d => d.Value == "closed") == 20 &&
                options.Dates[new DateTime(2026, 11, 27)] == "short" && options.Dates[new DateTime(2026, 12, 24)] == "short" &&
                options.Dates[new DateTime(2027, 11, 26)] == "short" && options.Dates[new DateTime(2027, 12, 24)] == "closed",
                "Shortened regular sessions and observed Christmas");
            foreach (string invalid in new[] { "<html/>", OptionsFixture(2026), csv.Replace("Regular Trading", "Other"),
                csv.Replace("13:00:00", "12:00:00"), csv.Replace("2027-11-26", "2027-11-25"),
                csv.Replace("2027-11-26", "2027-11-29"), csv + "extra,2027-02-13,None,None",
                csv.Substring(0, csv.LastIndexOf("\"Sample", StringComparison.Ordinal)) })
                Block(() => CalendarFeed.Parse(Feed.Cboe, invalid, Today), "Unsafe CSV");
            Assert(CalendarFeed.Parse(Feed.Cboe, OptionsFixture(2028), First).Until.Year == 2028, "CSV rolls forward");
            var fed = CalendarFeed.Parse(Feed.Fed, MeetingFixture(), Today);
            Assert(fed.Dates.Count == 32 && fed.Dates.Count(p => p.Value == "strategy") == 2, "Strategy meeting");
            Block(() => CalendarFeed.Parse(Feed.Fed, MeetingFixture().Replace("Strategy", "Unknown"), Today), "Ambiguous Fed");
            Assert(CalendarUpdates.Url(Feed.EconomyFacts) == "https://economyfacts.us/releases/calendar.json" &&
                CalendarUpdates.Sources.All(s => new Uri(CalendarUpdates.Url(s)).Host != "www.bls.gov"), "No direct BLS downloads");
            var releases = CalendarFeed.Parse(Feed.EconomyFacts, ReleaseFixture, Today);
            Assert(releases.Dates.Count == 2 && releases.Dates[First.AddDays(11)] == "cpi" &&
                releases.Dates[First.AddDays(7)] == "jobs", "Ignore other reports and convert winter UTC");
            var summer = ReleaseList(ReleaseEvent("cpi", "2027-06-11", "12:30:00.000Z"),
                ReleaseEvent("jobs", "2027-06-04", "12:30:00Z"));
            Assert(CalendarFeed.Parse(Feed.EconomyFacts, summer, new DateTime(2027, 6, 1)).Dates.Count == 2, "Summer UTC");
            foreach (var invalid in new[] { "{}", "bad", "{\"items\":[null]}", ReleaseList(Cpi), ReleaseList(Cpi, Jobs, Jobs),
                ReleaseFixture.Replace("official", "estimated"), ReleaseFixture.Replace("BLS", "other"),
                ReleaseFixture.Replace("13:30", "12:30"), ReleaseFixture.Replace("12T13", "13T13"),
                ReleaseList(Cpi, Jobs, ReleaseEvent("jobs", "2027-02-05", "13:30:00Z")),
                ReleaseList(Cpi, Jobs, ReleaseEvent("jobs", "2027-03-05", "13:30:00Z"),
                    ReleaseEvent("cpi", "2027-03-10", "13:30:00Z")) })
                Block(() => CalendarFeed.Parse(Feed.EconomyFacts, invalid, Today), "Invalid or incomplete release calendar");
            var moved = ReleaseList(ReleaseEvent("cpi", "2027-01-14", "13:30:00Z"));
            var rolling = CalendarFeed.Parse(Feed.EconomyFacts, moved, First.AddDays(9), releases);
            Assert(rolling.Dates[First.AddDays(7)] == "jobs" && rolling.Dates[First.AddDays(13)] == "cpi",
                "Keep an elapsed report when the remaining release is rescheduled");
            Block(() => CalendarFeed.Parse(Feed.EconomyFacts, moved, First, releases), "Do not fill a missing future release");
            Block(() => CalendarFeed.Parse(Feed.EconomyFacts, ReleaseFixture, new DateTime(2026, 12, 1)),
                "Do not skip the current month while known releases are still due");
            var fromBaseline = CalendarFeed.Parse(Feed.EconomyFacts, moved, First.AddDays(9));
            Assert(fromBaseline.Dates[First.AddDays(7)] == "jobs", "An elapsed baseline date may complete the rolling month");
            Block(() => CalendarFeed.Parse(Feed.EconomyFacts, ReleaseFixture, First.AddMonths(1)), "Expired response");

            var managers = Fixture(root);
            var before = managers.Select(m => Values(m.Database)).ToArray();
            var updates = new CalendarUpdates(root);
            bool requested = false;
            Assert(updates.Automatic && !updates.HasCache && updates.Enabled.SequenceEqual(new[] { false, true, false }),
                "Only Economy Facts at startup in a fresh profile");
            updates.Refresh(Today, s => { if (s == Feed.Cboe) requested = true; return FeedFixture(s); });
            Assert(!requested && updates.HasCache && !updates.Warning, "Optional source skipped");
            var stale = new CalendarUpdates(root);
            updates.Configure(true, new[] { true, true, true });
            updates.Refresh(Today, s => s == Feed.EconomyFacts ? "no data" : s == Feed.Cboe ?
                csv + "extra,2027-01-04,None,None" : FeedFixture(s));
            Assert(updates.Warning && updates.Status(Feed.EconomyFacts).Contains("Last success") &&
                updates.Status(Feed.Cboe).Contains("Last success"), "Successful sources survive an independent failure");
            Block(() => { using (stale.HoldCurrent()) { } }, "Other window refreshed before save");
            var reload = new CalendarUpdates(root);
            var catalog = reload.Catalog(Today);
            Assert(reload.Automatic && reload.Enabled[(int)Feed.Cboe] && !reload.Warning && catalog.On(First.AddDays(3)).Any(p => p.Key == "closed") &&
                catalog.On(First.AddDays(11)).Any(p => p.Key == "cpi") && !catalog.On(First.AddDays(12)).Any(p => p.Key == "cpi"),
                "Cache survives restart and overlays only the validated interval");
            Assert(catalog.On(new DateTime(2027, 2, 11)).Any(p => p.Key == "cpi"), "Later offline dates remain");
            reload.Refresh(Today, s => s == Feed.Cboe ? csv : "");
            Assert(reload.Warning && reload.Catalog(Today).On(First.AddDays(3)).Any(p => p.Key == "closed"),
                "A missing special closure never silently removes the cached date");
            var folder = Path.Combine(root, "TAT Calendar Manager", "Calendar");
            var settingsPath = Path.Combine(folder, "settings.txt");
            var oldPath = Path.Combine(folder, "Bls.txt");
            var oldBody = String.Join("\n", File.ReadAllText(oldPath).Split('\n').Skip(1)).Replace("EconomyFacts", "Bls");
            using (var sha = System.Security.Cryptography.SHA256.Create())
                File.WriteAllText(oldPath, Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(oldBody))) + "\n" + oldBody);
            File.WriteAllText(settingsPath, "0100");
            var migrated = new CalendarUpdates(root);
            Assert(!migrated.Automatic && !migrated.Enabled[(int)Feed.EconomyFacts] && !migrated.Damaged &&
                migrated.Status(Feed.EconomyFacts).Contains("Earlier BLS cache"), "Keep legacy dates and explicit opt-out");
            migrated.Configure(false, new[] { false, true, false });
            migrated.Refresh(Today, s => ReleaseFixture);
            Assert(!migrated.Status(Feed.EconomyFacts).Contains("Earlier BLS cache") &&
                File.ReadAllText(oldPath).Contains("EconomyFacts"), "Successful new update replaces prior source identity");
            Assert(!File.ReadAllText(Path.Combine(folder, "Cboe.txt")).Contains("Sample"), "No raw provider content");
            File.AppendAllText(Path.Combine(folder, "Cboe.txt"), "bad");
            var corrupt = new CalendarUpdates(root);
            Block(() => { using (corrupt.HoldCurrent()) { } }, "Damaged cache blocks writes");
            Assert(corrupt.Warning && corrupt.Status(Feed.Cboe).Contains("Calculated") &&
                corrupt.Catalog(Today).On(First).Any(p => p.Key == "closed"), "Damaged cache falls back to local rules");
            corrupt.Configure(true, new[] { false, false, true });
            int calls = 0;
            corrupt.Refresh(Today, s => { Interlocked.Increment(ref calls); return s == Feed.Cboe ? csv : ""; });
            using (corrupt.HoldCurrent()) Assert(calls == 1 && !corrupt.Warning, "Cboe-only refresh repairs cache");
            var cachePath = Path.Combine(folder, "Cboe.txt");
            File.WriteAllBytes(cachePath, new byte[] { 0xc3, 0x28 });
            var malformed = new CalendarUpdates(root);
            Assert(malformed.Damaged && malformed.Warning, "Invalid UTF-8 marks the cache as damaged");
            Block(() => { using (malformed.HoldCurrent()) { } }, "Unreadable bytes prevent saving");
            File.WriteAllBytes(cachePath, new byte[] { 0xc3, 0x29 });
            Block(() => malformed.Refresh(Today, FeedFixture), "Do not repair a different damaged revision");
            malformed = new CalendarUpdates(root);
            malformed.Refresh(Today, FeedFixture);
            using (malformed.HoldCurrent())
                Assert(!malformed.Damaged && !new CalendarUpdates(root).Damaged, "Refresh repairs invalid UTF-8");
            File.Delete(settingsPath);
            Directory.CreateDirectory(settingsPath);
            Assert(!new CalendarUpdates(root).Automatic, "Unreadable settings do not enable automatic downloads");
            CheckOversizedCache(Path.Combine(root, "Size"));
            Assert(before.SequenceEqual(managers.Select(m => Values(m.Database))), "No TAT changes on refresh");
        }

        static void CheckOversizedCache(string root)
        {
            var folder = Path.Combine(root, "TAT Calendar Manager", "Calendar");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "Cboe.txt");
            new CalendarUpdates(root).Configure(false, new[] { false, false, true });
            foreach (int size in new[] { 16385, 1024 * 1024 })
            {
                var bytes = new byte[size];
                File.WriteAllBytes(path, bytes);
                var stale = new CalendarUpdates(root);
                Assert(stale.Damaged && !stale.HasCache, "Oversized cache cannot supply dates");
                Block(() => { using (stale.HoldCurrent()) { } }, "Oversized cache blocks saving to TAT");
                bytes[size - 1] = 1;
                File.WriteAllBytes(path, bytes);
                Block(() => stale.Refresh(Today, FeedFixture), "Detect a changed tail outside the decoding limit");
                Assert(File.ReadAllBytes(path).SequenceEqual(bytes), "Stale refresh preserves the new revision");
                var repair = new CalendarUpdates(root);
                repair.Refresh(Today, FeedFixture);
                using (repair.HoldCurrent())
                    Assert(!repair.Warning && !new CalendarUpdates(root).Damaged && new FileInfo(path).Length <= 16384,
                        "Refresh repairs a bounded oversized revision");
            }

            var huge = new byte[1024 * 1024 + 1];
            File.WriteAllBytes(path, huge);
            var limited = new CalendarUpdates(root);
            limited.Configure(false, new[] { false, true, true });
            int calls = 0;
            limited.Refresh(Today, source => { Interlocked.Increment(ref calls); return FeedFixture(source); });
            Assert(calls == 1 && limited.Status(Feed.EconomyFacts).Contains("Last success") &&
                File.Exists(Path.Combine(folder, "Bls.txt")), "One blocked source does not prevent other updates");
            Assert(limited.Damaged && limited.Status(Feed.Cboe).Contains("Cboe.txt") &&
                limited.Status(Feed.Cboe).Contains("1 MiB") && File.ReadAllBytes(path).SequenceEqual(huge),
                "Very large files remain untouched with explicit recovery instructions");
            Block(() => { using (limited.HoldCurrent()) { } }, "Repair required before TAT saves");
            File.Move(path, path + ".old");
            var restarted = new CalendarUpdates(root);
            restarted.Refresh(Today, FeedFixture);
            using (restarted.HoldCurrent())
                Assert(!restarted.Damaged && !restarted.Warning, "Moving the excessive file aside allows recovery");
        }

        static void CheckAppReleases()
        {
            const string stable = "{\"tag_name\":\"v0.3.9\",\"draft\":false,\"prerelease\":false}";
            const string beta = "{\"tag_name\":\"v0.3.10\",\"draft\":false,\"prerelease\":true}";
            const string draft = "{\"tag_name\":\"v1.0.0\",\"draft\":true,\"prerelease\":false}";
            Assert(AppRelease.Api == "https://api.github.com/repos/Quantavyr-Trading-Tools/tat-calendar-manager/releases?per_page=30",
                "Request one page of public releases including prereleases");
            Assert(MainWindow.CheckRelease(() => "[" + stable + "," + beta + "," + draft + "]") == new Version("0.3.10"),
                "Highest numeric tag wins even when marked as a prerelease");
            Assert(MainWindow.CheckRelease(() => "[" + beta + "," + stable.Replace("0.3.9", "0.4.0") + "]") == new Version("0.4.0"),
                "A newer stable release wins over a beta");
            var page = String.Join(",", Enumerable.Repeat(stable, 29));
            Assert(MainWindow.CheckRelease(() => "[" + page + "," + beta + "," + stable.Replace("0.3.9", "2.0.0") + "]")
                == new Version("0.3.10"), "Consider the thirtieth release and ignore later entries");
            foreach (var tag in new[] { "0.3.11", "V0.3.11", "v0.3", "v0.3.11.0", "v0.3.11-rc", "v0.3.011",
                "v0.3.11\\n", "v0.3.11/extra", "v0.3.2147483648" })
                Assert(MainWindow.CheckRelease(() => "[" + beta.Replace("v0.3.10", tag) + "," + stable + "]")
                    == new Version("0.3.9"), "Ignore noncanonical tags without losing valid releases: " + tag);
            Assert(MainWindow.CheckRelease(() => "[null,{}, {\"tag_name\":\"v1.2.3\"}," + draft + "]") == null,
                "Require a published release with an explicit false draft flag");
            Assert(MainWindow.CheckRelease(() => "[]") == null && MainWindow.CheckRelease(() => stable) == null &&
                MainWindow.CheckRelease(() => "bad") == null && MainWindow.CheckRelease(() => { throw new IOException(); }) == null,
                "Empty, malformed and offline responses cannot produce a release link");
        }

        static void CheckUiFeeds(string root, string output)
        {
            CheckAppReleases();
            MainWindow desktop;
            var window = OpenUi(root, out desktop);
            int calls = 0;
            try
            {
                desktop.FetchCalendar = s => { Interlocked.Increment(ref calls); return FeedFixture(s); };
                desktop.ShowRelease(typeof(MainWindow).Assembly.GetName().Version);
                desktop.ShowRelease(new Version("0.0.1"));
                var versionLabel = Ui<TextBlock>(window, "AppVersion");
                Assert(!versionLabel.Inlines.OfType<Hyperlink>().Any(), "No update link for equal or older versions");
                DriveDialogs(window, () => ClickUi(window, "About"), new UiDialogStep("AboutDialog", dialog =>
                {
                    SeeUi(dialog, "TAT Calendar Manager");
                    SeeUi(dialog, "Economy Facts");
                    var links = UiDescendants(dialog).OfType<TextBlock>().SelectMany(t => t.Inlines.OfType<Hyperlink>()).ToList();
                    Assert(links.Any(link => new TextRange(link.ContentStart, link.ContentEnd).Text == "CC BY 4.0" &&
                        link.NavigateUri.AbsoluteUri == "https://creativecommons.org/licenses/by/4.0/"), "Credit and license link");
                    Assert(CalendarUpdates.Sources.All(s => links.Any(link => link.NavigateUri.AbsoluteUri == CalendarUpdates.Url(s))),
                        "About links to all configured endpoints");
                    SeeUi(dialog, "Built-in BLS dates");
                    SeeUi(dialog, "Federal Reserve");
                    SeeUi(dialog, "Cboe");
                    CaptureUi(window, "33-about-sources", root, output, dialog);
                    var option = Ui<CheckBox>(dialog, "CheckAppUpdates");
                    Assert(option.IsChecked == true, "App checks default on");
                    var license = Ui<Expander>(dialog, "AppLicense");
                    license.IsExpanded = true;
                    var notice = ((TextBlock)license.Content).Text;
                    Assert(notice.Contains("Copyright (c) 2026 mablass") &&
                        notice.Contains("Permission is hereby granted") && notice.Contains("DEALINGS IN THE SOFTWARE."),
                        "About includes the embedded MIT license and copyright");
                    CancelUi(dialog);
                }));
                DriveDialogs(window, () => ClickUi(window, "RefreshCalendar"), new UiDialogStep("CalendarSourcesDialog", dialog =>
                {
                    SeeUi(dialog, "Economy Facts");
                    CaptureUi(window, "32-refresh-calendar", root, output, dialog);
                    CancelUi(dialog);
                }));
                Assert(calls == 0, "About and cancelled refresh do not start a download");
                int releaseCalls = 0;
                desktop.FetchRelease = () =>
                {
                    Interlocked.Increment(ref releaseCalls);
                    return "[{\"tag_name\":\"v99.0.1\",\"draft\":false,\"prerelease\":true,\"html_url\":\"https://example.invalid/\"}]";
                };
                desktop.StartAppCheck();
                desktop.StartAppCheck();
                desktop.StartCalendar();
                WaitUi(window);
                Assert(calls == 1, "Only one download on startup");
                DriveDialogs(window, () => ClickUi(window, "About"), new UiDialogStep("AboutDialog", dialog =>
                {
                    SeeUi(dialog, "Last success");
                    var option = Ui<CheckBox>(dialog, "CheckAppUpdates");
                    Assert(option.IsChecked == true, "App checks persisted");
                    option.IsChecked = false;
                    ClickUi(option);
                    Assert(releaseCalls == 1 && versionLabel.Inlines.OfType<Hyperlink>().Single().NavigateUri.AbsoluteUri ==
                        "https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/tag/v99.0.1", "Single startup check with fixed release link");
                    CancelUi(dialog);
                }));
                DriveDialogs(window, () => ClickUi(window, "RefreshCalendar"), new UiDialogStep("CalendarSourcesDialog", dialog =>
                {
                    SeeUi(dialog, "Calculated dates");
                    Assert(Ui<CheckBox>(dialog, "IncludeEconomyFacts").IsChecked == true, "Economy Facts selected");
                    Ui<CheckBox>(dialog, "IncludeFed").IsChecked = true;
                    Ui<CheckBox>(dialog, "IncludeCboe").IsChecked = true;
                    Ui<CheckBox>(dialog, "AutoRefresh").IsChecked = true;
                    ClickUi(dialog, "UpdateSources");
                }));
                WaitUi(window);
                Assert(calls == 4, "All selected sources checked once");
                SeeUi(window, "Saved updates");
                DriveDialogs(window, () => ClickUi(window, "RefreshCalendar"), new UiDialogStep("CalendarSourcesDialog", dialog =>
                {
                    SeeUi(dialog, "Last success");
                    CancelUi(dialog);
                }));
                Assert(calls == 4, "No request on cancel");
            }
            finally { CloseUi(window); }
            window = OpenUi(root, out desktop);
            try
            {
                desktop.FetchCalendar = s => { Interlocked.Increment(ref calls); throw new IOException(); };
                int disabledCalls = 0;
                desktop.FetchRelease = () => { Interlocked.Increment(ref disabledCalls); return "{}"; };
                desktop.StartAppCheck();
                desktop.StartCalendar();
                WaitUi(window);
                Assert(calls == 7, "Startup uses saved selection");
                Assert(disabledCalls == 0, "Saved opt-out skips GitHub on restart");
                SeeUi(window, "Check sources");
                DriveDialogs(window, () => ClickUi(window, "About"), new UiDialogStep("AboutDialog", dialog =>
                {
                    SeeUi(dialog, "Download rejected");
                    Assert(Ui<CheckBox>(dialog, "CheckAppUpdates").IsChecked == false, "Opt-out remains visible after restart");
                    string setting = Path.Combine(root, "TAT Calendar Manager", "check-app-updates");
                    using (File.OpenRead(setting))
                    {
                        var option = Ui<CheckBox>(dialog, "CheckAppUpdates");
                        option.IsChecked = true;
                        ClickUi(option);
                        Assert(option.IsChecked == false && File.ReadAllText(setting) == "disabled",
                            "Failed replacement preserves the previous GitHub preference");
                        SeeUi(dialog, "Could not save this setting");
                    }
                    SeeUi(dialog, "Last success");
                    CancelUi(dialog);
                }));
                DriveDialogs(window, () => ClickUi(window, "RefreshCalendar"), new UiDialogStep("CalendarSourcesDialog", dialog =>
                {
                    Ui<CheckBox>(dialog, "AutoRefresh").IsChecked = false;
                    ClickUi(dialog, "SaveSources");
                }));
            }
            finally { CloseUi(window); }
            window = OpenUi(root, out desktop);
            try
            {
                desktop.FetchCalendar = s => { Interlocked.Increment(ref calls); return FeedFixture(s); };
                desktop.StartCalendar();
                WaitUi(window);
                Assert(calls == 7, "Disabling automatic downloads persists after restart");
            }
            finally { CloseUi(window); }
        }
    }
}
#endif
