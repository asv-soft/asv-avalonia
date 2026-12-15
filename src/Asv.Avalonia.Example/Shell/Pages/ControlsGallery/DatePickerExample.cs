using System.Globalization;

namespace Asv.Avalonia.Example;

internal sealed class DatePickerExample(
    string id,
    string title,
    string description,
    string? day,
    string? month,
    string? year
)
{
    // April 5, 2004 shows the effect of zero padding on the day, month and two-digit year.
    public static DateTime SampleDate { get; } = new(2004, 4, 5);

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
            "%d",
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
                "%d",
                "MMMM",
                "yyyy"
            ),
        ];

    public static IReadOnlyList<DatePickerExample> PartialDates =>
        [
            new(
                "day-month",
                RS.DateFormats_DayMonth,
                RS.DateFormats_DayMonth_Description,
                "ddd d",
                "MMM",
                null
            ),
            new(
                "month-year",
                RS.DateFormats_MonthYear,
                RS.DateFormats_MonthYear_Description,
                null,
                "MMMM",
                "yyyy"
            ),
            new(
                "day-year",
                RS.DateFormats_DayYear,
                RS.DateFormats_DayYear_Description,
                "dd",
                null,
                "yyyy"
            ),
            new("day", RS.DateFormats_Day, RS.DateFormats_Day_Description, "dddd d", null, null),
            new(
                "month",
                RS.DateFormats_Month,
                RS.DateFormats_Month_Description,
                null,
                "MMMM",
                null
            ),
            new("year", RS.DateFormats_Year, RS.DateFormats_Year_Description, null, null, "yyyy"),
        ];

    public string Id { get; } = id;
    public string Title { get; } = title;
    public string Description { get; } = description;
    public string DayFormat => day ?? "%d";
    public string MonthFormat => month ?? "MMMM";
    public string YearFormat => year ?? "yyyy";
    public bool DayVisible => day is not null;
    public bool MonthVisible => month is not null;
    public bool YearVisible => year is not null;

    public string Label
    {
        get
        {
            // DatePicker orders its columns by the current culture's short date pattern.
            var pattern = CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern;
            (char Token, string? Format)[] parts = [('d', day), ('M', month), ('y', year)];
            return string.Join(
                " · ",
                parts
                    .OrderBy(part => pattern.IndexOf(part.Token))
                    .Select(part => part.Format)
                    .OfType<string>()
                    .Select(GetFormatLabel)
            );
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
