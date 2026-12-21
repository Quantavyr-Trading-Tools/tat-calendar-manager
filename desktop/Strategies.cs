using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TatCalendar
{
    // An absent entry always follows the current parent value, including after reload.
    internal sealed class Strategy
    {
        internal readonly string Name;
        internal readonly Dictionary<string, bool> Rules = new Dictionary<string, bool>(StringComparer.Ordinal);
        internal readonly Dictionary<DateTime, bool> Overrides = new Dictionary<DateTime, bool>();
        internal readonly Dictionary<long, string> Schedules = new Dictionary<long, string>();

        internal Strategy(string name) { Name = name; }

        internal Strategy Copy()
        {
            var copy = new Strategy(Name);
            foreach (var p in Rules) copy.Rules.Add(p.Key, p.Value);
            foreach (var p in Overrides) copy.Overrides.Add(p.Key, p.Value);
            foreach (var p in Schedules) copy.Schedules.Add(p.Key, p.Value);
            return copy;
        }

        internal static bool ValidName(string name)
        {
            return !String.IsNullOrWhiteSpace(name) && name == name.Trim() && name.Length <= 48 &&
                !name.Any(Char.IsControl) && !String.Equals(name, CalendarDraft.Global, StringComparison.OrdinalIgnoreCase);
        }

        internal static string Binding(CalendarStore source, Template row)
        {
            // Blackout edits do not change the schedule fingerprint. A new database,
            // a reused ID or a changed schedule requires an explicit reassignment.
            return Ledger.Hash(source.Identity + "|" + row.Key + "|" + row.Fingerprint);
        }

        internal bool Matches(CalendarStore source, Template row)
        {
            string saved;
            return Schedules.TryGetValue(row.Id, out saved) && saved == Binding(source, row);
        }
    }

    internal sealed partial class CalendarDraft
    {
        internal const string Global = "Global rules";
        internal readonly List<Strategy> Strategies = new List<Strategy>();

        internal bool Rule(string key, Strategy strategy)
        {
            bool value;
            return strategy != null && strategy.Rules.TryGetValue(key, out value) ? value : Rules[key];
        }

        internal bool EventDecision(DateTime day, CalendarCatalog catalog, Strategy strategy)
        {
            return catalog.On(day).Any(series => Rule(series.Key, strategy));
        }

        internal IEnumerable<DateTime> CustomDates()
        {
            return Overrides.Keys.Concat(Strategies.SelectMany(s => s.Overrides.Keys)).Distinct();
        }

        internal bool ValidStrategies()
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ids = new HashSet<long>();
            return Strategies.All(s => Strategy.ValidName(s.Name) && names.Add(s.Name) &&
                s.Rules.Keys.All(IsRuleKey) && s.Overrides.Keys.All(d => d == d.Date) &&
                s.Schedules.All(p => ids.Add(p.Key) && Ledger.ValidDigest(p.Value)));
        }

        // Version 3 keeps the global settings intact and appends a canonical section.
        // The trailer covers the whole draft so truncation cannot silently drop a binding.
        internal string StrategySection()
        {
            var lines = new List<string>();
            foreach (var strategy in Strategies)
            {
                lines.Add("S|" + Convert.ToBase64String(utf8.GetBytes(strategy.Name)));
                foreach (var p in strategy.Schedules.OrderBy(p => p.Key))
                    lines.Add("M|" + p.Key.ToString(CultureInfo.InvariantCulture) + "|" + p.Value);
                foreach (var p in strategy.Rules.OrderBy(p => p.Key, StringComparer.Ordinal))
                    lines.Add("R|" + p.Key + "|" + (p.Value ? "1" : "0"));
                foreach (var p in strategy.Overrides.OrderBy(p => p.Key))
                    lines.Add("D|" + p.Key.ToString(DateFormat, CultureInfo.InvariantCulture) + "|" + (p.Value ? "1" : "0"));
            }
            return String.Join("\n", lines);
        }

        void ReadStrategies(string[] lines, int start)
        {
            Strategy current = null;
            for (int i = start; i < lines.Length - 1; i++)
            {
                var parts = lines[i].Split('|');
                if (parts.Length == 2 && parts[0] == "S")
                {
                    try { current = new Strategy(utf8.GetString(Convert.FromBase64String(parts[1]))); }
                    catch (FormatException) { throw InvalidDraft(); }
                    catch (ArgumentException) { throw InvalidDraft(); }
                    Strategies.Add(current);
                    continue;
                }
                if (current == null || parts.Length != 3) throw InvalidDraft();
                long id;
                DateTime day;
                if (parts[0] == "M" && Int64.TryParse(parts[1], NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out id)) current.Schedules[id] = parts[2];
                else if (parts[0] == "R") current.Rules[parts[1]] = ReadStatus(parts[2]);
                else if (parts[0] == "D" && CalendarCatalog.TryDate(parts[1], out day))
                    current.Overrides[day] = ReadStatus(parts[2]);
                else throw InvalidDraft();
            }
            if (current == null || !ValidStrategies() ||
                StrategySection() != String.Join("\n", lines.Skip(start).Take(lines.Length - start - 1)) ||
                lines.Last() != "End|" + Ledger.Hash(String.Join("\n", lines.Take(lines.Length - 1))))
                throw InvalidDraft();
        }
    }
}
