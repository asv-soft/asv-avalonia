using System.Globalization;
using System.Runtime.CompilerServices;

namespace Asv.Avalonia;

internal static class CalendarExtensions
{
    private static readonly ConditionalWeakTable<Calendar, ICalendarStrategy> Strategies = new();

    /// <summary>Inspect the era list once per calendar, including when rendering many day cells.</summary>
    public static ICalendarStrategy GetStrategy(this Calendar calendar) =>
        Strategies.GetValue(
            calendar,
            static key =>
                key switch
                {
                    JapaneseCalendar japanese => new JapaneseCalendarStrategy(japanese),
                    _ when key.Eras.Length > 1 => new MultiEraCalendarStrategy(key),
                    _ => new DefaultCalendarStrategy(key),
                }
        );

    /// <summary>Returns the first day for which the calendar can supply all date components.</summary>
    public static DateOnly GetMinimumDate(this Calendar calendar) =>
        calendar.GetStrategy().MinimumDate;
}
