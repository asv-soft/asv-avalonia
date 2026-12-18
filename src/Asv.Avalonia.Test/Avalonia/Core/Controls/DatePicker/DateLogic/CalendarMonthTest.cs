using System.Globalization;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class CalendarMonthTest
{
    [Fact]
    public void Allows_WithAdjacentDays_ProtectsTheDisplayedEra()
    {
        // Arrange
        var lastDay = new DateOnly(1989, 1, 7);
        var month = new CalendarMonth(lastDay, new JapaneseCalendar(), DateParts.All);

        // Act
        var previousMonth = month.Allows(new DateOnly(1988, 12, 31));
        var nextMonth = month.Allows(new DateOnly(1989, 2, 1));

        // Assert
        Assert.True(previousMonth);
        Assert.False(nextMonth);
        Assert.Equal(lastDay.AddDays(1), month.Next);
    }

    [Fact]
    public void Navigate_WithFixedLeapMonth_StopsAtSupportedYears()
    {
        // Arrange
        var calendar = new HebrewCalendar();
        var firstYear = calendar.GetYear(calendar.MinSupportedDateTime);
        var lastYear = calendar.GetYear(calendar.MaxSupportedDateTime);
        var leapYears = Enumerable
            .Range(firstYear, lastYear - firstYear + 1)
            .Where(year => calendar.IsLeapYear(year))
            .ToArray();

        // Act
        var first = new CalendarMonth(
            new DateOnly(leapYears[0], 13, 1, calendar),
            calendar,
            DateParts.DayYear
        );
        var last = new CalendarMonth(
            new DateOnly(leapYears[^1], 13, 1, calendar),
            calendar,
            DateParts.DayYear
        );

        // Assert
        Assert.Null(first.Previous);
        Assert.Null(last.Next);
    }
}
