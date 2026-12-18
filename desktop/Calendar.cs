using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace TatCalendar
{
    internal sealed class CalendarSeries
    {
        internal readonly string Key, Label, Title;
        internal readonly DateTime[] Dates;

        internal CalendarSeries(string key, string label, string title, DateTime[] dates)
        {
            Key = key;
            Label = label;
            Title = title;
            Dates = dates;
        }
    }

    internal sealed class CalendarCatalog
    {
        internal static readonly DateTime Start = new DateTime(2026, 12, 1);
        internal static readonly DateTime End = new DateTime(2027, 12, 31);
        internal DateTime Through = End;
        internal readonly List<CalendarSeries> Series = new List<CalendarSeries>();

        internal CalendarCatalog()
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("termine.txt"))
            {
                if (stream == null) throw new InvalidDataException("The event catalog is missing.");
                using (var reader = new StreamReader(stream, new UTF8Encoding(false, true)))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        string[] parts = line.Split('|');
                        if (parts.Length != 4 || parts.Any(String.IsNullOrWhiteSpace) ||
                            !CalendarDraft.IsRuleKey(parts[0]) || !keys.Add(parts[0]))
                            throw new InvalidDataException("The event catalog contains an invalid category.");
                        var dates = new HashSet<DateTime>();
                        if (parts[0] == "closed" || parts[0] == "short")
                        {
                            if (parts[3] != "us-options-v1") throw new InvalidDataException("Unknown market calendar.");
                            for (int year = Start.Year; year <= End.Year; year++)
                                foreach (var item in MarketDays.Year(year))
                                    if (item.Key >= Start && item.Key <= End && item.Value == parts[0]) dates.Add(item.Key);
                        }
                        else foreach (string value in parts[3].Split(' '))
                        {
                            DateTime date;
                            if (!TryDate(value, out date) || date < Start || date > End || !dates.Add(date))
                                throw new InvalidDataException("The event catalog contains an invalid or duplicate date.");
                        }
                        Series.Add(new CalendarSeries(parts[0], parts[1], parts[2], dates.OrderBy(d => d).ToArray()));
                    }
                }
            }
            if (Series.Count != CalendarDraft.RuleCount)
                throw new InvalidDataException("The event catalog is missing categories.");
        }

        internal void Apply(IEnumerable<CalendarFeed> feeds, DateTime today)
        {
            var coverage = new[] { End, End, End };
            foreach (var feed in feeds)
            {
                int source = (int)feed.Source;
                if (feed.From <= today || feed.From <= End.AddDays(1))
                    if (feed.Until > coverage[source]) coverage[source] = feed.Until;
                for (int i = 0; i < Series.Count; i++)
                {
                    var series = Series[i];
                    if (!CalendarFeed.Keys[source].Contains(series.Key)) continue;
                    var dates = series.Dates.Where(d => d < feed.From || d > feed.Until)
                        .Concat(feed.Dates.Where(p => p.Value == series.Key).Select(p => p.Key));
                    Series[i] = new CalendarSeries(series.Key, series.Label, series.Title, dates.OrderBy(d => d).ToArray());
                }
            }
            Through = coverage.Min();
        }

        internal IEnumerable<CalendarSeries> On(DateTime date)
        {
            return Series.Where(s => s.Dates.Contains(date.Date));
        }

        internal static bool TryDate(string value, out DateTime date)
        {
            return DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out date) && value.Length == 10;
        }
    }
}
