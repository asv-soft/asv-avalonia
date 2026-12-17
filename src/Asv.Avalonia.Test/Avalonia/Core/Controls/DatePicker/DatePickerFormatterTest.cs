using System.Globalization;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class DatePickerFormatterTest
{
    [Theory]
    [InlineData("yyyy", DateParts.Year)]
    [InlineData("yyyy 'gg'", DateParts.Year)]
    [InlineData("Y", DateParts.MonthYear)]
    [InlineData("d", DateParts.All)]
    [InlineData("D", DateParts.All)]
    public void TryParse_WithoutEra_PreservesSourceEraWhenEditingYear(
        string format,
        DateParts parts
    )
    {
        // Arrange
        var culture = new CultureInfo("ja-JP");
        culture.DateTimeFormat.Calendar = new JapaneseCalendar();
        var source = new DateOnly(2008, 2, 20);
        var expected = new DateOnly(2009, 2, 20);
        var text = expected.ToString(format, culture);

        // Act
        var parsed = DatePickerFormatter.TryParse(
            text,
            format,
            culture,
            parts,
            source,
            out var date
        );

        // Assert
        Assert.True(parsed);
        Assert.Equal(expected, date);
    }

    [Theory]
    [InlineData("平成 31-04-30", "2019-04-30")]
    [InlineData("令和 01-05-01", "2019-05-01")]
    public void TryParse_WithExplicitEra_RespectsEnteredEra(string text, string expected)
    {
        // Arrange
        var culture = new CultureInfo("ja-JP");
        culture.DateTimeFormat.Calendar = new JapaneseCalendar();
        var source = new DateOnly(1980, 2, 20);

        // Act
        var parsed = DatePickerFormatter.TryParse(
            text,
            "gg yyyy-MM-dd",
            culture,
            DateParts.All,
            source,
            out var date
        );

        // Assert
        Assert.True(parsed);
        Assert.Equal(DateOnly.ParseExact(expected, "O", CultureInfo.InvariantCulture), date);
    }

    [Theory]
    [InlineData("平成 31-05-01", "gg yyyy-MM-dd")]
    [InlineData("令和 01-04-30", "gg yyyy-MM-dd")]
    [InlineData("32-05-01", "yyyy-MM-dd")]
    public void TryParse_OutsideEra_RejectsNormalizedDate(string text, string format)
    {
        // Arrange
        var culture = new CultureInfo("ja-JP");
        culture.DateTimeFormat.Calendar = new JapaneseCalendar();
        var source = new DateOnly(2008, 2, 20);

        // Act
        var parsed = DatePickerFormatter.TryParse(
            text,
            format,
            culture,
            DateParts.All,
            source,
            out _
        );

        // Assert
        Assert.False(parsed);
    }

    [Fact]
    public void TryParse_WithHiddenJapaneseYear_PreservesEraOfLeapDay()
    {
        // Arrange
        var culture = new CultureInfo("ja-JP");
        culture.DateTimeFormat.Calendar = new JapaneseCalendar();
        var source = new DateOnly(2008, 2, 20);

        // Act
        var parsed = DatePickerFormatter.TryParse(
            "29",
            "dd",
            culture,
            DateParts.Day,
            source,
            out var result
        );

        // Assert
        Assert.True(parsed);
        Assert.Equal(new DateOnly(2008, 2, 29), result);
    }

    [Theory]
    [InlineData(DateParts.Day)]
    [InlineData(DateParts.Month)]
    [InlineData(DateParts.Year)]
    [InlineData(DateParts.DayMonth)]
    [InlineData(DateParts.MonthYear)]
    [InlineData(DateParts.DayYear)]
    public void TryParse_WithSpaceSeparator_RoundTripsPartialDate(DateParts parts)
    {
        // Arrange
        var culture = new CultureInfo("ar-SA");
        culture.DateTimeFormat.DateSeparator = " ";
        var date = new DateOnly(2026, 4, 14);
        var format = DatePickerFormatter.GetDefaultFormat(parts, culture);
        var text = date.ToString(format, culture);

        // Act
        var parsed = DatePickerFormatter.TryParse(
            text,
            format,
            culture,
            parts,
            date,
            out var result
        );

        // Assert
        Assert.True(parsed);
        Assert.Equal(date, result);
    }

    [Theory]
    [InlineData("en-US", "M", "February 29")]
    [InlineData("ru-RU", "d MMMM", "29 февраля")]
    [InlineData("en-US", "dddd, MMMM d", "Thursday, February 29")]
    [InlineData("en-US", "MM-dd 'year'", "02-29 year")]
    public void TryParse_WithoutYear_ValidatesLeapDayAgainstSource(
        string name,
        string format,
        string text
    )
    {
        // Arrange
        var culture = CultureInfo.GetCultureInfo(name);
        var source = new DateOnly(2024, 4, 14);

        // Act
        var parsed = DatePickerFormatter.TryParse(
            text,
            format,
            culture,
            DateParts.DayMonth,
            source,
            out var date
        );

        // Assert
        Assert.True(parsed);
        Assert.Equal(new DateOnly(2024, 2, 29), date);
    }

    [Theory]
    [InlineData("dddd MMMM yyyy", "Thursday February 2024")]
    [InlineData("MM 'day' yyyy", "02 day 2024")]
    [InlineData("MM \\d yyyy", "02 d 2024")]
    [InlineData("Y", "February 2024")]
    public void TryParse_WithoutEditableDay_RejectsIncompleteInput(string format, string text)
    {
        // Arrange
        var source = new DateOnly(2024, 2, 29);
        var culture = CultureInfo.GetCultureInfo("en-US");

        // Act
        var parsed = DatePickerFormatter.TryParse(
            text,
            format,
            culture,
            DateParts.All,
            source,
            out _
        );

        // Assert
        Assert.False(parsed);
    }
}
