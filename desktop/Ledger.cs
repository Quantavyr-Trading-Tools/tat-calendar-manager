using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace TatCalendar
{
    // One atomically replaced file per instance. A prepared record covers both
    // possible outcomes of SQLite COMMIT. Opening a preview never rewrites it.
    internal sealed class Ledger
    {
        readonly string identity, path, oldPattern;
        readonly string original;
        const string Damaged = "Local ownership records are missing or damaged. Check the backups and ownership file.";

        internal static string Hash(string value)
        {
            using (var hash = SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(value)));
        }

        internal static bool ValidDigest(string value)
        {
            if (value.Length != 44) return false;
            try
            {
                var bytes = Convert.FromBase64String(value);
                return bytes.Length == 32 && Convert.ToBase64String(bytes) == value;
            }
            catch (FormatException) { return false; }
        }

        static string RowState(Template row)
        {
            // Encode the raw dates separately, distinguishing NULL from an empty string.
            return Hash(row.Key + "|" + row.Fingerprint + "|" + (row.Value == null ? "-" : "+" + row.Value));
        }

        static string InventoryHash(IEnumerable<Template> rows)
        {
            return Hash(String.Join("\n", rows.Select(RowState)));
        }

        internal static string Snapshot(IEnumerable<Template> rows)
        {
            var owners = rows.Where(r => r.Owned.Count > 0).Select(r => r.Record() + "|" + RowState(r));
            return "v2|" + InventoryHash(rows) + "|" + String.Join(";", owners);
        }

        // Only 0.3.0 records used this fixed projection. Verify it exactly without
        // ever using the historical filter to choose targets for a new write.
        static string LegacyPrefix(List<Template> rows)
        {
            var prior = rows.Where(row => row.GroupId == 1).ToList();
            Target.Require(prior.Count > 0 && prior.All(r => r.Conflict == ""), Changed);
            return Hash(String.Join("\n", prior.Select(r => r.Key + "|" + r.Fingerprint + "|" + (r.Value ?? "-")))) + "|";
        }

        const string Changed = "A managed schedule changed or a previous write is unresolved. Check ownership before writing.";

        internal Ledger(Target target, string id, List<Template> rows, DateTime day)
        {
            identity = id;
            path = Path.Combine(target.StateRoot, "ownership.txt");
            oldPattern = target.Name + "-*.txt";
            original = Load();
            if (original == null) return;
            string[] lines = original.Split('\n');
            Target.Require((lines.Length == 4 || lines.Length == 5) &&
                lines[0] == Hash(String.Join("\n", lines.Skip(1))), Damaged);
            Target.Require(lines[1] == identity, "The database was replaced. Verify ownership before writing.");
            bool legacy = !lines[3].StartsWith("v2|", StringComparison.Ordinal);
            string owners;
            if (legacy || lines.Length == 5)
            {
                // Both possible outcomes of an interrupted commit include the full
                // inventory. Do not recover if neither or both could be correct.
                string prefix = legacy ? LegacyPrefix(rows) : "v2|" + InventoryHash(rows) + "|";
                var matches = lines.Skip(3).Where(s => s.StartsWith(prefix, StringComparison.Ordinal)).ToList();
                Target.Require(matches.Count == 1, Changed);
                owners = matches[0].Substring(prefix.Length);
            }
            else
            {
                // Confirmed v2 records bind each owned template independently.
                // New or removed unowned rows can be reviewed in a fresh preview.
                var record = lines[3].Split(new[] { '|' }, 3);
                Target.Require(record.Length == 3 && ValidDigest(record[1]), Damaged);
                owners = record[2];
            }
            if (owners.Length == 0) return;
            var verified = new Dictionary<Template, List<DateTime>>();
            var seen = new HashSet<long>();
            foreach (string item in owners.Split(';'))
            {
                string[] parts = item.Split('|');
                Target.Require(parts.Length == (legacy ? 2 : 3), Damaged);
                long templateId;
                Target.Require(Int64.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out templateId) &&
                    parts[0] == templateId.ToString(CultureInfo.InvariantCulture) && seen.Add(templateId) &&
                    (legacy || ValidDigest(parts[2])), Damaged);
                var dates = Template.Parse(parts[1]);
                Target.Require(dates.Count > 0, Damaged);
                // Only confirmed v2 entries can expire independently of the active inventory.
                if (!legacy && lines.Length == 4 && dates.All(d => d <= day)) continue;
                var candidates = rows.Where(r => r.Key == parts[0]).ToList();
                Target.Require(candidates.Count == 1, Changed);
                var row = candidates[0];
                Target.Require(row.Conflict == "" && (legacy ? row.GroupId == 1 : RowState(row) == parts[2]), Changed);
                Target.Require(dates.All(row.Dates.Contains), Damaged);
                verified.Add(row, dates);
            }
            foreach (var pair in verified)
                pair.Key.Owned.UnionWith(pair.Value.Where(d => d > day));
        }

        string Load()
        {
            Target.CheckPath(path);
            string folder = Path.GetDirectoryName(path);
            if (!Directory.Exists(folder)) return null;
            // Never assume an older, interrupted or partly deleted state is a new installation.
            Target.Require(!Directory.EnumerateFiles(folder, "*.pending").Any() &&
                !Directory.EnumerateFiles(folder, oldPattern).Any(), Damaged);
            try { return File.ReadAllText(path); }
            catch (FileNotFoundException) { }
            Target.Require(!Directory.EnumerateFiles(folder, "*.db3.bak").Any(), Damaged);
            return null;
        }

        internal void CheckOriginal()
        {
            Target.Require(Load() == original, "Ownership records have changed. Reload from TAT before saving.");
        }

        // Establish the initial identity before creating the first backup. Even
        // after a failed backup a missing ledger is then distinguishable.
        internal string Baseline(List<Template> rows)
        {
            CheckOriginal();
            return original ?? Write(null, Snapshot(rows));
        }

        internal string Prepare(string baseline, List<Template> before, List<Template> after)
        {
            return Write(baseline, Snapshot(before) + "\n" + Snapshot(after));
        }

        // Keep the recovery record readable and prevent replacement through COMMIT.
        internal IDisposable HoldPrepared(string pending)
        {
            Target.CheckPath(path);
            var guard = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            try
            {
                Target.Require(Load() == pending, Damaged);
                return guard;
            }
            catch { guard.Dispose(); throw; }
        }

        internal void Confirm(string pending, List<Template> after)
        {
            Write(pending, Snapshot(after));
        }

