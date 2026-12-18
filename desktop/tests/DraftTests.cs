using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TatCalendar
{
    internal static partial class Tests
    {
        static void CheckEventRules(CalendarCatalog catalog)
        {
            var draft = new CalendarDraft { PeriodDays = 365 };
            foreach (string key in draft.Rules.Keys.ToArray()) draft.Rules[key] = false;
            var examples = new Dictionary<string, DateTime>
            {
                { "decision", new DateTime(2027, 1, 27) }, { "closed", new DateTime(2027, 6, 18) },
                { "first", new DateTime(2027, 1, 26) }, { "strategy", new DateTime(2027, 10, 26) },
                { "short", new DateTime(2026, 12, 24) }, { "cpi", new DateTime(2027, 1, 13) },
                { "jobs", new DateTime(2027, 1, 8) }
            };
            foreach (var example in examples)
            {
                draft.Rules[example.Key] = true;
                var plan = draft.Plan(catalog, Today);
                Assert(examples.All(item => plan[item.Value] == (item.Key == example.Key)),
                    "Only the enabled event category blocks its sample date: " + example.Key);
                draft.Rules[example.Key] = false;
            }

            var overlap = new DateTime(2027, 9, 14);
            draft.Rules["cpi"] = true;
            Assert(draft.IsBlocked(overlap, catalog), "CPI alone blocks the first FOMC day");
            draft.Rules["first"] = true;
            Assert(draft.Plan(catalog, Today).Count(pair => pair.Value) == 18,
                "Seven FOMC starts and twelve CPI releases include one shared blackout");
            draft.Overrides[overlap] = false;
            Assert(!draft.Plan(catalog, Today)[overlap], "One Normal override takes precedence over both active rules");
            draft.Overrides.Clear();
            Assert(draft.Plan(catalog, Today)[overlap], "Resetting the override restores the shared blackout");

            var last = new DateTime(2027, 12, 31);
            Assert(CalendarCatalog.End == last && catalog.On(new DateTime(2027, 12, 24)).Single().Key == "closed",
                "The reviewed period includes the December 2027 closure");
            foreach (int days in new[] { 30, 90, 180, 365 })
            {
                draft.PeriodDays = days;
                Assert(draft.Plan(catalog, last).Count == 0, "No events extrapolated into 2028 for " + days + " days");
                draft.Overrides[last.AddDays(1)] = true;
                draft.Overrides[last.AddDays(days + 1)] = true;
                var manual = draft.Plan(catalog, last).Single();
                Assert(manual.Key == last.AddDays(1) && manual.Value, "Manual dates still respect the period after expiry");
                draft.Overrides.Clear();
            }
        }

        static void CheckDraft(string root)
        {
            var catalog = new CalendarCatalog();
            CheckEventRules(catalog);
            var today = new DateTime(2026, 12, 18);
            var collision = new DateTime(2027, 9, 14);
            var manual = new DateTime(2027, 1, 2);
            var test = new CalendarDraft(root, false);
            var live = new CalendarDraft(root, true);

            Assert(test.Scope == ScopeMode.All && test.GroupIds.Count == 0 && test.TemplateIds.Count == 0,
                "All active schedules are the default scope");
            Assert(test.Rules.Keys.OrderBy(key => key).SequenceEqual(
                new[] { "closed", "cpi", "decision", "first", "jobs", "short", "strategy" }), "Seven rules");
            Assert(test.Rules.Where(rule => rule.Value).Select(rule => rule.Key).OrderBy(key => key)
                .SequenceEqual(new[] { "closed", "decision" }), "Only market holidays and FOMC decisions default to No Trade");
            Assert(!Directory.Exists(root), "Opening calendar drafts requires no local state or TAT connection");
            var plan = test.Plan(catalog, today);
            Assert(test.PeriodDays == 90 && plan.Count(day => day.Value) == 6 &&
                plan.Keys.All(day => day > today && day <= today.AddDays(90)), "Default 90-day calendar plan");
            test.PeriodDays = 365;
            Assert(test.Plan(catalog, today).Count(day => day.Value) == 17, "The 365-day window excludes late December 2027");
            Assert(catalog.On(collision).Count() == 2 && !test.IsBlocked(collision, catalog), "Two normal events on one date");
            test.Rules["first"] = true;
            Assert(test.IsBlocked(collision, catalog) && test.Plan(catalog, today)[collision], "A blackout rule wins");
            test.Overrides[collision] = false;
            Assert(!test.IsBlocked(collision, catalog) && !test.Plan(catalog, today)[collision], "A normal override wins");
            test.Overrides[manual] = true;
            test.Overrides[today] = true;
            Assert(!catalog.On(manual).Any() && test.IsBlocked(manual, catalog) &&
                test.Plan(catalog, today)[manual] && !test.Plan(catalog, today).ContainsKey(today),
                "Manual blackout is planned only for a future date");

            test.Scope = ScopeMode.Groups;
            test.GroupIds.UnionWith(new long[] { 0, 42 });
            test.TemplateIds.Add(Int64.MaxValue);
            test.Save();
            live.Scope = ScopeMode.Templates;
            live.PeriodDays = 30;
            live.TemplateIds.Add(99);
            live.Save();

            var reloaded = new CalendarDraft(root, false);
            Assert(reloaded.PeriodDays == 365 && reloaded.Scope == ScopeMode.Groups && reloaded.GroupIds.SetEquals(new long[] { 0, 42 }) &&
                reloaded.TemplateIds.SetEquals(new[] { Int64.MaxValue }), "Period and legacy selections persist");
            Assert(reloaded.Rules["first"] && reloaded.Overrides.Count == 3 && !reloaded.Overrides[collision] &&
                reloaded.IsBlocked(manual, catalog), "Rule edits and overrides persist");
            live = new CalendarDraft(root, true);
            Assert(live.PeriodDays == 30 && live.Scope == ScopeMode.Templates && live.GroupIds.Count == 0 &&
                live.TemplateIds.SetEquals(new long[] { 99 }) && !live.Rules["first"] && live.Overrides.Count == 0,
                "TEST and LIVE drafts are isolated");

            reloaded.RestoreDefaults(today);
            reloaded.Save();
            var reset = new CalendarDraft(root, false);
            Assert(reset.Scope == ScopeMode.Groups && reset.GroupIds.SetEquals(new long[] { 0, 42 }) &&
                reset.TemplateIds.Contains(Int64.MaxValue) && reset.Rules.Count == 7 &&
                !reset.Rules["first"] && reset.PeriodDays == 365 && reset.Overrides.Count == 1 && reset.Overrides[today],
                "Restoring defaults preserves the period, prior choices and overrides outside it");
            Block(() => test.CheckCurrent(), "Stale draft cannot advance from preview");
            Block(() => { using (test.HoldCurrent()) { } }, "Stale local plan cannot commit");
            using (reset.HoldCurrent())
            {
                var concurrent = new CalendarDraft(root, false);
                Block(() => concurrent.Save(), "Second window cannot save during application of a plan");
            }
            Block(() => test.Save(), "Stale draft cannot replace a newer draft");
            Assert(!test.Persistent, "An unsaved stale draft cannot authorize database writes");

            string path = Path.Combine(root, "TAT Calendar Manager", "Drafts", "test.txt");
            string valid = File.ReadAllText(path);
            foreach (var corrupt in new[]
            {
                valid.Replace("Groups", "1"), valid.Replace("0,42", "0,0"),
                valid.Replace("test 365", "test 0365"), valid.Replace("test 365", "test 0"),
                valid.Replace("test 365", "test 91"), valid.Replace("test 365", "test"),
                valid.Replace("Draft 2", "Draft 1"), valid.Replace("Draft 2", "Draft 3"),
                valid.Replace("first=0", "ghost=0"), valid.Replace("test", "live"),
                valid + "\n2027-02-29=1", valid + "\n2027-01-02=0\n2027-01-02=1"
            })
            {
                File.WriteAllText(path, corrupt);
                Block(() => new CalendarDraft(root, false), "Corrupt draft is rejected");
                Block(() => reset.Save(), "Corrupt draft cannot be overwritten");
                Assert(File.ReadAllText(path) == corrupt, "Corrupt draft is preserved");
            }
            Assert(!new CalendarDraft().Persistent, "In-memory calendar remains available");
            Block(() => new CalendarDraft().Save(), "In-memory calendar cannot write a draft");
        }
    }
}
