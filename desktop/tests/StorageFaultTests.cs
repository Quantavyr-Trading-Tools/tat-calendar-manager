#if CHECK_UI
using System;
using System.IO;
using System.Linq;

namespace TatCalendar
{
    internal static partial class Tests
    {
        static void CheckStorageFaults(string root)
        {
            var pair = Fixture(root);
            foreach (var target in pair)
            {
                var store = OpenFixture(target);
                var otherDraft = new CalendarDraft(root, !target.Live);
                var plan = new ChangeSet(store, otherDraft, new CalendarCatalog(), Today);
                Assert(!plan.CanApply && plan.Changes.Count == 0 && plan.Block.Contains("another instance"),
                    "Do not compare a draft with the opposite instance");
                Block(() => store.Save(plan), "Opposite instance draft");
                Assert(!Directory.Exists(target.StateRoot), "No state created for a mismatched draft");
            }

            var test = pair[0];
            byte[] live = File.ReadAllBytes(pair[1].Database);
            string path = Path.Combine(test.StateRoot, "ownership.txt");
            string original = Values(test.Database);
            Directory.CreateDirectory(path);
            var unreadable = OpenFixture(test);
            Assert(!unreadable.OwnershipVerified && unreadable.WriteBlockReason.Length > 0,
                "A directory at the ownership path is not a new installation");
            Block(() => unreadable.Save(Choose(First, true)), "Unreadable ownership blocks changes");
            Directory.Delete(path);
            Assert(Values(test.Database) == original, "No changes with unreadable ownership");

            // Exercise both sides of COMMIT without changing permissions or filling the drive.
            foreach (bool committed in new[] { false, true })
            {
                int swaps = 0;
                bool failed = false;
                try
                {
                    Ledger.BeforeReplace = delegate
                    {
                        if (++swaps == (committed ? 2 : 1))
                            throw new IOException("Synthetic disk full", unchecked((int)0x80070070));
                    };
                    OpenFixture(test).Save(Choose(First, true));
                }
                catch (IOException error)
                {
                    failed = committed ? error.Message.Contains("Write unconfirmed") &&
                        error.InnerException is IOException && error.InnerException.HResult == unchecked((int)0x80070070)
                        : error.HResult == unchecked((int)0x80070070);
                }
                finally { Ledger.BeforeReplace = null; }
                Assert(failed && swaps == (committed ? 2 : 1), "Disk full stops the write without retry");
                var current = OpenFixture(test);
                Assert(current.OwnershipVerified && current.Managed(First) == (committed ? 2 : 0) &&
                    current.Existing(First) == (committed ? 3 : 1), "Reconcile a failed ledger write on reload");
                var backups = Directory.GetFiles(test.StateRoot, "*.db3.bak");
                Assert(backups.Length == swaps && backups.All(f => Values(f) == original),
                    "One verified pre-change backup per attempt");
            }

            string previous = Values(test.Database);
            bool denied = false;
            try
            {
                Ledger.BeforeReplace = delegate { throw new UnauthorizedAccessException(); };
                OpenFixture(test).Save(Choose(First, false));
            }
            catch (UnauthorizedAccessException) { denied = true; }
            finally { Ledger.BeforeReplace = null; }
            Assert(denied && Values(test.Database) == previous && OpenFixture(test).Managed(First) == 2,
                "Denied ledger replacement preserves all dates and previously recoverable ownership");

            try
            {
                CalendarStore.CommitCheckpoint = committed =>
                {
                    if (!committed) File.AppendAllText(path, "damaged");
                };
                Block(() => OpenFixture(test).Save(Choose(First, false)), "Prepared record changed before commit");
            }
            finally { CalendarStore.CommitCheckpoint = null; }
            Assert(File.ReadAllText(path).EndsWith("damaged") && !OpenFixture(test).OwnershipVerified &&
                Values(test.Database) == previous, "Rollback protects the manual date and leaves damaged evidence intact");
            Assert(live.SequenceEqual(File.ReadAllBytes(pair[1].Database)) && !Directory.Exists(pair[1].StateRoot),
                "TEST failures leave LIVE data and ownership alone");

            var corrupt = Fixture(Path.Combine(root, "Corrupt")).First();
            var approved = OpenFixture(corrupt);
            var bytes = File.ReadAllBytes(corrupt.Database);
            bytes[0] = 0;
            File.WriteAllBytes(corrupt.Database, bytes);
            Block(() => OpenFixture(corrupt), "Unreadable SQLite header");
            Block(() => approved.Save(Choose(Second, true)), "Database damaged after review");
            Assert(bytes.SequenceEqual(File.ReadAllBytes(corrupt.Database)) &&
                !File.Exists(Path.Combine(corrupt.StateRoot, "ownership.txt")) &&
                !Directory.EnumerateFiles(corrupt.StateRoot, "*.db3.bak").Any(),
                "No repair, backup or ownership update for a damaged database");
        }
    }
}
#endif
