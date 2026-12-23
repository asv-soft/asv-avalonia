using System.Globalization;
using Xunit;

namespace Asv.Avalonia.Test;

public class CalendarGridTest
{
    [Fact]
    public void BuildDays_SupportedBoundaries_LeavesUnrepresentableDaysEmpty()
    {
        // Arrange
        var strategy = CalendarStrategy.Create(CultureInfo.InvariantCulture);

        // Act
        var first = CalendarGrid
            .BuildDays(strategy, DateTime.MinValue, DayOfWeek.Sunday, true)
            .ToArray();
        var last = CalendarGrid
            .BuildDays(strategy, DateTime.MaxValue.Date, DayOfWeek.Monday, true)
            .ToArray();

        // Assert
        Assert.Null(first[0].Date);
        Assert.Equal(DateTime.MinValue, first[1].Date);
        Assert.True(first[^1].IsAdjacent);
        Assert.Contains(last, cell => cell.Date == DateTime.MaxValue.Date);
        Assert.Null(last[^1].Date);
    }

    [Fact]
    public void BuildDays_FebruaryStartingOnMonday_ReturnsFourWeeks()
    {
        // Arrange
        var strategy = CalendarStrategy.Create(CultureInfo.InvariantCulture);

        // Act
        var days = CalendarGrid
            .BuildDays(strategy, new DateTime(2027, 2, 1), DayOfWeek.Monday, false)
            .ToArray();

        // Assert
        Assert.Equal(28, days.Length);
    }

    [Fact]
    public void BuildYears_SupportedBoundaries_KeepsEmptyCellsOutsideRange()
    {
        // Arrange
        var strategy = CalendarStrategy.Create(CultureInfo.InvariantCulture);

        // Act
        var first = CalendarGrid.BuildYears(strategy, DateTime.MinValue).ToArray();
        var last = CalendarGrid.BuildYears(strategy, DateTime.MaxValue.Date).ToArray();

        // Assert
        Assert.Equal(12, first.Length);
        Assert.Null(first[0].Period);
        Assert.Null(first[1].Period);
        Assert.Equal(DateTime.MinValue, first[2].Period?.Start);
        Assert.True(first[^1].IsAdjacent);
        Assert.True(last[0].IsAdjacent);
        Assert.Equal(DateTime.MaxValue.Date, last[^2].Period?.End);
        Assert.Null(last[^1].Period);
    }

    [Fact]
    public void BuildYears_JapaneseEraTransition_ShowsBothErasInOneCell()
    {
        // Arrange
        var culture = new CultureInfo("ja-JP");
        culture.DateTimeFormat.Calendar = new JapaneseCalendar();
        var strategy = CalendarStrategy.Create(culture);

        // Act
        var periods = CalendarGrid.BuildYears(strategy, new DateTime(1989, 1, 8)).ToArray();

        // Assert
        var year = Assert.Single(periods, p => p.Period?.Start.Year == 1989);
        Assert.Equal(new DateTime(1989, 1, 1), year.Period?.Start);
        Assert.Equal(new DateTime(1989, 12, 31), year.Period?.End);
        Assert.Contains("昭和", year.Label);
        Assert.Contains("平成", year.Label);
    }
}
