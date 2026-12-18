using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;

namespace TatCalendar
{
    internal sealed class Template
    {
        internal readonly long Id, GroupId;
        internal readonly string Name, GroupName, Conflict;
        internal string Key { get { return Id.ToString(CultureInfo.InvariantCulture); } }
        internal readonly string Value, Fingerprint;
        internal readonly ReadOnlyCollection<DateTime> Dates;
        internal readonly HashSet<DateTime> Owned = new HashSet<DateTime>();

        internal Template(long id, long group, string name, string groupName, string raw,
            string fingerprint, string conflict)
        {
            Id = id;
            GroupId = group;
            Name = name;
            GroupName = groupName;
            Value = raw;
            Fingerprint = fingerprint;
            Conflict = conflict;
            try { Dates = Parse(raw).AsReadOnly(); }
            catch (InvalidDataException ex)
            {
                Dates = new List<DateTime>().AsReadOnly();
                Conflict = (conflict + " " + ex.Message).Trim();
            }
        }

        internal static List<DateTime> Parse(string raw)
        {
            var days = new List<DateTime>();
            if (!String.IsNullOrEmpty(raw))
                foreach (var item in raw.Split(','))
                {
                    DateTime date;
                    Target.Require(DateTime.TryParseExact(item, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out date) && item.Length == 10 && !days.Contains(date),
                        "Invalid date format or duplicate date.");
                    days.Add(date);
                }
            return days;
        }

