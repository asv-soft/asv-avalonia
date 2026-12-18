using System.Globalization;

namespace Asv.Avalonia.Example;

internal sealed class DatePickerExample(
    string id,
    string title,
    string description,
    string? day,
    string? month,
    string? year,
    CultureInfo? culture = null
)
{
    /// <summary>Single-digit components make padding visible in each date format.</summary>
    public static DateTime SampleDate { get; } = new(2004, 4, 5, 15, 30, 0);

    /// <summary>Use the local calendar day so the relative label is visible on first opening.</summary>
    public static DateTimeOffset SampleOffsetDate =>
        new(
            DateOnly.FromDateTime(DateTime.Today),
            TimeOnly.FromDateTime(SampleDate),
            TimeSpan.FromHours(3)
        );

    public static DatePickerExample Numeric =>
        new(
            "date-numeric",
            RS.DateFormats_Numeric,
            RS.DateFormats_Numeric_Description,
            "dd",
            "MM",
            "yy"
        );
    public static DatePickerExample Abbreviated =>
        new(
            "date-abbreviated",
            RS.DateFormats_Abbreviated,
            RS.DateFormats_Abbreviated_Description,
            "d",
            "MMM",
            "yyyy"
        );

    public static IReadOnlyList<DatePickerExample> FullDates =>
        [
            Numeric,
            new(
                "date-unpadded",
                RS.DateFormats_Unpadded,
                RS.DateFormats_Unpadded_Description,
                "%d",
                "%M",
                "%y"
            ),
            Abbreviated,
            new(
                "date-full",
                RS.DateFormats_Full,
                RS.DateFormats_Full_Description,
                "d",
                "MMMM",
                "yyyy"
            ),
            new(
                "date-persian",
                RS.DateFormats_Persian,
                RS.DateFormats_Persian_Description,
                "dd",
                "MM",
                "yyyy",
                new CultureInfo("fa-IR") { DateTimeFormat = { Calendar = new PersianCalendar() } }
            ),
        ];

    public static IReadOnlyList<DatePickerExample> PartialDates =>
        [
            new(
                "date-day-month",
                RS.DateFormats_DayMonth,
                RS.DateFormats_DayMonth_Description,
                "ddd d",
                "MMM",
                null
            ),
            new(
                "date-month-year",
                RS.DateFormats_MonthYear,
                RS.DateFormats_MonthYear_Description,
                null,
                "MMMM",
                "yyyy"
            ),
            new(
                "date-day-year",
                RS.DateFormats_DayYear,
                RS.DateFormats_DayYear_Description,
                "dd",
                null,
                "yyyy"
            ),
            new(
                "date-day",
                RS.DateFormats_Day,
                RS.DateFormats_Day_Description,
                "dddd d",
                null,
                null
            ),
            new(
                "date-month",
                RS.DateFormats_Month,
                RS.DateFormats_Month_Description,
                null,
                "MMMM",
                null
            ),
            new(
                "date-year",
                RS.DateFormats_Year,
                RS.DateFormats_Year_Description,
                null,
                null,
                "yyyy"
            ),
        ];

    public string Id { get; } = id;
    public CultureInfo? Culture { get; } = culture;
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
            var pattern = (Culture ?? CultureInfo.CurrentCulture).DateTimeFormat.ShortDatePattern;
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
            "d" => RS.DateFormats_Pattern_Day.TrimStart('%'),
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
