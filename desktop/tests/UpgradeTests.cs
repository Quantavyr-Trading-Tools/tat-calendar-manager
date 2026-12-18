#if CHECK_UI
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace TatCalendar
{
    internal static partial class Tests
    {
        static string OriginalDigest(string value)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(value)));
        }

        // Recreate the 0.3.0 file format independently of the current Ledger implementation.
        static void CheckUpgrade(string root)
        {
            foreach (var target in Fixture(root))
            {
                Alter(target, "UPDATE ScheduleMaster SET TradeBlackoutDates='2027-01-01' WHERE ScheduleMasterID=2");
                var original = OpenFixture(target);
                string body = original.Identity + "\n" + Guid.NewGuid().ToString("N") + "\n" +
                    OriginalDigest(String.Join("\n", original.Rows.Where(r => r.GroupId == 1)
                        .Select(r => r.Key + "|" + r.Fingerprint + "|" + (r.Value ?? "-")))) + "|2|2027-01-01";
                string legacy = OriginalDigest(body) + "\n" + body;
                Directory.CreateDirectory(target.StateRoot);
                string ownership = Path.Combine(target.StateRoot, "ownership.txt");
                File.WriteAllText(ownership, legacy);
                var upgraded = OpenFixture(target);
                Assert(upgraded.WriteBlockReason == "" && upgraded.Managed(First) == 1 && upgraded.Existing(First) == 2,
                    "Legacy ownership is read independently of unowned groups");
                Assert(File.ReadAllText(ownership) == legacy, "Opening 0.3.0 ownership never rewrites it");
                var backup = upgraded.Save(Choose(Second, true), new HashSet<long> { 4 });
                Assert(File.ReadAllText(ownership).Contains("\nv2|") &&
                    Values(backup) == "2026-12-10,2027-01-01|2027-01-01|-|-|-", "Authorized save upgrades legacy state and preserves the backup");
                OpenFixture(target).Save(Choose(First, false), new HashSet<long> { 1, 2 });
                Assert(Values(target.Database) == "2026-12-10,2027-01-01||-|2027-01-27|-" &&
                    OpenFixture(target).Managed(Second) == 1, "After upgrade manual and out-of-scope dates stay intact");
            }
        }
    }
}
#endif
