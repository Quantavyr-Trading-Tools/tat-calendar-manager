using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace TatCalendar
{
    internal enum ScopeMode { All, Groups, Templates }

    internal sealed partial class CalendarDraft
    {
        static readonly Dictionary<string, bool> defaults = new Dictionary<string, bool>(StringComparer.Ordinal)
        {
            { "decision", true }, { "closed", true }, { "first", false }, { "strategy", false },
            { "short", false }, { "cpi", false }, { "jobs", false }
        };
        static readonly Encoding utf8 = new UTF8Encoding(false, true);
        const string DateFormat = "yyyy-MM-dd";

        readonly string path, instance;
        string original;
        bool saveFailed;
        internal readonly Dictionary<string, bool> Rules = new Dictionary<string, bool>(StringComparer.Ordinal);
        internal readonly Dictionary<DateTime, bool> Overrides = new Dictionary<DateTime, bool>();
        internal readonly HashSet<long> GroupIds = new HashSet<long>();
        internal readonly HashSet<long> TemplateIds = new HashSet<long>();
        internal ScopeMode Scope = ScopeMode.All;
        internal static readonly IEnumerable<int> PeriodOptions = Array.AsReadOnly(new[] { 30, 90, 180, 365 });
        int periodDays = 90;
        internal int PeriodDays
        {
            get { return periodDays; }
            set
            {
                if (!PeriodOptions.Contains(value)) throw InvalidDraft();
                periodDays = value;
            }
        }
        internal bool Persistent { get { return path != null && !saveFailed; } }
        internal bool MatchesInstance(Target target)
        {
            return instance == null || instance == (target.Live ? "live" : "test");
        }
        internal bool HasSavedDraft { get { return original != null; } }

        internal static int RuleCount { get { return defaults.Count; } }
        internal static bool IsRuleKey(string key) { return defaults.ContainsKey(key); }

        internal CalendarDraft()
        {
            RestoreRules();
        }

        internal CalendarDraft(string localAppData, bool live) : this()
        {
            if (String.IsNullOrWhiteSpace(localAppData) || !Path.IsPathRooted(localAppData))
                throw new IOException("The local calendar draft folder is unavailable.");
            instance = live ? "live" : "test";
            path = Path.Combine(localAppData, "TAT Calendar Manager", "Drafts", instance + ".txt");
            Load();
        }

        void RestoreRules()
        {
            Rules.Clear();
            foreach (var rule in defaults) Rules.Add(rule.Key, rule.Value);
        }

        internal void RestoreDefaults(DateTime today)
        {
            RestoreRules();
            DateTime end = PeriodEnd(today);
            foreach (var day in Overrides.Keys.Where(d => InPeriod(d, today, end)).ToArray())
                Overrides.Remove(day);
        }

        static DateTime PeriodEnd(DateTime today, int days)
        {
            return today.Date.AddDays(Math.Min(days, (DateTime.MaxValue.Date - today.Date).Days));
        }

        internal DateTime PeriodEnd(DateTime today)
        {
            return PeriodEnd(today, PeriodDays);
        }

        internal static bool ValidPeriodEnd(DateTime today, DateTime end)
        {
            return PeriodOptions.Any(days => end == PeriodEnd(today, days));
        }

        internal static bool InPeriod(DateTime date, DateTime today, DateTime end)
        {
            return date == date.Date && date > today.Date && date <= end;
        }

        internal bool IsBlocked(DateTime day, CalendarCatalog catalog, Strategy strategy = null)
        {
            bool value;
            if (strategy != null && strategy.Overrides.TryGetValue(day.Date, out value)) return value;
            if (Overrides.TryGetValue(day.Date, out value)) return value;
            return EventDecision(day, catalog, strategy);
        }

        internal SortedDictionary<DateTime, bool> Plan(CalendarCatalog catalog, DateTime today, Strategy strategy = null)
        {
            var result = new SortedDictionary<DateTime, bool>();
            DateTime end = PeriodEnd(today);
            foreach (DateTime day in catalog.Series.SelectMany(series => series.Dates)
                .Concat(CustomDates()).Distinct().Where(day => InPeriod(day, today, end)))
                result.Add(day, IsBlocked(day, catalog, strategy));
            return result;
        }

        string ReadDraft()
        {
            Target.CheckPath(path);
            try { return utf8.GetString(File.ReadAllBytes(path)); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            catch (DecoderFallbackException) { throw InvalidDraft(); }
            catch (IOException error) { throw new IOException("The local calendar draft could not be read.", error); }
            catch (UnauthorizedAccessException error) { throw new IOException("The local calendar draft could not be read.", error); }
        }

        string Header(int days, bool strategies)
        {
            return "TAT Calendar Draft " + (strategies ? "3 " : "2 ") + instance + " " + days.ToString(CultureInfo.InvariantCulture);
        }

        void Load()
        {
            original = ReadDraft();
            if (original == null) return;
            string[] lines = original.Split('\n');
            if (lines.Length < 5 ||
                !Enum.TryParse(lines[1], out Scope) || Scope.ToString() != lines[1] ||
                !Enum.IsDefined(typeof(ScopeMode), Scope))
                throw InvalidDraft();
            bool strategies = lines[0].StartsWith("TAT Calendar Draft 3 ", StringComparison.Ordinal);
            // Version 1 had no saved period. Leave it intact until the next local edit.
            if (lines[0] != "TAT Calendar Draft 1 " + instance)
                PeriodDays = PeriodOptions.FirstOrDefault(days => lines[0] == Header(days, strategies));

            ReadIds(lines[2], GroupIds);
            ReadIds(lines[3], TemplateIds);
            Rules.Clear();
            foreach (var value in lines[4].Split(','))
            {
                var parts = value.Split('=');
                if (parts.Length != 2 || !IsRuleKey(parts[0]) || Rules.ContainsKey(parts[0]))
                    throw InvalidDraft();
                Rules.Add(parts[0], ReadStatus(parts[1]));
            }
            if (Rules.Count != RuleCount) throw InvalidDraft();

            int end = strategies ? Array.FindIndex(lines, 5, line => line.StartsWith("S|", StringComparison.Ordinal)) : lines.Length;
            if (end < 0) throw InvalidDraft();
            if (strategies) ReadStrategies(lines, end);
            for (int i = 5; i < end; i++)
            {
                var parts = lines[i].Split('=');
                DateTime date;
                if (parts.Length != 2 || !CalendarCatalog.TryDate(parts[0], out date) || Overrides.ContainsKey(date))
                    throw InvalidDraft();
                Overrides.Add(date, ReadStatus(parts[1]));
            }
        }

        static void ReadIds(string line, HashSet<long> ids)
        {
            if (line.Length == 0) return;
            foreach (var value in line.Split(','))
            {
                long id;
                if (!Int64.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out id) ||
                    value != id.ToString(CultureInfo.InvariantCulture) || !ids.Add(id))
                    throw InvalidDraft();
            }
        }

        static bool ReadStatus(string value)
        {
            switch (value)
            {
                case "0": return false;
                case "1": return true;
                default: throw InvalidDraft();
            }
        }

        static InvalidDataException InvalidDraft()
        {
            return new InvalidDataException("The saved calendar draft is invalid.");
        }

        static string WriteIds(HashSet<long> ids)
        {
            return String.Join(",", ids.OrderBy(id => id).Select(id => id.ToString(CultureInfo.InvariantCulture)));
        }

        internal void CheckCurrent()
        {
            if (!Persistent || ReadDraft() != original)
                throw new InvalidDataException("This draft is out of date or unsaved. Reopen Calendar Manager and review your changes.");
        }

        // A second Calendar Manager must not replace the reviewed local plan
        // during the final database verification and transaction.
        internal IDisposable HoldCurrent()
        {
            if (!Persistent) throw new InvalidDataException("Save the local draft before applying changes.");
            var guard = path + ".lock";
            Target.CheckPath(guard);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Target.CheckPath(guard);
            var access = File.Open(guard, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            try { CheckCurrent(); return access; }
            catch { access.Dispose(); throw; }
        }

        internal void Save()
        {
            if (path == null) throw new IOException("The local calendar draft folder is unavailable.");
            saveFailed = true;
            if (!ValidStrategies() || !Enum.IsDefined(typeof(ScopeMode), Scope) || Rules.Count != RuleCount ||
                Rules.Keys.Any(key => !IsRuleKey(key)) || Overrides.Keys.Any(day => day != day.Date))
                throw new InvalidDataException("The calendar draft contains invalid values.");

            var lines = new List<string>
            {
                Header(PeriodDays, Strategies.Count > 0),
                Scope.ToString(),
                WriteIds(GroupIds),
                WriteIds(TemplateIds),
                String.Join(",", Rules.OrderBy(rule => rule.Key, StringComparer.Ordinal)
                    .Select(rule => rule.Key + "=" + (rule.Value ? "1" : "0")))
            };
            foreach (var entry in Overrides.OrderBy(entry => entry.Key))
                lines.Add(entry.Key.ToString(DateFormat, CultureInfo.InvariantCulture) + "=" + (entry.Value ? "1" : "0"));

            if (Strategies.Count > 0) lines.Add(StrategySection());
            string data = String.Join("\n", lines);
            if (Strategies.Count > 0) data += "\nEnd|" + Ledger.Hash(data);
            string guard = path + ".lock";
            string temporary = null;
            try
            {
                Target.CheckPath(guard);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                Target.CheckPath(guard);
                using (var access = File.Open(guard, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                {
                    if (ReadDraft() != original)
                        throw new InvalidDataException("The saved calendar draft changed. Reopen the app before saving.");
                    string candidate = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    using (var stream = new FileStream(candidate, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        temporary = candidate;
                        byte[] bytes = utf8.GetBytes(data);
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush(true);
                    }
                    if (original == null) File.Move(temporary, path);
                    else File.Replace(temporary, path, null);
                    original = data;
                    temporary = null;
                    saveFailed = false;
                }
            }
            catch (IOException error) { throw new IOException("The local calendar draft could not be saved.", error); }
            catch (UnauthorizedAccessException error) { throw new IOException("The local calendar draft could not be saved.", error); }
            finally
            {
                try { if (temporary != null) File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
