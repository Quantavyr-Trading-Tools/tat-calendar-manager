using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;

namespace TatCalendar
{
    internal enum Feed { Fed, EconomyFacts, Cboe }

    // One source owns only its own event types and only within its checked interval.
    internal sealed class CalendarFeed
    {
        internal readonly Feed Source;
        internal readonly DateTime From, Until;
        internal readonly SortedDictionary<DateTime, string> Dates = new SortedDictionary<DateTime, string>();
        internal static readonly string[][] Keys = {
            new[] { "first", "decision", "strategy" }, new[] { "cpi", "jobs" }, new[] { "closed", "short" }
        };

        internal CalendarFeed(Feed source, DateTime from, DateTime until)
        {
            Source = source;
            From = from;
            Until = until;
        }

        static void Check(bool ok)
        {
            if (!ok) throw new InvalidDataException("Incomplete or unexpected calendar data.");
        }

        internal void Add(DateTime day, string key)
        {
            Check(day >= From && day <= Until && Keys[(int)Source].Contains(key) && !Dates.ContainsKey(day));
            Check(day.DayOfWeek != DayOfWeek.Saturday && day.DayOfWeek != DayOfWeek.Sunday);
            Dates.Add(day, key);
        }

        internal void Validate()
        {
            Check(From.Day == 1 && From.Year >= 2026 && Until >= From && Until.Year <= 2100 &&
                Until.Year - From.Year <= 2 && Until.Day == DateTime.DaysInMonth(Until.Year, Until.Month));
            if (Source == Feed.EconomyFacts)
            {
                for (DateTime m = From; m <= Until; m = m.AddMonths(1))
                {
                    var items = Dates.Where(p => p.Key >= m && p.Key < m.AddMonths(1)).Select(p => p.Value).ToArray();
                    Check(items.Length == 2 && items.Contains("cpi") && items.Contains("jobs"));
                }
                return;
            }

            Check(From.Month == 1 && Until.Month == 12);
            for (int year = From.Year; year <= Until.Year; year++)
            {
                if (Source == Feed.Cboe)
                {
                    // A missing regular closure must never become a removal on a later save.
                    foreach (var expected in MarketDays.Year(year))
                    {
                        string kind;
                        Check(Dates.TryGetValue(expected.Key, out kind) &&
                            (kind == expected.Value || (expected.Value == "short" && kind == "closed")));
                    }
                    Check(Dates.Keys.Count(day => day.Year == year) <= 20);
                }
                else
                {
                    var events = Dates.Where(p => p.Key.Year == year).ToArray();
                    Check(events.Length == 16 && events[0].Key.Month == 1 && events[15].Key.Month >= 11);
                    for (int i = 0; i < events.Length; i += 2)
                    {
                        var a = events[i];
                        var b = events[i + 1];
                        Check(a.Key.AddDays(1) == b.Key &&
                            ((a.Value == "first" && b.Value == "decision") ||
                             (a.Value == "strategy" && b.Value == "strategy")));
                    }
                }
            }
        }

        internal static CalendarFeed Parse(Feed source, string body, DateTime today, CalendarFeed previous = null)
        {
            try
            {
                var data = source == Feed.Cboe ? Options(body, today) :
                    source == Feed.Fed ? Meetings(body, today) : Releases(body, today, previous);
                data.Validate();
                Check(data.Until >= today && data.From <= new DateTime(today.Year, today.Month, 1).AddMonths(1));
                return data;
            }
            catch (Exception ex)
            {
                if (!(ex is ArgumentException || ex is FormatException || ex is OverflowException || ex is SerializationException)) throw;
                throw new InvalidDataException("Invalid calendar format.", ex);
            }
        }

