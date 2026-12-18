using System.Globalization;

namespace Asv.Avalonia;

/// <summary>Resolves era boundaries independently of the calendar grids and input validation.</summary>
internal readonly struct CalendarEra(Calendar calendar, int era)
{
    public bool Contains(DateOnly day) => calendar.GetEra(day.ToDateTime(TimeOnly.MinValue)) == era;

    /// <summary>Trims a month or year containing the anchor date to its portion in this era.</summary>
    public CalendarPeriod Restrict(CalendarPeriod bounds)
    {
        var start = bounds.Start;
        var end = bounds.End;
        while (!Contains(start))
        {
            start = start.AddDays(1);
        }

        while (!Contains(end))
        {
            end = end.AddDays(-1);
        }

        return new CalendarPeriod(start, end);
    }
}
