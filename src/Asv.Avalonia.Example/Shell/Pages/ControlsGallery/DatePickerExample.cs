using System.Globalization;

namespace Asv.Avalonia.Example;

internal sealed class DatePickerExample(
    string title,
    string description,
    string? day,
    string? month,
    string? year
)
{
    /// <summary>Single-digit components make padding visible in each date format.</summary>
    public static DateTime SampleDate { get; } = new(2004, 4, 5, 15, 30, 0);

    public static DatePickerExample Numeric =>
        new(RS.DateFormats_Numeric, RS.DateFormats_Numeric_Description, "dd", "MM", "yy");
    public static DatePickerExample Abbreviated =>
        new(
            RS.DateFormats_Abbreviated,
            RS.DateFormats_Abbreviated_Description,
            "%d",
            "MMM",
            "yyyy"
        );

    public static IReadOnlyList<DatePickerExample> FullDates =>
        [
            Numeric,
            new(RS.DateFormats_Unpadded, RS.DateFormats_Unpadded_Description, "%d", "%M", "%y"),
            Abbreviated,
            new(RS.DateFormats_Full, RS.DateFormats_Full_Description, "%d", "MMMM", "yyyy"),
        ];

    public static IReadOnlyList<DatePickerExample> PartialDates =>
        [
            new(RS.DateFormats_DayMonth, RS.DateFormats_DayMonth_Description, "ddd d", "MMM", null),
            new(
                RS.DateFormats_MonthYear,
                RS.DateFormats_MonthYear_Description,
                null,
                "MMMM",
                "yyyy"
            ),
            new(RS.DateFormats_DayYear, RS.DateFormats_DayYear_Description, "dd", null, "yyyy"),
            new(RS.DateFormats_Day, RS.DateFormats_Day_Description, "dddd d", null, null),
            new(RS.DateFormats_Month, RS.DateFormats_Month_Description, null, "MMMM", null),
            new(RS.DateFormats_Year, RS.DateFormats_Year_Description, null, null, "yyyy"),
        ];

    public string Title { get; } = title;
    public string Description { get; } = description;
    public DateParts Parts =>
        (day is null ? DateParts.None : DateParts.Day)
        | (month is null ? DateParts.None : DateParts.Month)
        | (year is null ? DateParts.None : DateParts.Year);

    public string DisplayFormat => string.Join(month is "MMM" or "MMMM" ? " " : "/", Formats);

    public string Label => string.Join(" · ", Formats.Select(GetFormatLabel));

    private IEnumerable<string> Formats
    {
        get
        {
            var pattern = CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern;
            (char Token, string? Format)[] parts = [('d', day), ('M', month), ('y', year)];
            return parts
                .OrderBy(part => pattern.IndexOf(part.Token))
                .Select(part => part.Format)
                .OfType<string>();
        }
    }

    private static string GetFormatLabel(string format) =>
        format switch
        {
            "%d" => RS.DateFormats_Pattern_Day,
            "dd" => RS.DateFormats_Pattern_DayPadded,
            "ddd d" => RS.DateFormats_Pattern_DayWithShortWeekday,
            "dddd d" => RS.DateFormats_Pattern_DayWithFullWeekday,
            "%M" => RS.DateFormats_Pattern_Month,
            "MM" => RS.DateFormats_Pattern_MonthPadded,
            "MMM" => RS.DateFormats_Pattern_MonthAbbreviated,
            "MMMM" => RS.DateFormats_Pattern_MonthFull,
            "%y" => RS.DateFormats_Pattern_Year,
            "yy" => RS.DateFormats_Pattern_YearPadded,
            "yyyy" => RS.DateFormats_Pattern_YearFull,
            _ => format,
        };
}
