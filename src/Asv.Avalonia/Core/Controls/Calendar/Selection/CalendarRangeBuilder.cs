using Avalonia.Controls;

namespace Asv.Avalonia;

internal sealed class CalendarRangeBuilder(CalendarContext context)
{
    internal CalendarPeriod GetPeriod(DateTime date) =>
        context.DetailMode == CalendarMode.Decade
            ? context.Strategy.GetYearPeriod(date)
            : context.Strategy.GetMonthPeriod(date);

    internal IEnumerable<DateTime> BuildDays(
        DateTime start,
        DateTime end,
        CalendarSelectionMode mode
    )
    {
        var days = EnumerateDays(start.Date, end.Date);
        return mode == CalendarSelectionMode.MultipleRange
            ? days.Where(context.IsAllowed)
            : days.TakeWhile(context.IsAllowed);
    }

    internal IEnumerable<DateTime> BuildPeriods(
        DateTime start,
        DateTime end,
        CalendarSelectionMode mode
    )
    {
        var first = GetPeriod(start);
        var last = GetPeriod(end);
        var forward = first.Start <= last.Start;
        var from = forward ? first.Start : first.End;
        var to = forward ? last.End : last.Start;
        if (mode == CalendarSelectionMode.MultipleRange)
        {
            return BuildDays(from, to, mode);
        }

        var period = first;
        while (context.IsEntirePeriodAvailable(period))
        {
            if (period.Contains(to))
            {
                return EnumerateDays(from, to);
            }

            period = GetPeriod(forward ? period.End.AddDays(1) : period.Start.AddDays(-1));
        }

        if (period == first)
        {
            return [];
        }

        return EnumerateDays(from, forward ? period.Start.AddDays(-1) : period.End.AddDays(1));
    }

    private static IEnumerable<DateTime> EnumerateDays(DateTime start, DateTime end)
    {
        var direction = start <= end ? 1 : -1;
        for (var date = start; ; date = date.AddDays(direction))
        {
            yield return date;
            if (date == end)
            {
                yield break;
            }
        }
    }
}
