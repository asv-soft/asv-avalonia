using System.Globalization;
using Xunit;

namespace Asv.Avalonia.Test;

public class CalendarStrategyTest
{
    [Fact]
    public void WithYear_LeapDayInCommonYear_ClampsToLastDayOfFebruary()
    {
        // Arrange
        var strategy = CalendarStrategy.Create(CultureInfo.InvariantCulture);
        var anchor = new DateTime(2024, 2, 29);

        // Act
        var next = strategy.WithYear(anchor, new DateTime(2025, 1, 1));

        // Assert
        Assert.Equal(new DateTime(2025, 2, 28), next);
    }

    [Fact]
    public void WithDay_DayBeyondLeapFebruary_ClampsToLeapDay()
    {
        // Arrange
        var strategy = CalendarStrategy.Create(CultureInfo.InvariantCulture);

        // Act
        var day = strategy.WithDay(new DateTime(2024, 2, 1), 31);

        // Assert
        Assert.Equal(new DateTime(2024, 2, 29), day);
    }

    [Fact]
    public void Navigation_OutsideSupportedRange_ReturnsNull()
    {
        // Arrange
        var strategy = CalendarStrategy.Create(CultureInfo.InvariantCulture);

        // Act
        var previousMonth = strategy.AddMonths(DateTime.MinValue, -1);
        var nextYear = strategy.AddYears(DateTime.MaxValue.Date, 1);

        // Assert
        Assert.Null(previousMonth);
        Assert.Null(nextYear);
    }

    [Fact]
    public void GetYear_JapaneseEraTransition_KeepsYearAndChangesLabel()
    {
        // Arrange
        var culture = new CultureInfo("ja-JP");
        culture.DateTimeFormat.Calendar = new JapaneseCalendar();
        var before = new DateTime(2019, 4, 30);
        var after = new DateTime(2019, 5, 1);
        var strategy = CalendarStrategy.Create(culture);

        // Act
        var yearBefore = strategy.GetYear(before);
        var yearAfter = strategy.GetYear(after);
        var labelBefore = strategy.GetYearLabel(before);
        var labelAfter = strategy.GetYearLabel(after);
        var monthCount = CalendarGrid.BuildMonths(strategy, after).Count();

        // Assert
        Assert.Equal(2019, yearBefore);
        Assert.Equal(2019, yearAfter);
        Assert.Equal(before.ToString("gg y", culture), labelBefore);
        Assert.Equal(after.ToString("gg y", culture), labelAfter);
        Assert.Equal(12, monthCount);
    }

    [Fact]
    public void GetYearPeriod_JapaneseLeapYear_IncludesLeapDayAndEndsInDecember()
    {
        // Arrange
        var culture = new CultureInfo("ja-JP");
        culture.DateTimeFormat.Calendar = new JapaneseCalendar();
        var strategy = CalendarStrategy.Create(culture);
        var leapMonth = new DateTime(2020, 2, 1);

        // Act
        var month = strategy.GetMonthPeriod(leapMonth);
        var year = strategy.GetYearPeriod(leapMonth);

        // Assert
        Assert.Equal(new DateTime(2020, 2, 29), month.End);
        Assert.Equal(new DateTime(2020, 12, 31), year.End);
    }

    [Fact]
    public void WithYear_HebrewLeapMonth_UsesLastMonthOfCommonYear()
    {
        // Arrange
        var culture = new CultureInfo("he-IL");
        var hebrew = new HebrewCalendar();
        culture.DateTimeFormat.Calendar = hebrew;
        var strategy = CalendarStrategy.Create(culture);
        var date = hebrew.ToDateTime(5787, 13, 1, 0, 0, 0, 0);

        // Act
        var next = strategy.WithYear(date, hebrew.AddYears(date, 1));
        var leapYearMonths = CalendarGrid.BuildMonths(strategy, date).Count();
        var nextMonth = strategy.GetMonth(next);
        var commonYearMonths = CalendarGrid.BuildMonths(strategy, next).Count();

        // Assert
        Assert.Equal(13, leapYearMonths);
        Assert.Equal(12, nextMonth);
        Assert.Equal(12, commonYearMonths);
    }
}
