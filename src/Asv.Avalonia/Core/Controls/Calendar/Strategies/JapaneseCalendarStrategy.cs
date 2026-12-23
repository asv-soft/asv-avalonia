using System.Globalization;

namespace Asv.Avalonia;

internal sealed class JapaneseCalendarStrategy(CultureInfo culture) : CalendarStrategy(culture)
{
    internal override int GetYear(DateTime date) => date.Year;

    protected override int GetDaysInMonth(DateTime date) =>
        DateTime.DaysInMonth(date.Year, date.Month);

    protected override int GetDaysInYear(DateTime date) =>
        DateTime.IsLeapYear(date.Year) ? 366 : 365;

    internal override int GetMonthsInYear(DateTime date) => 12;

    internal override string GetYearLabel(CalendarPeriod period)
    {
        try
        {
            var text = period.Start.ToString("gg y", Culture);
            return SystemCalendar.GetEra(period.Start) == SystemCalendar.GetEra(period.End)
                ? text
                : $"{text} / {period.End.ToString("gg y", Culture)}";
        }
        catch (ArgumentException)
        {
            // Some ICU versions start the first era after MinSupportedDateTime.
            return period.Start.Year.ToString(Culture);
        }
    }
}
