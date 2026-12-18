#if CHECK_UI
using System;
using System.Collections.Generic;
using System.IO;

namespace TatCalendar
{
    internal static partial class Tests
    {
        static void CheckExpired(string root)
        {
            foreach (var target in Fixture(root))
            {
                var dates = Choose(First, true);
                dates.Add(Second, true);
                OpenFixture(target).Save(dates, new HashSet<long> { 2 });
                string path = Path.Combine(target.StateRoot, "ownership.txt");
                string confirmed = File.ReadAllText(path);
                Alter(target, target.Live ? "DELETE FROM ScheduleMaster WHERE ScheduleMasterID=2"
                    : "UPDATE ScheduleMaster SET IsActive=0 WHERE ScheduleMasterID=2");
                var mixed = new CalendarStore(target, () => First);
                Assert(mixed.WriteBlockReason.Length > 0, "One remaining future date keeps ownership checks active");

                DateTime day = target.Live ? Second.AddDays(1) : Second;
                Func<CalendarStore> read = () => new CalendarStore(target, () => day);
                Assert(read().WriteBlockReason == "" && File.ReadAllText(path) == confirmed,
                    "Expired ownership of a removed or inactive schedule does not block a fresh preview");

                // Keep the envelope checksum valid so each malformed entry reaches the parser.
                string body = confirmed.Substring(confirmed.IndexOf('\n') + 1);
                string entry = body.Substring(body.IndexOf("|2|", StringComparison.Ordinal) + 1);
                foreach (string invalid in new[] {
                    body + ";" + entry,
                    body.Replace("|2|", "|bad|"),
                    body.Replace("2027-01-27", "2027-01-01"),
                    body.Substring(0, body.Length - 1) + "!",
                    body + "\n" + body.Substring(body.LastIndexOf('\n') + 1)
                })
                {
                    File.WriteAllText(path, OriginalDigest(invalid) + "\n" + invalid);
                    Assert(read().WriteBlockReason.Length > 0, "Malformed or unresolved records cannot expire");
                }

                File.WriteAllText(path, confirmed);
                string before = Values(target.Database);
                DateTime next = day.AddDays(1);
                string backup = read().Save(Choose(next, true), new HashSet<long> { 4 });
                Assert(Values(backup) == before && read().Managed(next) == 1 &&
                    Values(target.Database).Split('|')[1] == before.Split('|')[1],
                    "An unrelated future write preserves the inactive schedule and its historical dates");
            }
        }
    }
}
#endif
