using System;
using System.Collections.Generic;
using System.Linq;

namespace TatCalendar
{
    internal sealed class ScheduleChanges
    {
        internal readonly IList<long> Add, Remove;

        internal ScheduleChanges(IEnumerable<long> add, IEnumerable<long> remove)
        {
            Add = add.ToList().AsReadOnly();
            Remove = remove.ToList().AsReadOnly();
        }
    }

    // One immutable-by-convention comparison for a single preview. The selected ID
    // set and dates come from this comparison, never from controls after consent.
    internal sealed class ChangeSet
    {
        internal readonly CalendarStore Source;
        internal readonly string Scope = "All active schedules", Block;
        internal readonly bool PreviouslyLimited, NeedsSchedule;
        internal readonly HashSet<long> Selected = new HashSet<long>();
        internal readonly SortedDictionary<DateTime, bool> Desired;
        internal readonly SortedDictionary<DateTime, ScheduleChanges> Changes = new SortedDictionary<DateTime, ScheduleChanges>();
        internal readonly Dictionary<long, Strategy> Assignments = new Dictionary<long, Strategy>();
        readonly Dictionary<DateTime, int> counts = new Dictionary<DateTime, int>();
        internal readonly bool HasStrategies;
        internal readonly HashSet<long> ChangedTemplates = new HashSet<long>();
        internal readonly List<Template> Included = new List<Template>();
        internal readonly int Preserved;
        internal readonly DateTime Day, End;

        internal bool InPeriod(DateTime date) { return CalendarDraft.InPeriod(date, Day, End); }

        internal ChangeSet(CalendarStore source, CalendarDraft draft, CalendarCatalog catalog, DateTime day)
        {
            Source = source;
            Day = day.Date;
            End = draft.PeriodEnd(Day);
            Desired = draft.Plan(catalog, Day);
            HasStrategies = draft.Strategies.Count != 0;
            if (HasStrategies) Scope = "By strategy";
            // Legacy choices are retained in the draft solely to warn during review.
            PreviouslyLimited = draft.Scope != ScopeMode.All;
            if (HasStrategies && source == null)
            {
                // Offline there is no verified schedule inventory. Preview every local
                // strategy plus the global fallback, including currently unassigned ones.
                foreach (var date in Desired.Keys.ToArray())
                    Desired[date] = Desired[date] || draft.Strategies.Any(s => draft.IsBlocked(date, catalog, s));
            }
            if (source == null)
            {
                Block = "Local plan only. Connect to TAT to compare and apply these dates.";
                return;
            }
            if (!draft.MatchesInstance(source.TargetDb))
            {
                Block = "This plan belongs to another instance. Reopen Calendar Manager and review the plan.";
                return;
            }

            foreach (var row in source.Rows)
            {
                Selected.Add(row.Id);
                Included.Add(row);
                if (source.OwnershipVerified) Preserved += row.Dates.Count(d => InPeriod(d) && !row.Owned.Contains(d));
            }

            var conflict = Included.FirstOrDefault(row => !String.IsNullOrEmpty(row.Conflict));
            if (Day != source.Day) Block = "The New York date changed. Reload from TAT.";
            else if (!String.IsNullOrEmpty(source.WriteBlockReason)) Block = source.WriteBlockReason;
            else if (source.Rows.Count == 0)
            {
                NeedsSchedule = true;
                Block = source.NoActiveSchedulesMessage;
            }
            else if (conflict != null)
                Block = "Schedule #" + conflict.Key + " cannot be updated. " + conflict.Conflict;

            if (Selected.Count != Included.Count)
            {
                Block = "Active trade schedule IDs are ambiguous.";
                return;
            }
            if (!draft.ValidStrategies())
            {
                Block = "Invalid strategy assignments. Review Manage strategies before saving.";
                return;
            }
            var rows = Included.ToDictionary(r => r.Id);
            foreach (var strategy in draft.Strategies)
                foreach (long id in strategy.Schedules.Keys)
                {
                    Template row;
                    if (!rows.TryGetValue(id, out row) || !strategy.Matches(source, row))
                    {
                        if (String.IsNullOrEmpty(Block))
                            Block = "Schedule #" + id + " changed or is missing. Review Trading Rules > Manage strategies.";
                        Assignments.Clear();
                        return;
                    }
                    Assignments.Add(id, strategy);
                }
            if (!source.OwnershipVerified || Included.Count == 0) return;
            // Keep the global plan independent from the aggregate displayed in the overview.
            var global = new SortedDictionary<DateTime, bool>(Desired);
            var plans = Assignments.Values.Distinct().ToDictionary(s => s, s => draft.Plan(catalog, Day, s));
            foreach (var date in Included.SelectMany(r => r.Owned).Where(InPeriod))
                if (!Desired.ContainsKey(date)) Desired.Add(date, false);
            foreach (var date in Desired.Keys.ToArray())
            {
                var add = new List<long>();
                var remove = new List<long>();
                int count = 0;
                foreach (var row in Included)
                {
                    Strategy strategy;
                    bool blocked;
                    var plan = Assignments.TryGetValue(row.Id, out strategy) ? plans[strategy] : global;
                    plan.TryGetValue(date, out blocked);
                    if (blocked) count++;
                    if (!String.IsNullOrEmpty(row.Conflict)) continue;
                    if (blocked && !row.Dates.Contains(date)) add.Add(row.Id);
                    if (!blocked && row.Owned.Contains(date)) remove.Add(row.Id);
                }
                counts.Add(date, count);
                Desired[date] = count > 0;
                if (add.Count + remove.Count == 0) continue;
                Changes.Add(date, new ScheduleChanges(add, remove));
                ChangedTemplates.UnionWith(add);
                ChangedTemplates.UnionWith(remove);
            }
        }

        internal int PlannedCount(DateTime day)
        {
            int value;
            return counts.TryGetValue(day, out value) ? value : -1;
        }

        internal string StrategyLabel(Template row)
        {
            Strategy strategy;
            return Assignments.TryGetValue(row.Id, out strategy) ? strategy.Name : CalendarDraft.Global;
        }

        internal bool CanApply { get { return Source != null && String.IsNullOrEmpty(Block) && Changes.Count > 0; } }
        internal bool IsAddition(DateTime date)
        {
            ScheduleChanges change;
            return CanApply && Changes.TryGetValue(date, out change) && change.Add.Count > 0;
        }

        internal static string Describe(Template row)
        {
            return (String.IsNullOrWhiteSpace(row.Name) ? "Schedule" : row.Name) + " #" + row.Id +
                "    ·    " + (String.IsNullOrWhiteSpace(row.GroupName) ? "Group" : row.GroupName) + " #" + row.GroupId;
        }
    }
}
