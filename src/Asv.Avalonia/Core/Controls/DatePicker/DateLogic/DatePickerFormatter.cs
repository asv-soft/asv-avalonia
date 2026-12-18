using System.Globalization;
using System.Text.RegularExpressions;

namespace Asv.Avalonia;

/// <summary>Formats and parses calendar dates independently of the picker template.</summary>
internal static partial class DatePickerFormatter
{
    /// <summary>Compares calendar days without adding to a date at the edge of the supported range.</summary>
    public static string? GetRelativeLabel(DateOnly date, DateOnly today, CultureInfo? culture)
    {
        var key = (date.DayNumber - today.DayNumber) switch
        {
            -1 => nameof(RS.DatePicker_Yesterday),
            0 => nameof(RS.DatePicker_Today),
            1 => nameof(RS.DatePicker_Tomorrow),
            _ => null,
        };
        return key is null ? null : RS.ResourceManager.GetString(key, culture ?? RS.Culture);
    }

    /// <summary>Uses the culture's short date order and separator for partial dates.</summary>
    public static string GetDefaultFormat(DateParts parts, CultureInfo culture)
    {
        if (parts == DateParts.All)
        {
            return "d";
        }

        var pattern = culture.DateTimeFormat.ShortDatePattern;
        (DateParts Part, string Format)[] fields =
        [
            (DateParts.Day, "dd"),
            (DateParts.Month, "MM"),
            (DateParts.Year, "yyyy"),
        ];
        return string.Join(
            "/",
            fields
                .Where(field => parts.HasFlag(field.Part))
                .OrderBy(field => pattern.IndexOf(field.Format[0]))
                .Select(field => field.Format)
        );
    }

    /// <summary>
    /// Completes partial patterns before parsing so that leap days and weekday names
    /// are checked against the model's date instead of the system year and January.
    /// In calendars with multiple eras, an omitted era also comes from the source date.
    /// An edit pattern must supply every editable component.
    /// </summary>
    public static bool TryParse(
        string text,
        string format,
        CultureInfo culture,
        DateParts parts,
        DateOnly source,
        out DateOnly date
    )
    {
        var calendar = culture.DateTimeFormat.Calendar;
        var multipleEras = calendar.Eras.Length > 1;
        format = format switch
        {
            "d" when multipleEras => culture.DateTimeFormat.ShortDatePattern,
            "D" when multipleEras => culture.DateTimeFormat.LongDatePattern,
            "m" or "M" => culture.DateTimeFormat.MonthDayPattern,
            "y" or "Y" => culture.DateTimeFormat.YearMonthPattern,
            _ => format,
        };

        if (format.Length > 1)
        {
            var missing = DateParts.All;
            var missingEra = multipleEras;
            foreach (Match token in DateTokens().Matches(format))
            {
                if (token.Value[0] == 'g')
                {
                    missingEra = false;
                }

                missing &= token.Value[0] switch
                {
                    'd' when token.Length <= 2 => ~DateParts.Day,
                    'M' => ~DateParts.Month,
                    'y' => ~DateParts.Year,
                    _ => DateParts.All,
                };
            }

            if ((missing & parts) != 0)
            {
                date = default;
                return false;
            }

            if (missing != DateParts.None)
            {
                if (!DatePickerValidator.IsSupported(source, calendar))
                {
                    date = default;
                    return false;
                }

                var suffix = GetDefaultFormat(missing, culture);
                text += " " + source.ToString(suffix, culture);
                format += " " + suffix;
            }

            if (missingEra && DatePickerValidator.IsSupported(source, calendar))
            {
                text += " " + source.ToString("gg", culture);
                format += " gg";
            }
        }

        var styles = string.IsNullOrWhiteSpace(culture.DateTimeFormat.DateSeparator)
            ? DateTimeStyles.AllowLeadingWhite | DateTimeStyles.AllowTrailingWhite
            : DateTimeStyles.AllowWhiteSpaces;
        return calendar.GetStrategy().TryParseExact(text, format, culture, styles, out date);
    }

    /// <summary>Consumes quoted literals and escape sequences before matching date tokens.</summary>
    [GeneratedRegex("""'[^']*'|"[^"]*"|\\.|d+|M+|y+|g+""")]
    private static partial Regex DateTokens();
}
