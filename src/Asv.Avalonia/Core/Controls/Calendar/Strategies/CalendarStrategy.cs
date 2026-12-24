using System.Globalization;

namespace Asv.Avalonia;

internal class CalendarStrategy
{
    protected CalendarStrategy(CultureInfo culture)
    {
        Culture = culture;
        SystemCalendar = culture.DateTimeFormat.Calendar;
        SupportedRange = new CalendarPeriod(
            SystemCalendar.MinSupportedDateTime.Date,
            SystemCalendar.MaxSupportedDateTime.Date
        );
    }

    internal static CalendarStrategy Create(CultureInfo culture) =>
        culture.DateTimeFormat.Calendar is JapaneseCalendar
            ? new JapaneseCalendarStrategy(culture)
            : new CalendarStrategy(culture);

    internal CultureInfo Culture { get; }
    protected System.Globalization.Calendar SystemCalendar { get; }
    internal bool IsCurrent => ReferenceEquals(SystemCalendar, Culture.DateTimeFormat.Calendar);
    internal CalendarPeriod SupportedRange { get; }

    internal int GetDay(DateTime date) => SystemCalendar.GetDayOfMonth(date);

    internal int GetMonth(DateTime date) => SystemCalendar.GetMonth(date);

    internal virtual int GetYear(DateTime date) => SystemCalendar.GetYear(date);

    internal virtual int GetMonthsInYear(DateTime date) =>
        SystemCalendar.GetMonthsInYear(GetYear(date), SystemCalendar.GetEra(date));

    protected virtual int GetDaysInMonth(DateTime date) =>
        SystemCalendar.GetDaysInMonth(GetYear(date), GetMonth(date), SystemCalendar.GetEra(date));

    protected virtual int GetDaysInYear(DateTime date) =>
        SystemCalendar.GetDaysInYear(GetYear(date), SystemCalendar.GetEra(date));

    internal CalendarPeriod GetMonthPeriod(DateTime date) =>
        GetPeriod(date.Date, GetDay(date), GetDaysInMonth(date));

    internal CalendarPeriod GetYearPeriod(DateTime date) =>
        GetPeriod(date.Date, SystemCalendar.GetDayOfYear(date), GetDaysInYear(date));

    private CalendarPeriod GetPeriod(DateTime date, int day, int length) =>
        new(
            date.AddDays(-Math.Min(day - 1, (date - SupportedRange.Start).Days)),
            date.AddDays(Math.Min(length - day, (SupportedRange.End - date).Days))
        );

    internal DateTime? AddMonths(DateTime date, int months)
    {
        try
        {
            return SystemCalendar.AddMonths(date, months);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    internal DateTime? AddYears(DateTime date, int years)
    {
        try
        {
            return SystemCalendar.AddYears(date, years);
        }
        catch (ArgumentException)
        {
            // The first or last supported year can be incomplete.
            var edge = years < 0 ? SupportedRange.Start : SupportedRange.End;
            return GetYear(edge) == GetYear(date) + years ? edge : null;
        }
    }

    internal DateTime WithDay(DateTime date, int day)
    {
        var month = GetMonthPeriod(date);
        var offset = Math.Clamp(day - GetDay(month.Start), 0, month.DaysCount - 1);
        return month.Start.AddDays(offset);
    }

    internal DateTime WithYear(DateTime date, DateTime year) =>
        AddYears(date, GetYear(year) - GetYear(date)) ?? year;

    internal string GetYearLabel(DateTime date) => GetYearLabel(new CalendarPeriod(date, date));

    internal virtual string GetYearLabel(CalendarPeriod period) =>
        GetYear(period.Start).ToString(Culture);

    internal string FormatDate(DateTime date, string format)
    {
        try
        {
            return date.ToString(format, Culture);
        }
        catch (ArgumentException)
        {
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
    }
}
