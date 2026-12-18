using System.Globalization;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class CalendarExtensionsTest
{
    [Fact]
    public void GetMinimumDate_WithDefaultStrategy_UsesDeclaredMinimum()
    {
        // Arrange
        var calendar = new UmAlQuraCalendar();

        // Act
        var minimum = calendar.GetMinimumDate();

        // Assert
        Assert.Equal(DateOnly.FromDateTime(calendar.MinSupportedDateTime), minimum);
    }

    [Fact]
    public void GetMinimumDate_WithDifferentEraBoundaries_CachesEachCalendarSeparately()
    {
        // Arrange
        var first = new TestJapaneseCalendar(firstDayWithEra: 2);
        var second = new TestJapaneseCalendar(firstDayWithEra: 3);

        // Act
        var minimum = first.GetMinimumDate();
        var otherMinimum = second.GetMinimumDate();
        var repeated = first.GetMinimumDate();

        // Assert
        Assert.Equal(new DateOnly(2020, 1, 2), minimum);
        Assert.Equal(new DateOnly(2020, 1, 3), otherMinimum);
        Assert.Equal(minimum, repeated);
        Assert.Equal(2, first.Probes);
    }

    [Fact]
    public void GetMinimumDate_WithoutAnEraInRange_StopsAtTheLastSupportedDay()
    {
        // Arrange
        var calendar = new TestJapaneseCalendar(firstDayWithEra: 4);

        // Act
        var error = Record.Exception(() => calendar.GetMinimumDate());

        // Assert
        Assert.IsType<ArgumentOutOfRangeException>(error);
        Assert.Equal(3, calendar.Probes);
    }

    private sealed class TestJapaneseCalendar(int firstDayWithEra) : JapaneseCalendar
    {
        public override DateTime MinSupportedDateTime => new(2020, 1, 1);
        public override DateTime MaxSupportedDateTime => new(2020, 1, 3, 23, 59, 59);
        public int Probes { get; private set; }

        public override int GetEra(DateTime time)
        {
            Probes++;
            ArgumentOutOfRangeException.ThrowIfLessThan(time.Day, firstDayWithEra);
            return 1;
        }
    }
}