        static string Format(IEnumerable<DateTime> dates)
        {
            return String.Join(",", dates.Select(d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
        }

        internal Template Change(IEnumerable<DateTime> add, ISet<DateTime> remove)
        {
            var keep = Dates.Where(d => !remove.Contains(d) || !Owned.Contains(d)).ToList();
            var extra = add.Except(Dates).OrderBy(d => d).ToList();
            var after = new Template(Id, GroupId, Name, GroupName, extra.Count > 0 || keep.Count != Dates.Count
                ? Format(keep.Concat(extra)) : Value, Fingerprint, Conflict);
            after.Owned.UnionWith(Owned.Except(remove).Concat(extra));
            return after;
        }

        internal string Record()
        {
            return Key + "|" + Format(Owned.OrderBy(d => d));
        }
    }

    // Only the trade and task columns are established by the original fixtures.
    // Optional name columns are a closed list. Never treat a label as an identifier.
    internal sealed class Inventory
    {
        internal const string ActiveTrade = "IsActive=1 AND ScheduleType COLLATE BINARY='Trade'";
        internal readonly List<Template> Rows = new List<Template>();
        internal readonly Dictionary<long, string> Groups = new Dictionary<long, string>();
        internal bool HasTradeSchedules;
        internal string WriteBlockReason = "";

        static HashSet<string> Columns(Sqlite db, string table)
        {
            return new HashSet<string>(db.Exec("PRAGMA table_info(" + table + ")").Select(r => r[1]),
                StringComparer.OrdinalIgnoreCase);
        }

        static string Label(HashSet<string> columns, params string[] aliases)
        {
            string alias = aliases.FirstOrDefault(columns.Contains);
            return alias == null ? "NULL" : "CASE WHEN typeof(" + alias + ")='text' THEN " + alias + " END";
        }

        static long Number(string id) { return Int64.Parse(id, CultureInfo.InvariantCulture); }

        void ReadGroups(Sqlite db, string table)
        {
            if (table != null)
            {
                var columns = Columns(db, table);
                if (columns.Contains("ScheduleGroupID"))
                {
                    string name = Label(columns, "ScheduleGroupName", "GroupName", "Name");
                    foreach (var group in db.Exec("SELECT ScheduleGroupID,typeof(ScheduleGroupID)," + name +
                        " FROM " + table + " ORDER BY ScheduleGroupID"))
                    {
                        if (group[1] != "integer" || Groups.ContainsKey(Number(group[0])))
                        {
                            WriteBlockReason = "Schedule group identifiers are missing or ambiguous.";
                            continue;
                        }
                        Groups.Add(Number(group[0]), group[2] ?? "");
                    }
                }
            }

            // Even a group with only inactive or system rows may be available.
            foreach (var group in db.Exec(@"SELECT DISTINCT ScheduleGroupID FROM ScheduleMaster
                WHERE typeof(ScheduleGroupID)='integer' ORDER BY ScheduleGroupID"))
            {
                long id = Number(group[0]);
                if (!Groups.ContainsKey(id)) Groups.Add(id, "");
            }
        }

        // Groups and daily tasks can exist before the first trade schedule.
        // Match the exact trade type used by the writer, including inactive rows.
        void ReadScheduleState(Sqlite db)
        {
            foreach (var state in db.Exec(@"SELECT DISTINCT ScheduleType COLLATE BINARY, typeof(ScheduleType),
                IsActive, typeof(IsActive) FROM ScheduleMaster"))
            {
                string type = state[0];
                if (state[1] == "text" && !String.IsNullOrWhiteSpace(type) &&
                    !String.Equals(type.Trim(), "Trade", StringComparison.OrdinalIgnoreCase)) continue;
                if (state[1] != "text" || type != "Trade")
                {
                    WriteBlockReason = "Inventory incomplete. A schedule type is missing or invalid.";
                    continue;
                }
                HasTradeSchedules = true;
                if (state[3] != "integer" || (state[2] != "0" && state[2] != "1"))
                    WriteBlockReason = "Inventory incomplete. A trade schedule has an invalid active status.";
            }
        }

        void ReadTemplates(Sqlite db, HashSet<string> columns)
        {
            string name = Label(columns, "ScheduleName", "ScheduleMasterName", "Name");
            var ids = new HashSet<long>();
            foreach (var data in db.TemplateRows(@"SELECT ScheduleMasterID,ScheduleGroupID,TradeBlackoutDates,
                TradeExactDates,typeof(ScheduleMasterID),typeof(ScheduleGroupID),typeof(TradeBlackoutDates),
                typeof(TradeExactDates),typeof(IsActive),typeof(ScheduleType)," + name + @", *
                FROM ScheduleMaster WHERE " + ActiveTrade + " ORDER BY ScheduleMasterID", 11))
            {
                if (data[4] != "integer" || data[5] != "integer")
                {
                    WriteBlockReason = "Inventory incomplete. An active trade schedule has an invalid schedule or group ID.";
                    continue;
                }
                long id = Number(data[0]), group = Number(data[1]);
                if (!ids.Add(id))
                    WriteBlockReason = "Active trade schedule IDs are ambiguous.";
                string conflict = "";
                if ((data[6] != "text" && data[6] != "null") || (data[7] != "text" && data[7] != "null") ||
                    data[8] != "integer" || data[9] != "text")
                    conflict = "Unsupported trade schedule format.";
                else if (!String.IsNullOrEmpty(data[3]))
                    conflict = "TradeExactDates is configured.";
                Rows.Add(new Template(id, group, data[10] ?? "", Groups[group], data[2], data[11], conflict));
            }
        }

        static string CheckWriteSchema(Sqlite db, HashSet<string> tables)
        {
            if (!tables.Contains("Settings") || !tables.Contains("ScheduleTask") ||
                !Columns(db, "ScheduleTask").IsSupersetOf(new[] { "ScheduleType", "WindowStartTime", "WindowEndTime", "Status" }))
                return "Unsupported TAT database schema. Writing is disabled.";
            if (db.Exec("SELECT 1 FROM sqlite_master WHERE type='trigger' AND lower(tbl_name)='schedulemaster'").Count != 0)
                return "Unexpected triggers on ScheduleMaster. Writing is disabled.";
            return "";
        }

        internal static Inventory Read(Sqlite db)
        {
            var tables = new HashSet<string>(db.Exec(@"SELECT name FROM sqlite_master WHERE type='table'
                AND upper(sql) NOT LIKE 'CREATE VIRTUAL%'").Select(r => r[0]), StringComparer.OrdinalIgnoreCase);
            Target.Require(tables.Contains("ScheduleMaster"), "Unsupported TAT database. ScheduleMaster is missing.");
            var columns = Columns(db, "ScheduleMaster");
            Target.Require(columns.IsSupersetOf(new[] { "ScheduleMasterID", "ScheduleGroupID", "IsActive",
                "ScheduleType", "TradeBlackoutDates", "TradeExactDates" }), "Unsupported ScheduleMaster schema.");

            var result = new Inventory();
            result.WriteBlockReason = CheckWriteSchema(db, tables);
            result.ReadGroups(db, new[] { "ScheduleGroup", "ScheduleGroups" }.FirstOrDefault(tables.Contains));
            result.ReadScheduleState(db);
            result.ReadTemplates(db, columns);
            return result;
        }
    }
}