#if CHECK_UI
        internal static Action<string> BeforeReplace;
#endif

        string Write(string expected, string states)
        {
            string body = identity + "\n" + Guid.NewGuid().ToString("N") + "\n" + states;
            string content = Hash(body) + "\n" + body;
            string temp = path + "." + Guid.NewGuid().ToString("N");
            byte[] bytes = Encoding.UTF8.GetBytes(content);
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            for (int attempt = 0; ; attempt++)
            {
                Target.Require(Load() == expected, Damaged);
                if (expected == null) { File.Move(temp, path); break; }
                try
                {
#if CHECK_UI
                    if (BeforeReplace != null) BeforeReplace(path);
#endif
                    File.Replace(temp, path, null);
                    break;
                }
                catch (IOException error)
                {
                    // A Windows reader can briefly block replacement. Retry only
                    // the atomic file swap, never the database transaction.
                    int code = error.HResult & 0xffff;
                    if (attempt >= 3 || (code != 32 && code != 33 && code != 1175)) throw;
                    System.Threading.Thread.Sleep(25 << attempt);
                    Target.CheckPath(temp);
                    Target.Require(File.ReadAllBytes(temp).SequenceEqual(bytes), Damaged);
                }
            }
            Target.Require(Load() == content, Damaged);
            return content;
        }
    }
}
