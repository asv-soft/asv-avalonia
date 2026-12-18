using System.Globalization;

namespace Asv.Avalonia;

/// <summary>
/// Platform era data can start later than the declared minimum. Probe once per calendar
/// without keeping the calendar alive after its culture is released.
/// </summary>
internal sealed class JapaneseCalendarStrategy(JapaneseCalendar calendar)
    : MultiEraCalendarStrategy(calendar)
{
    private readonly Lazy<DateOnly> _minimumDate = new(() => FindFirstDateWithEra(calendar));

    public override DateOnly MinimumDate => _minimumDate.Value;

    private static DateOnly FindFirstDateWithEra(Calendar calendar)
    {
        var day = calendar.MinSupportedDateTime;
        while (true)
        {
            try
            {
                calendar.GetEra(day);
                return DateOnly.FromDateTime(day);
            }
            catch (ArgumentOutOfRangeException) when (day.Date < calendar.MaxSupportedDateTime.Date)
            {
                day = day.AddDays(1);
            }
        }
    }
}
