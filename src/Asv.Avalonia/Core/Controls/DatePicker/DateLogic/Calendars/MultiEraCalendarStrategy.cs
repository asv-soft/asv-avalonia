using System.Globalization;

namespace Asv.Avalonia;

/// <summary>Rejects conversions that silently move a date into another era.</summary>
internal class MultiEraCalendarStrategy(Calendar calendar) : DefaultCalendarStrategy(calendar)
{
    /// <summary>
    /// Repeating the resolved year forces exact parsing to check it against the input,
    /// including formats with abbreviated era names. Standard one-letter formats
    /// cannot be extended with another field.
    /// </summary>
    public override bool TryParseExact(
        string text,
        string format,
        CultureInfo culture,
        DateTimeStyles styles,
        out DateOnly date
    )
    {
        if (!base.TryParseExact(text, format, culture, styles, out date))
        {
            return false;
        }

        if (
            format.Length > 1
            && !base.TryParseExact(
                text + " " + date.ToString("yyyy", culture),
                format + " yyyy",
                culture,
                styles,
                out _
            )
        )
        {
            date = default;
            return false;
        }

        return true;
    }

    protected override bool MatchesYear(DateTime resolved, int year, int era) =>
        base.MatchesYear(resolved, year, era)
        && (era == Calendar.CurrentEra || Calendar.GetEra(resolved) == era);
}
