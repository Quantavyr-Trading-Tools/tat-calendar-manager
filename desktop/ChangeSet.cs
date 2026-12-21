using System;
using System.Collections.Generic;
using System.Linq;

namespace TatCalendar
{
    // One immutable-by-convention comparison for a single preview. The selected ID
    // set and dates come from this comparison, never from controls after consent.
    internal sealed class ChangeSet
    {
        internal readonly CalendarStore Source;
        internal readonly string Scope = "All active schedules", Block;
        internal readonly bool PreviouslyLimited, NeedsSchedule;
        internal readonly HashSet<long> Selected = new HashSet<long>();
        internal readonly SortedDictionary<DateTime, bool> Desired, Changes = new SortedDictionary<DateTime, bool>();
        internal readonly Dictionary<DateTime, long[]> Affected = new Dictionary<DateTime, long[]>();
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
            // Legacy choices are retained in the draft solely to warn during review.
            PreviouslyLimited = draft.Scope != ScopeMode.All;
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

            if (!source.OwnershipVerified) return;
            // Include removals of owned custom dates even without a catalog entry.
            foreach (var date in Included.SelectMany(r => r.Owned).Where(InPeriod))
                if (!Desired.ContainsKey(date)) Desired.Add(date, false);
            foreach (var entry in Desired)
            {
                var ids = Included.Where(r => String.IsNullOrEmpty(r.Conflict) &&
                    (entry.Value ? !r.Dates.Contains(entry.Key) : r.Owned.Contains(entry.Key))).Select(r => r.Id).ToArray();
                if (ids.Length == 0) continue;
                Affected.Add(entry.Key, ids);
                Changes.Add(entry.Key, entry.Value);
                ChangedTemplates.UnionWith(ids);
            }
        }

        internal bool CanApply { get { return Source != null && String.IsNullOrEmpty(Block) && Changes.Count > 0; } }
        internal bool IsAddition(DateTime date)
        {
            bool add;
            return CanApply && Changes.TryGetValue(date, out add) && add;
        }

        internal static string Describe(Template row)
        {
            return (String.IsNullOrWhiteSpace(row.Name) ? "Schedule" : row.Name) + " #" + row.Id +
                "    ·    " + (String.IsNullOrWhiteSpace(row.GroupName) ? "Group" : row.GroupName) + " #" + row.GroupId;
        }
    }
}
