using System.Globalization;

namespace Asv.Avalonia;

/// <summary>
/// Keeps the full month for weekday alignment and the portion in the displayed era for selection.
/// Navigation follows calendar years, which may contain different sets of months.
/// </summary>
internal readonly struct CalendarMonth
{
    private readonly CalendarEra _era;

    public CalendarMonth(DateOnly date, Calendar calendar, DateParts parts)
    {
        Full = CalendarPeriod.FullMonth(date, calendar);
        _era = new CalendarEra(calendar, calendar.GetEra(date.ToDateTime(TimeOnly.MinValue)));

        if (parts == DateParts.DayYear)
        {
            var year = CalendarPeriod.Year(date, calendar);
            Previous = FindAdjacentYear(year, date, calendar, forward: false);
            Next = FindAdjacentYear(year, date, calendar, forward: true);
        }
        else if (parts.HasFlag(DateParts.Month))
        {
            var period = _era.Restrict(Full);
            Previous = period.Previous(calendar);
            Next = period.Next(calendar);
            if (!parts.HasFlag(DateParts.Year))
            {
                var year = CalendarPeriod.Year(date, calendar);
                Previous = year.Contains(Previous) ? Previous : null;
                Next = year.Contains(Next) ? Next : null;
            }
        }
    }

    public CalendarPeriod Full { get; }
    public DateOnly? Previous { get; }
    public DateOnly? Next { get; }

    /// <summary>Adjacent days remain selectable within the displayed era.</summary>
    public bool Allows(DateOnly day) => _era.Contains(day);

    /// <summary>Finds the fixed month by its calendar number, including in a partial year.</summary>
    public static CalendarPeriod? FindInYear(
        CalendarPeriod year,
        DateOnly source,
        Calendar calendar
    )
    {
        if (!DatePickerValidator.IsSupported(source, calendar))
        {
            return null;
        }

        var number = calendar.GetMonth(source.ToDateTime(TimeOnly.MinValue));
        foreach (var month in year.Months(calendar))
        {
            if (calendar.GetMonth(month.Start.ToDateTime(TimeOnly.MinValue)) == number)
            {
                return month;
            }
        }

        return null;
    }

    private static DateOnly? FindAdjacentYear(
        CalendarPeriod year,
        DateOnly source,
        Calendar calendar,
        bool forward
    )
    {
        while ((forward ? year.Next(calendar) : year.Previous(calendar)) is { } date)
        {
            year = CalendarPeriod.Year(date, calendar);
            if (FindInYear(year, source, calendar) is { } month)
            {
                return month.Start;
            }
        }

        return null;
    }
}
