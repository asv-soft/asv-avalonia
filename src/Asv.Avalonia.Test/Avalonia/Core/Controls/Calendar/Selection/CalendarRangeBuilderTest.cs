using System.Globalization;
using Avalonia.Controls;
using Xunit;

namespace Asv.Avalonia.Test;

public class CalendarRangeBuilderTest
{
    [Theory]
    [InlineData(CalendarSelectionMode.SingleRange, 2)]
    [InlineData(CalendarSelectionMode.MultipleRange, 4)]
    public void BuildDays_ReverseRangeWithBlackout_PreservesDirection(
        CalendarSelectionMode mode,
        int count
    )
    {
        // Arrange
        var context = new CalendarContext(CultureInfo.InvariantCulture);
        var builder = new CalendarRangeBuilder(context);
        var start = new DateTime(2027, 3, 5);
        context.BlackoutDates.Add(new CalendarDateRange(start.AddDays(-2)));
        int[] expected = [5, 4, 2, 1];

        // Act
        var days = builder.BuildDays(start, start.AddDays(-4), mode).ToArray();

        // Assert
        Assert.Equal(expected[..count], days.Select(day => day.Day));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BuildDays_SupportedLimit_IncludesLastDayWithoutOverflow(bool forward)
    {
        // Arrange
        var builder = new CalendarRangeBuilder(new CalendarContext(CultureInfo.InvariantCulture));
        var end = forward ? DateTime.MaxValue.Date : DateTime.MinValue;
        var start = end.AddDays(forward ? -1 : 1);

        // Act
        var days = builder.BuildDays(start, end, CalendarSelectionMode.SingleRange).ToArray();

        // Assert
        Assert.Equal(new[] { start, end }, days);
    }

    [Theory]
    [InlineData(CalendarSelectionMode.SingleRange, 31, 3)]
    [InlineData(CalendarSelectionMode.MultipleRange, 90, 1)]
    public void BuildPeriods_ReverseRangeAcrossPartialFebruary_RespectsSelectionMode(
        CalendarSelectionMode mode,
        int count,
        int lastMonth
    )
    {
        // Arrange
        var context = new CalendarContext(CultureInfo.InvariantCulture);
        context.SetVisibleParts(day: false, month: true, year: true);
        var builder = new CalendarRangeBuilder(context);
        var blocked = new DateTime(2024, 2, 29);
        context.BlackoutDates.Add(new CalendarDateRange(blocked));
        var start = new DateTime(2024, 3, 10);

        // Act
        var days = builder.BuildPeriods(start, start.AddMonths(-2), mode).ToArray();

        // Assert
        Assert.Equal(count, days.Length);
        Assert.Equal(new DateTime(2024, 3, 31), days[0]);
        Assert.Equal(new DateTime(2024, lastMonth, 1), days[^1]);
        Assert.DoesNotContain(blocked, days);
    }

    [Fact]
    public void BuildPeriods_OnlyYearVisible_IncludesEntireHebrewLeapYear()
    {
        // Arrange
        var culture = new CultureInfo("he-IL");
        var calendar = new HebrewCalendar();
        culture.DateTimeFormat.Calendar = calendar;
        var context = new CalendarContext(culture);
        context.SetVisibleParts(day: false, month: false, year: true);
        var builder = new CalendarRangeBuilder(context);
        var date = calendar.ToDateTime(5787, 13, 1, 0, 0, 0, 0);

        // Act
        var days = builder.BuildPeriods(date, date, CalendarSelectionMode.SingleRange).ToArray();

        // Assert
        Assert.Equal(calendar.GetDaysInYear(5787), days.Length);
        Assert.Equal(calendar.ToDateTime(5787, 1, 1, 0, 0, 0, 0), days[0]);
        Assert.Equal(calendar.ToDateTime(5788, 1, 1, 0, 0, 0, 0).AddDays(-1), days[^1]);
    }
}
