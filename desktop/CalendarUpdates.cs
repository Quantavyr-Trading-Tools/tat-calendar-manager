using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TatCalendar
{
    internal sealed class CalendarUpdates
    {
        internal static readonly Feed[] Sources = { Feed.Cboe, Feed.Fed, Feed.EconomyFacts };
        static readonly string[] Urls = {
            "https://www.federalreserve.gov/monetarypolicy/fomccalendars.htm",
            "https://economyfacts.us/releases/calendar.json",
            "https://www.cboe.com/us/options/holidays/csv/"
        };
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        readonly string folder;
        const int CacheLimit = 16 * 1024, RecoveryLimit = 1024 * 1024;
        readonly CacheFile[] revisions = new CacheFile[3];
        readonly CalendarFeed[] feeds = new CalendarFeed[3];
        readonly DateTime[] stamps = new DateTime[3];
        readonly string[] faults = new string[3];
        readonly bool[] broken = new bool[3];
        internal bool Automatic;
        internal readonly bool[] Enabled = { false, true, false };
        bool legacyBls;
        internal static string Url(Feed source) { return Urls[(int)source]; }

        // Keep the 0.3.5 file and settings slot. The source name inside
        // the checksum distinguishes a legacy direct download from Economy Facts.
        static string CacheName(Feed source)
        {
            return source == Feed.EconomyFacts ? "Bls" : source.ToString();
        }
        internal bool Warning { get { return faults.Any(f => f != null); } }
        internal bool Damaged { get { return broken.Any(v => v); } }
        internal bool HasCache { get { return feeds.Any(f => f != null); } }

        internal CalendarUpdates(string local)
        {
            folder = Path.Combine(local, "TAT Calendar Manager", "Calendar");
            try
            {
                string settings = Text(Read("settings"));
                if (settings == null) Automatic = true;
                else if (settings.Length == 4 && settings.All(c => c == '0' || c == '1'))
                {
                    Automatic = settings[0] == '1';
                    foreach (var source in Sources) Enabled[(int)source] = settings[1 + (int)source] == '1';
                }
            }
            catch (Exception) { Automatic = false; }
            foreach (var source in Sources)
            {
                int i = (int)source;
                try
                {
                    revisions[i] = Read(CacheName(source));
                    string value = Text(revisions[i]);
                    if (value != null) feeds[i] = Decode(value, source, out stamps[i]);
                }
                catch (Exception)
                {
                    broken[i] = true;
                    faults[i] = revisions[i] != null ? "Unreadable cache" :
                        @"Close the app. Check access to %LOCALAPPDATA%\TAT Calendar Manager\Calendar\" +
                        CacheName(source) + ".txt. Move files over 1 MiB aside, restart and refresh.";
                }
            }
        }

        internal CalendarCatalog Catalog(DateTime day)
        {
            var catalog = new CalendarCatalog();
            catalog.Apply(feeds.Where(f => f != null), day);
            return catalog;
        }

        internal string Status(Feed source)
        {
            int i = (int)source;
            string status = feeds[i] == null ? (source == Feed.Cboe ? "Calculated dates" : "Built-in dates")
                : "Last success " + stamps[i].ToLocalTime().ToString("MMM d, yyyy HH:mm", Inv) +
                " local · through " + feeds[i].Until.ToString("MMM yyyy", Inv);
            if (source == Feed.EconomyFacts)
                status = feeds[i] == null ? "Built-in BLS dates" : (legacyBls ? "Earlier BLS cache · " : "") + status;
            if (faults[i] != null) status = faults[i] + " · " + status;
            return status;
        }

        internal void Configure(bool automatic, bool[] selected)
        {
            Target.Require(selected.Length == Enabled.Length && (!automatic || selected.Any(v => v)), "Select a calendar.");
            using (Lock()) Write("settings", (automatic ? "1" : "0") + String.Concat(selected.Select(v => v ? "1" : "0")));
            Automatic = automatic;
            selected.CopyTo(Enabled, 0);
            for (int i = 0; i < Enabled.Length; i++)
                if (!Enabled[i] && !broken[i]) faults[i] = null;
        }

        internal static string Download(Feed source)
        {
            return DownloadText(Url(source));
        }

        internal static string DownloadText(string url)
        {
            var request = WebRequest.CreateHttp(url);
            request.UserAgent = "TAT-Calendar-Manager/" + typeof(CalendarUpdates).Assembly.GetName().Version;
            request.AllowAutoRedirect = false;
            request.Timeout = request.ReadWriteTimeout = 10000;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            request.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using (var limit = new Timer(state => request.Abort(), null, 15000, Timeout.Infinite))
            using (var response = (HttpWebResponse)request.GetResponse())
            using (var stream = response.GetResponseStream())
            using (var body = new MemoryStream())
            {
                if (response.StatusCode != HttpStatusCode.OK) throw new InvalidDataException();
                byte[] buffer = new byte[8192];
                int n;
                while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (body.Length + n > 1024 * 1024) throw new InvalidDataException();
                    body.Write(buffer, 0, n);
                }
                return Utf8.GetString(body.ToArray());
            }
        }

        // Called on a worker. Perform independent GETs, then publish under the same lock as a save.
        internal void Refresh(DateTime today, Func<Feed, string> download)
        {
            var fresh = new CalendarFeed[3];
            Parallel.ForEach(Sources, source =>
            {
                int i = (int)source;
                if (!Enabled[i] || (broken[i] && revisions[i] == null)) return;
                try
                {
                    var old = feeds[i];
                    var next = CalendarFeed.Parse(source, download(source), today, old);
                    if (old != null && (next.Until < old.Until ||
                        old.Dates.Any(p => p.Key >= today && p.Key < next.From) ||
                        (source == Feed.Cboe && old.Dates.Any(p => p.Key >= today && !next.Dates.ContainsKey(p.Key)))))
                        throw new InvalidDataException();
                    fresh[i] = next;
                }
                catch (WebException e)
                {
                    using (var response = e.Response as HttpWebResponse)
                        faults[i] = response == null ? "Unavailable" : "HTTP " + (int)response.StatusCode;
                }
                catch (Exception) { faults[i] = "Download rejected"; }
            });
            using (HoldCurrent(fresh))
            {
                foreach (var data in fresh.Where(f => f != null))
                {
                    int i = (int)data.Source;
                    DateTime stamp = DateTime.UtcNow;
                    string value = Encode(data, stamp);
                    try
                    {
                        var revision = new CacheFile(Utf8.GetBytes(value));
                        Write(CacheName(data.Source), value);
                        if (data.Source == Feed.EconomyFacts) legacyBls = false;
                        feeds[i] = data;
                        stamps[i] = stamp;
                        revisions[i] = revision;
                        broken[i] = false;
                        faults[i] = null;
                    }
                    catch (Exception) { faults[i] = "Could not save update"; }
                }
            }
        }

        static string Hash(string value)
        {
            using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(Utf8.GetBytes(value)));
        }

        static string Encode(CalendarFeed data, DateTime stamp)
        {
            string body = String.Join("\n", new[] { data.Source.ToString(), stamp.ToString("o", Inv),
                data.From.ToString("yyyy-MM-dd", Inv), data.Until.ToString("yyyy-MM-dd", Inv) }
                .Concat(data.Dates.Select(d => d.Key.ToString("yyyy-MM-dd", Inv) + "|" + d.Value)));
            return Hash(body) + "\n" + body;
        }

        CalendarFeed Decode(string value, Feed source, out DateTime stamp)
        {
            var lines = value.Split('\n');
            DateTime from, until;
            if (lines.Length < 6 || lines[0] != Hash(value.Substring(lines[0].Length + 1)) ||
                (lines[1] != source.ToString() && lines[1] != CacheName(source)) ||
                !DateTime.TryParseExact(lines[2], "o", Inv, DateTimeStyles.RoundtripKind, out stamp) ||
                stamp.Kind != DateTimeKind.Utc || !CalendarCatalog.TryDate(lines[3], out from) ||
                !CalendarCatalog.TryDate(lines[4], out until)) throw new InvalidDataException();
            var data = new CalendarFeed(source, from, until);
            foreach (string line in lines.Skip(5))
            {
                var parts = line.Split('|');
                DateTime date;
                if (parts.Length != 2 || !CalendarCatalog.TryDate(parts[0], out date)) throw new InvalidDataException();
                data.Add(date, parts[1]);
            }
            data.Validate();
            if (source == Feed.EconomyFacts) legacyBls = lines[1] == "Bls";
            return data;
        }

        // Never decode more than 16 KiB. For recovery only, fingerprint a
        // bounded oversized file so a later refresh can detect a changed tail.
        sealed class CacheFile
        {
            internal readonly byte[] Content;
            readonly byte[] oversizedDigest;

            internal CacheFile(byte[] bytes)
            {
                if (bytes.Length > CacheLimit) throw new InvalidDataException();
                Content = bytes;
            }

            internal CacheFile(Stream file)
            {
                if (file.Length > RecoveryLimit) throw new InvalidDataException();
                using (var sha = SHA256.Create()) oversizedDigest = sha.ComputeHash(file);
            }

            internal bool Matches(CacheFile other)
            {
                return other != null && (Content == null
                    ? other.Content == null && oversizedDigest.SequenceEqual(other.oversizedDigest)
                    : other.Content != null && Content.SequenceEqual(other.Content));
            }
        }

        CacheFile Read(string name)
        {
            var path = Path.Combine(folder, name + ".txt");
            Target.CheckPath(path);
            try
            {
                using (var file = new BinaryReader(File.OpenRead(path)))
                {
                    if (file.BaseStream.Length > CacheLimit) return new CacheFile(file.BaseStream);
                    return new CacheFile(file.ReadBytes(CacheLimit + 1));
                }
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        static string Text(CacheFile value)
        {
            if (value == null) return null;
            if (value.Content == null) throw new InvalidDataException();
            using (var reader = new StreamReader(new MemoryStream(value.Content), Utf8))
                return reader.ReadToEnd();
        }

        void Write(string name, string content)
        {
            WriteSetting(Path.Combine(folder, name + ".txt"), content);
        }

        internal static void WriteSetting(string path, string content)
        {
            Target.CheckPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Target.CheckPath(path);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    byte[] data = Utf8.GetBytes(content);
                    file.Write(data, 0, data.Length);
                    file.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        FileStream Lock()
        {
            var path = Path.Combine(folder, "calendar.lock");
            Target.CheckPath(path);
            Directory.CreateDirectory(folder);
            return File.Open(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }

        internal IDisposable HoldCurrent()
        {
            return HoldCurrent(null);
        }

        IDisposable HoldCurrent(CalendarFeed[] fresh)
        {
            Target.Require(fresh != null || !Damaged,
                "A calendar cache is damaged. Refresh the affected source and review again before saving.");
            var guard = Lock();
            try
            {
                foreach (var source in Sources)
                {
                    // Refresh replaces only successful downloads. A TAT save
                    // still verifies every source, including disabled ones.
                    if (fresh != null && fresh[(int)source] == null) continue;
                    var current = Read(CacheName(source));
                    var expected = revisions[(int)source];
                    Target.Require(current == null ? expected == null : current.Matches(expected),
                        "Calendar data changed in another window. Restart and review again.");
                }
                return guard;
            }
            catch { guard.Dispose(); throw; }
        }
    }
}
