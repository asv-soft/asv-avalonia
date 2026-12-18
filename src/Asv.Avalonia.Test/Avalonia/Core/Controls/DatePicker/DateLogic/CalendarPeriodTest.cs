using System.Globalization;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class CalendarPeriodTest
{
    [Fact]
    public void Decade_AcrossJapaneseEraChange_SeparatesTheTwoYears()
    {
        // Arrange
        var calendar = new JapaneseCalendar();
        var lastDay = new DateOnly(1989, 1, 7);

        // Act
        var previous = CalendarPeriod.Decade(lastDay, calendar);
        var next = CalendarPeriod.Decade(lastDay.AddDays(1), calendar);

        // Assert
        Assert.Equal(lastDay, previous[^1].End);
        Assert.Equal(lastDay.AddDays(1), next[0].Start);
        Assert.Equal(lastDay, next[0].Previous(calendar));
        Assert.Equal(lastDay.AddDays(1), previous[^1].Next(calendar));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("he-IL")]
    [InlineData("ar-SA")]
    [InlineData("fa-IR")]
    [InlineData("ja-JP")]
    public void Decade_AtCalendarLimits_CoversOnlySupportedDays(string name)
    {
        // Arrange
        var culture = CultureInfo.GetCultureInfo(name);
        foreach (var calendar in culture.OptionalCalendars)
        {
            var minimum = calendar.GetMinimumDate();
            var maximum = DateOnly.FromDateTime(calendar.MaxSupportedDateTime);

            // Act
            var first = CalendarPeriod.Decade(minimum, calendar)[0];
            var last = CalendarPeriod.Decade(maximum, calendar)[^1];

            // Assert
            Assert.Equal(minimum, first.Months(calendar).First().Start);
            Assert.Equal(maximum, last.Months(calendar).Last().End);
            Assert.Null(first.Previous(calendar));
            Assert.Null(last.Next(calendar));
        }
    }
}
