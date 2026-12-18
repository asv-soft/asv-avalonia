using System.Globalization;

namespace Asv.Avalonia;

/// <summary>
/// A conversion can succeed before the first supported era. Check the resulting
/// day against the strategy's minimum before reading or formatting its year.
/// </summary>
internal class DefaultCalendarStrategy(Calendar calendar) : ICalendarStrategy
{
    protected Calendar Calendar { get; } = calendar;

    public virtual DateOnly MinimumDate => DateOnly.FromDateTime(Calendar.MinSupportedDateTime);

    public virtual bool TryParseExact(
        string text,
        string format,
        CultureInfo culture,
        DateTimeStyles styles,
        out DateOnly date
    )
    {
        if (DateOnly.TryParseExact(text, format, culture, styles, out date) && date >= MinimumDate)
        {
            return true;
        }

        date = default;
        return false;
    }

    public bool TryCreateDate(int year, int month, int day, int era, out DateOnly date)
    {
        date = default;
        try
        {
            var resolved = Calendar.ToDateTime(year, month, day, 0, 0, 0, 0, era);
            var candidate = DateOnly.FromDateTime(resolved);
            if (candidate < MinimumDate || !MatchesYear(resolved, year, era))
            {
                return false;
            }

            date = candidate;
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    protected virtual bool MatchesYear(DateTime resolved, int year, int era) =>
        Calendar.GetYear(resolved) == year;
}
