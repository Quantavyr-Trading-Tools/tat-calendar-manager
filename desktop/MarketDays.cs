using System;
using System.Collections.Generic;

namespace TatCalendar
{
    // Standard US options regular sessions. No overnight sessions or ad hoc closures.
    internal static class MarketDays
    {
        static DateTime Weekday(int year, int month, DayOfWeek weekday, int n)
        {
            var first = new DateTime(year, month, 1);
            return first.AddDays(((int)weekday - (int)first.DayOfWeek + 7) % 7 + (n - 1) * 7);
        }

        static DateTime Observed(DateTime date)
        {
            return date.AddDays(date.DayOfWeek == DayOfWeek.Saturday ? -1 : date.DayOfWeek == DayOfWeek.Sunday ? 1 : 0);
        }

        static DateTime GoodFriday(int year)
        {
            // Gregorian computus.
            int a = year % 19, b = year / 100, c = year % 100;
            int h = (19 * a + b - b / 4 - (b - (b + 8) / 25 + 1) / 3 + 15) % 30;
            int l = (32 + 2 * (b % 4) + 2 * (c / 4) - h - c % 4) % 7;
            int value = h + l - 7 * ((a + 11 * h + 22 * l) / 451) + 114;
            return new DateTime(year, value / 31, value % 31 + 1).AddDays(-2);
        }

        internal static SortedDictionary<DateTime, string> Year(int year)
        {
            var dates = new SortedDictionary<DateTime, string>();
            var jan = new DateTime(year, 1, 1);
            if (jan.DayOfWeek != DayOfWeek.Saturday) dates.Add(Observed(jan), "closed");
            dates.Add(Weekday(year, 1, DayOfWeek.Monday, 3), "closed");
            dates.Add(Weekday(year, 2, DayOfWeek.Monday, 3), "closed");
            dates.Add(GoodFriday(year), "closed");
            dates.Add(Weekday(year, 6, DayOfWeek.Monday, 1).AddDays(-7), "closed");
            dates.Add(Observed(new DateTime(year, 6, 19)), "closed");
            dates.Add(Observed(new DateTime(year, 7, 4)), "closed");
            dates.Add(Weekday(year, 9, DayOfWeek.Monday, 1), "closed");
            var thanksgiving = Weekday(year, 11, DayOfWeek.Thursday, 4);
            dates.Add(thanksgiving, "closed");
            dates.Add(thanksgiving.AddDays(1), "short");
            dates.Add(Observed(new DateTime(year, 12, 25)), "closed");
            foreach (var eve in new[] { new DateTime(year, 7, 3), new DateTime(year, 12, 24) })
                if ((int)eve.DayOfWeek >= 1 && (int)eve.DayOfWeek <= 4) dates.Add(eve, "short");
            return dates;
        }
    }
}