        static CalendarFeed Options(string body, DateTime today)
        {
            string[] lines = body.TrimStart('\uFEFF').Replace("\r\n", "\n").TrimEnd().Split('\n');
            int start = Array.IndexOf(lines, "##");
            Check(start >= 0 && start <= 12 && start + 2 < lines.Length &&
                lines.Take(start).All(s => s.StartsWith("#", StringComparison.Ordinal)) &&
                lines[start + 1] == "Holiday Name,Date,Regular Trading Hours,Global Trading Hours");
            var rows = new List<KeyValuePair<DateTime, string>>();
            for (int i = start + 2; i < lines.Length; i++)
            {
                // Ignore names and global hours. Permit CSV quoting, including commas in names.
                var fields = Regex.Matches(lines[i], @"(?:^|,)(?:""((?:[^""]|"""")*)""|([^,""]*))(?=,|$)");
                Check(fields.Count == 4 && fields.Cast<Match>().Sum(m => m.Length) == lines[i].Length);
                string date = fields[1].Value.TrimStart(',').Trim('"');
                string hours = fields[2].Value.TrimStart(',').Trim('"');
                DateTime day;
                Check(CalendarCatalog.TryDate(date, out day));
                Check(hours == "None" || hours == "09:30:00 - 13:00:00");
                rows.Add(new KeyValuePair<DateTime, string>(day, hours == "None" ? "closed" : "short"));
            }
            int last = rows.Max(p => p.Key.Year);
            Check(rows.Min(p => p.Key.Year) <= today.Year && last >= Math.Max(today.Year, CalendarCatalog.End.Year)
                && last <= today.Year + 2);
            var result = new CalendarFeed(Feed.Cboe, new DateTime(today.Year, 1, 1), new DateTime(last, 12, 31));
            foreach (var row in rows.Where(row => row.Key >= result.From)) result.Add(row.Key, row.Value);
            return result;
        }

        static CalendarFeed Meetings(string html, DateTime today)
        {
            var years = Regex.Matches(html, @"\b(20\d\d) FOMC Meetings\s*<", RegexOptions.CultureInvariant)
                .Cast<Match>().ToArray();
            var active = years.Where(y => Int32.Parse(y.Groups[1].Value) >= today.Year).ToArray();
            Check(active.Length > 0 && active.Length <= 3);
            int last = active.Max(y => Int32.Parse(y.Groups[1].Value));
            var result = new CalendarFeed(Feed.Fed, new DateTime(today.Year, 1, 1), new DateTime(last, 12, 31));
            foreach (Match heading in active)
            {
                int year = Int32.Parse(heading.Groups[1].Value);
                int end = years.Where(y => y.Index > heading.Index).Select(y => y.Index).DefaultIfEmpty(html.Length).Min();
                string[] blocks = html.Substring(heading.Index, end - heading.Index)
                    .Split(new[] { "fomc-meeting__month" }, StringSplitOptions.None);
                Check(blocks.Length == 9);
                foreach (string block in blocks.Skip(1))
                {
                    var month = Regex.Match(block, @"<strong>\s*([A-Za-z]+)(?:/([A-Za-z]+))?\s*</strong>");
                    var days = Regex.Match(block, @"fomc-meeting__date[^>]*>\s*(\d{1,2})-(\d{1,2})\*?\s*<");
                    Check(month.Success && days.Success);
                    var a = new DateTime(year, Month(month.Groups[1].Value), Int32.Parse(days.Groups[1].Value));
                    var b = new DateTime(year, month.Groups[2].Success ? Month(month.Groups[2].Value) : a.Month,
                        Int32.Parse(days.Groups[2].Value));
                    bool strategy = Regex.IsMatch(block, @"Monetary\s+Policy\s+Strategy\s+Meeting", RegexOptions.IgnoreCase);
                    if (year == 2027 && a.Month == 10) Check(strategy);
                    result.Add(a, strategy ? "strategy" : "first");
                    result.Add(b, strategy ? "strategy" : "decision");
                }
            }
            return result;
        }

        static int Month(string name)
        {
            return DateTime.ParseExact(name, new[] { "MMM", "MMMM" }, CultureInfo.InvariantCulture, DateTimeStyles.None).Month;
        }

        [DataContract]
        sealed class ReleaseCalendar
        {
            [DataMember(Name = "items", IsRequired = true)] public Release[] Items { get; set; }
        }

        [DataContract]
        sealed class Release
        {
            [DataMember(Name = "slug")] public string Key { get; set; }
            [DataMember(Name = "agency")] public string Agency { get; set; }
            [DataMember(Name = "dateSource")] public string DateSource { get; set; }
            [DataMember(Name = "status")] public string Status { get; set; }
            [DataMember(Name = "at")] public string Utc { get; set; }
            [DataMember(Name = "date")] public string Date { get; set; }
        }

        static CalendarFeed Releases(string json, DateTime today, CalendarFeed previous)
        {
            ReleaseCalendar calendar;
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json.TrimStart('\uFEFF'))))
                calendar = (ReleaseCalendar)new DataContractJsonSerializer(typeof(ReleaseCalendar)).ReadObject(stream);
            Check(calendar != null && calendar.Items != null && calendar.Items.Length <= 3000);
            var eastern = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
            var first = new DateTime(today.Year, today.Month, 1);
            var events = new List<KeyValuePair<DateTime, string>>();
            foreach (var item in calendar.Items)
            {
                Check(item != null);
                if (item.Key != "jobs" && item.Key != "cpi") continue;
                DateTime day;
                Check(CalendarCatalog.TryDate(item.Date, out day));
                if (day < first) continue;
                Check(item.Agency == "BLS" && item.DateSource == "BLS" && item.Status == "official");
                DateTime utc;
                Check(DateTime.TryParseExact(item.Utc, new[] { "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", "yyyy-MM-dd'T'HH:mm:ss'Z'" },
                    CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out utc));
                Check(TimeZoneInfo.ConvertTimeFromUtc(utc, eastern) == day.AddHours(8).AddMinutes(30));
                events.Add(new KeyValuePair<DateTime, string>(day, item.Key));
            }
            Check(events.Any(p => p.Key >= today));
            // The rolling feed drops published reports. Complete the current month only
            // with already elapsed dates from the last checked calendar for that month.
            DateTime next = first.AddMonths(1);
            var current = events.Where(p => p.Key < next).ToArray();
            if (current.Length < 2)
            {
                var known = previous != null && previous.From <= first && previous.Until >= first
                    ? previous.Dates.AsEnumerable()
                    : new CalendarCatalog().Series.Where(s => Keys[(int)Feed.EconomyFacts].Contains(s.Key))
                        .SelectMany(s => s.Dates.Select(d => new KeyValuePair<DateTime, string>(d, s.Key)));
                if (current.Length == 0)
                {
                    Check(!known.Any(p => p.Key >= today && p.Key < next));
                    first = next;
                }
                else
                {
                    var prior = known.SingleOrDefault(p => p.Value != current[0].Value && p.Key >= first && p.Key < today);
                    Check(prior.Key != default(DateTime));
                    events.Add(prior);
                }
            }
            var last = events.Max(p => p.Key);
            var result = new CalendarFeed(Feed.EconomyFacts, first,
                new DateTime(last.Year, last.Month, DateTime.DaysInMonth(last.Year, last.Month)));
            foreach (var row in events) result.Add(row.Key, row.Value);
            return result;
        }
    }
}
