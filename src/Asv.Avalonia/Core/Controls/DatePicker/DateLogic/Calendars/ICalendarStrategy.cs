using System.Globalization;

namespace Asv.Avalonia;

/// <summary>Applies the calendar's date limits and conversion rules to text and date components.</summary>
internal interface ICalendarStrategy
{
    DateOnly MinimumDate { get; }

    /// <summary>Parses a complete pattern after the formatter supplies hidden components.</summary>
    bool TryParseExact(
        string text,
        string format,
        CultureInfo culture,
        DateTimeStyles styles,
        out DateOnly date
    );

    /// <summary>Creates a day from calendar components without normalizing an invalid year or era.</summary>
    bool TryCreateDate(int year, int month, int day, int era, out DateOnly date);
}
