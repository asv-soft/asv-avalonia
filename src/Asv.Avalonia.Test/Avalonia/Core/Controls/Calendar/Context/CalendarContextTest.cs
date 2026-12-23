using System.Globalization;
using Avalonia.Controls;
using Xunit;

namespace Asv.Avalonia.Test;

public class CalendarContextTest
{
    [Fact]
    public void Strategy_CalendarReplacedWithinCulture_UpdatesYearLabelsAndBounds()
    {
        // Arrange
        var culture = new CultureInfo("ja-JP");
        var context = new CalendarContext(culture);
        var date = new DateTime(2019, 5, 1);

        // Act
        culture.DateTimeFormat.Calendar = new JapaneseCalendar();
        var japaneseLabel = context.Strategy.GetYearLabel(context.Strategy.GetYearPeriod(date));
        var japaneseStart = context.Bounds.Start;
        var expectedStart = culture.DateTimeFormat.Calendar.MinSupportedDateTime.Date;

        culture.DateTimeFormat.Calendar = new GregorianCalendar();
        var gregorianLabel = context.Strategy.GetYearLabel(context.Strategy.GetYearPeriod(date));

        // Assert
        Assert.Contains("令和", japaneseLabel);
        Assert.Equal(expectedStart, japaneseStart);
        Assert.Equal("2019", gregorianLabel);
        Assert.Equal(DateTime.MinValue, context.Bounds.Start);
    }

    [Fact]
    public void SetCulture_NarrowerCalendarThenOriginal_RestoresConfiguredBounds()
    {
        // Arrange
        var context = new CalendarContext(CultureInfo.InvariantCulture);
        var start = new DateTime(1400, 1, 1);
        var end = new DateTime(2000, 1, 1);
        context.SetBounds(start, end);

        var culture = new CultureInfo("he-IL");
        culture.DateTimeFormat.Calendar = new HebrewCalendar();

        // Act
        context.SetCulture(culture);
        var restricted = context.Bounds;
        context.SetCulture(CultureInfo.InvariantCulture);

        // Assert
        Assert.Equal(culture.DateTimeFormat.Calendar.MinSupportedDateTime.Date, restricted.Start);
        Assert.Equal(end, restricted.End);
        Assert.Equal(new CalendarPeriod(start, end), context.Bounds);
    }

    [Theory]
    [InlineData(2, 0, true, true)]
    [InlineData(1, 0, true, false)]
    [InlineData(1, 1, true, false)]
    [InlineData(1, 2, false, false)]
    public void PeriodAvailability_BoundsAndBlackouts_DistinguishesPartialAndWholePeriods(
        int daysBeforeEnd,
        int blockedDays,
        bool expectedAny,
        bool expectedAll
    )
    {
        // Arrange
        var context = new CalendarContext(CultureInfo.InvariantCulture);
        var end = DateTime.MaxValue.Date;
        var period = new CalendarPeriod(end.AddDays(-2), end);
        context.SetBounds(end.AddDays(-daysBeforeEnd), end);
        for (var i = 0; i < blockedDays; i++)
        {
            context.BlackoutDates.Add(new CalendarDateRange(end.AddDays(i - 1)));
        }

        // Act
        var any = context.IsPeriodAvailable(period);
        var all = context.IsEntirePeriodAvailable(period);

        // Assert
        Assert.Equal(expectedAny, any);
        Assert.Equal(expectedAll, all);
    }

    [Fact]
    public void IsPeriodAvailable_BeforeLowerBound_ReturnsFalse()
    {
        // Arrange
        var context = new CalendarContext(CultureInfo.InvariantCulture);
        var day = DateTime.MaxValue.Date.AddDays(-2);
        context.SetBounds(day.AddDays(1), DateTime.MaxValue.Date);

        // Act
        var available = context.IsPeriodAvailable(new CalendarPeriod(day, day));

        // Assert
        Assert.False(available);
    }

    [Fact]
    public void CanChooseDay_HiddenMonth_RestrictsEndpointsButAllowsIntermediateDays()
    {
        // Arrange
        var context = new CalendarContext(CultureInfo.InvariantCulture);
        var anchor = new DateTime(2024, 2, 29);
        var otherMonth = new DateTime(2025, 3, 31);
        var target = new DateTime(2025, 2, 28);
        context.SetVisibleParts(day: true, month: false, year: true);

        // Act
        var allowed = context.IsAllowed(otherMonth);
        var canChooseOtherMonth = context.CanChooseDay(otherMonth, anchor);
        var canChooseTarget = context.CanChooseDay(target, anchor);
        var clamped = context.Clamp(otherMonth, anchor);
        var resolved = context.ResolvePeriod(otherMonth, CalendarMode.Decade, otherMonth, anchor);

        // Assert
        Assert.Equal(CalendarMode.Month, context.DetailMode);
        Assert.True(allowed);
        Assert.False(canChooseOtherMonth);
        Assert.True(canChooseTarget);
        Assert.Equal(target, clamped);
        Assert.Equal(target, resolved);
    }
}
