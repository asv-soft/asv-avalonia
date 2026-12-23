using Xunit;

namespace Asv.Avalonia.Test;

public class CalendarPeriodTest
{
    [Fact]
    public void CalendarPeriod_SharedLastDay_IncludesBothEndpoints()
    {
        // Arrange
        var start = new DateTime(2024, 2, 1);
        var end = new DateTime(2024, 2, 29);
        var lastDay = new CalendarPeriod(end, end);
        var overlapping = new CalendarPeriod(end, end.AddDays(1));
        var disjoint = new CalendarPeriod(end.AddDays(1), end.AddDays(2));

        // Act
        var month = new CalendarPeriod(start, end);
        var before = month.Clamp(start.AddDays(-1));
        var after = month.Clamp(end.AddDays(1));

        // Assert
        Assert.Equal(29, month.DaysCount);
        Assert.Equal(1, lastDay.DaysCount);
        Assert.True(month.Contains(start));
        Assert.True(month.Contains(lastDay));
        Assert.False(month.Contains(overlapping));
        Assert.True(month.Intersects(overlapping));
        Assert.True(overlapping.Intersects(month));
        Assert.False(month.Intersects(disjoint));
        Assert.Equal(start, before);
        Assert.Equal(end, after);
    }
}
