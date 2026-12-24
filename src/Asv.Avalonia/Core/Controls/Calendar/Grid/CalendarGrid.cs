namespace Asv.Avalonia;

internal static class CalendarGrid
{
    internal static IEnumerable<CalendarDayCell> BuildDays(
        CalendarStrategy calendar,
        DateTime displayDate,
        DayOfWeek firstDayOfWeek,
        bool showAdjacentDays
    )
    {
        var month = calendar.GetMonthPeriod(displayDate);
        var offset = ((int)month.Start.DayOfWeek - (int)firstDayOfWeek + 7) % 7;
        var weeks = (offset + month.DaysCount + 6) / 7;
        var min = (calendar.SupportedRange.Start - month.Start).Days;
        var max = (calendar.SupportedRange.End - month.Start).Days;
        for (var i = 0; i < weeks * 7; i++)
        {
            var delta = i - offset;
            var adjacent = delta < 0 || delta >= month.DaysCount;
            var visible = (!adjacent || showAdjacentDays) && delta >= min && delta <= max;
            yield return new CalendarDayCell(visible ? month.Start.AddDays(delta) : null, adjacent);
        }
    }

    internal static IEnumerable<CalendarPeriodCell> BuildMonths(
        CalendarStrategy calendar,
        DateTime displayDate
    )
    {
        var year = calendar.GetYearPeriod(displayDate);
        var count = calendar.GetMonthsInYear(displayDate);
        var firstMonth = calendar.GetMonth(year.Start);
        for (var month = 1; month <= count; month++)
        {
            var date = calendar.AddMonths(year.Start, month - firstMonth);
            if (date is not { } day || !year.Contains(day))
            {
                yield return CalendarPeriodCell.Empty;
                continue;
            }

            var label = calendar.Culture.TextInfo.ToTitleCase(calendar.FormatDate(day, "MMM"));
            yield return new CalendarPeriodCell(calendar.GetMonthPeriod(day), label, false);
        }
    }

    internal static IEnumerable<CalendarPeriodCell> BuildYears(
        CalendarStrategy calendar,
        DateTime displayDate
    )
    {
        var year = calendar.GetYear(displayDate);
        var decade = year / 10 * 10;
        for (var i = -1; i <= 10; i++)
        {
            if (calendar.AddYears(displayDate, decade + i - year) is not { } day)
            {
                yield return CalendarPeriodCell.Empty;
                continue;
            }

            var period = calendar.GetYearPeriod(day);
            yield return new CalendarPeriodCell(
                period,
                calendar.GetYearLabel(period),
                i is -1 or 10
            );
        }
    }
}
