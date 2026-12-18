using System.Globalization;

namespace Asv.Avalonia;

/// <summary>
/// Inclusive bounds of a visible calendar period. A year may start or end partway
/// through a month at an era transition or a calendar's supported boundary.
/// </summary>
internal readonly struct CalendarPeriod(DateOnly start, DateOnly end)
{
    public DateOnly Start { get; } = start;
    public DateOnly End { get; } = end;

    public bool Contains(DateOnly? date) => date >= Start && date <= End;

    public DateOnly? Previous(Calendar calendar) =>
        Start > calendar.GetMinimumDate() ? Start.AddDays(-1) : null;

    public DateOnly? Next(Calendar calendar) =>
        End < DateOnly.FromDateTime(calendar.MaxSupportedDateTime) ? End.AddDays(1) : null;

    /// <summary>Moves by actual grid cells, including partial months and years at era boundaries.</summary>
    public CalendarPeriod? Move(int step, bool years, Calendar calendar)
    {
        var period = this;
        for (var i = 0; i < Math.Abs(step); i++)
        {
            var adjacent = step < 0 ? period.Previous(calendar) : period.Next(calendar);
            if (adjacent is not { } date)
            {
                return null;
            }

            if (years)
            {
                period = Year(date, calendar);
            }
            else
            {
                var era = new CalendarEra(
                    calendar,
                    calendar.GetEra(date.ToDateTime(TimeOnly.MinValue))
                );
                period = era.Restrict(FullMonth(date, calendar));
            }
        }

        return period;
    }

    public static CalendarPeriod FullMonth(DateOnly date, Calendar calendar)
    {
        var value = date.ToDateTime(TimeOnly.MinValue);
        var first = date.DayNumber + 1 - calendar.GetDayOfMonth(value);
        var count = calendar.GetDaysInMonth(
            calendar.GetYear(value),
            calendar.GetMonth(value),
            calendar.GetEra(value)
        );
        return Clamp(first, first + count - 1, calendar);
    }

    private static CalendarPeriod Clamp(int first, int last, Calendar calendar) =>
        new(
            DateOnly.FromDayNumber(Math.Max(first, calendar.GetMinimumDate().DayNumber)),
            DateOnly.FromDayNumber(
                Math.Min(last, DateOnly.FromDateTime(calendar.MaxSupportedDateTime).DayNumber)
            )
        );

    /// <summary>Groups years by their number within an era. A new era starts a new page.</summary>
    public static List<CalendarPeriod> Decade(DateOnly date, Calendar calendar)
    {
        var value = date.ToDateTime(TimeOnly.MinValue);
        var era = calendar.GetEra(value);
        var decade = calendar.GetYear(value) / 10;
        var years = new List<CalendarPeriod>(10) { Year(date, calendar) };
        while (years[0].Previous(calendar) is { } previous && OnPage(previous))
        {
            years.Insert(0, Year(previous, calendar));
        }

        while (years[^1].Next(calendar) is { } next && OnPage(next))
        {
            years.Add(Year(next, calendar));
        }

        return years;

        bool OnPage(DateOnly day)
        {
            var time = day.ToDateTime(TimeOnly.MinValue);
            return calendar.GetEra(time) == era && calendar.GetYear(time) / 10 == decade;
        }
    }

    public static CalendarPeriod Year(DateOnly date, Calendar calendar)
    {
        var value = date.ToDateTime(TimeOnly.MinValue);
        var year = calendar.GetYear(value);
        var era = calendar.GetEra(value);
        var first = date.DayNumber + 1 - calendar.GetDayOfYear(value);
        var last = first + calendar.GetDaysInYear(year, era) - 1;
        return new CalendarEra(calendar, era).Restrict(Clamp(first, last, calendar));
    }

    /// <summary>Enumerates the actual months, including leap months and partial months.</summary>
    public IEnumerable<CalendarPeriod> Months(Calendar calendar)
    {
        var start = Start;
        while (true)
        {
            var last = FullMonth(start, calendar).End;
            var end = last < End ? last : End;
            yield return new CalendarPeriod(start, end);
            if (end == End)
            {
                yield break;
            }

            start = end.AddDays(1);
        }
    }
}
