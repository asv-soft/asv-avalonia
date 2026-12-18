using System.Globalization;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class CalendarStrategyTest
{
    [Theory]
    [InlineData("平成 31-04-30", true)]
    [InlineData("平成 31-05-01", false)]
    public void TryParseExact_AtJapaneseEraBoundary_RejectsNormalization(string text, bool valid)
    {
        // Arrange
        var culture = new CultureInfo("ja-JP");
        culture.DateTimeFormat.Calendar = new JapaneseCalendar();
        var strategy = culture.DateTimeFormat.Calendar.GetStrategy();

        // Act
        var parsed = strategy.TryParseExact(
            text,
            "gg yyyy-MM-dd",
            culture,
            DateTimeStyles.None,
            out var date
        );

        // Assert
        Assert.Equal(valid, parsed);
        Assert.Equal(valid ? new DateOnly(2019, 4, 30) : default, date);
    }

    [Fact]
    public void TryCreateDate_WithMatchingYearButDifferentEra_RejectsTheDate()
    {
        // Arrange
        var calendar = new TwoEraCalendar();
        var strategy = calendar.GetStrategy();

        // Act
        var created = strategy.TryCreateDate(2000, 1, 1, 1, out var date);

        // Assert
        Assert.False(created);
        Assert.Equal(default, date);
    }

    [Theory]
    [InlineData(2024, true)]
    [InlineData(2025, false)]
    public void TryCreateDate_WithCurrentEra_ValidatesLeapDay(int year, bool valid)
    {
        // Arrange
        var calendar = new GregorianCalendar();
        var strategy = calendar.GetStrategy();

        // Act
        var created = strategy.TryCreateDate(year, 2, 29, Calendar.CurrentEra, out var date);

        // Assert
        Assert.Equal(valid, created);
        Assert.Equal(valid ? new DateOnly(2024, 2, 29) : default, date);
    }

    /// <summary>Both eras use the same year numbering, so comparing years alone misses a change of era.</summary>
    private sealed class TwoEraCalendar : GregorianCalendar
    {
        public override int[] Eras => [2, 1];

        public override int GetEra(DateTime time) => time.Year < 2000 ? 1 : 2;
    }
}
