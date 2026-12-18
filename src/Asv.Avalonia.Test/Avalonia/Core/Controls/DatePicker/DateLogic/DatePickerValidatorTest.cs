using System.Globalization;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class DatePickerValidatorTest
{
    [Fact]
    public void TryResolve_WithUnsupportedSource_OnlyAllowsFullReplacement()
    {
        // Arrange
        var calendar = new JapaneseCalendar();
        var source = DateOnly.MinValue;
        var input = new DateOnly(2024, 2, 29);

        // Act
        var partial = DatePickerValidator.TryResolve(source, input, DateParts.Day, calendar, out _);
        var full = DatePickerValidator.TryResolve(
            source,
            input,
            DateParts.All,
            calendar,
            out var result
        );

        // Assert
        Assert.False(partial);
        Assert.True(full);
        Assert.Equal(input, result);
    }

    [Theory]
    [InlineData(DateParts.Month, "2019-04-15", "2019-05-15")]
    [InlineData(DateParts.Day, "1989-01-15", "1989-01-02")]
    public void TryResolve_WithHiddenYear_RejectsChangeOfJapaneseEra(
        DateParts parts,
        string selected,
        string edited
    )
    {
        // Arrange
        var source = DateOnly.ParseExact(selected, "O", CultureInfo.InvariantCulture);
        var input = DateOnly.ParseExact(edited, "O", CultureInfo.InvariantCulture);
        var calendar = new JapaneseCalendar();

        // Act
        var success = DatePickerValidator.TryResolve(source, input, parts, calendar, out _);

        // Assert
        Assert.False(success);
    }

    [Theory]
    [InlineData(DateParts.Day, 2026, 4, 20)]
    [InlineData(DateParts.Month, 2026, 8, 14)]
    [InlineData(DateParts.Year, 2030, 4, 14)]
    [InlineData(DateParts.DayMonth, 2026, 8, 20)]
    [InlineData(DateParts.DayYear, 2030, 4, 20)]
    [InlineData(DateParts.MonthYear, 2030, 8, 14)]
    [InlineData(DateParts.All, 2030, 8, 20)]
    public void TryResolve_WithSelectedDate_ChangesOnlyEditableParts(
        DateParts parts,
        int year,
        int month,
        int day
    )
    {
        // Arrange
        var selected = new DateOnly(2026, 4, 14);
        var fallback = new DateOnly(2025, 1, 1);

        // Act
        var success = DatePickerValidator.TryResolve(
            selected,
            fallback,
            parts,
            (20, 8, 2030),
            out var result
        );

        // Assert
        Assert.True(success);
        Assert.Equal(new DateOnly(year, month, day), result);
    }

    [Theory]
    [InlineData(true, 2, 29)]
    [InlineData(false, 12, 16)]
    public void TryResolve_WithoutSelection_UsesDefaultThenToday(
        bool hasDefault,
        int month,
        int day
    )
    {
        // Arrange
        DateOnly? fallback = hasDefault ? new DateOnly(2024, 2, 29) : null;
        var today = new DateOnly(2026, 12, 16);

        // Act
        var success = DatePickerValidator.TryResolve(
            null,
            fallback,
            DateParts.Year,
            (null, null, 2028),
            out var result,
            today
        );

        // Assert
        Assert.True(success);
        Assert.Equal(new DateOnly(2028, month, day), result);
    }

    [Fact]
    public void TryResolve_LeapDayInNonLeapYear_RejectsYearChange()
    {
        // Arrange
        var selected = new DateOnly(2024, 2, 29);

        // Act
        var success = DatePickerValidator.TryResolve(
            selected,
            null,
            DateParts.Year,
            (null, null, 2025),
            out _
        );

        // Assert
        Assert.False(success);
    }

    [Fact]
    public void TryResolve_DayMissingFromTargetMonth_RejectsMonthChange()
    {
        // Arrange
        var selected = new DateOnly(2026, 1, 31);

        // Act
        var success = DatePickerValidator.TryResolve(
            selected,
            null,
            DateParts.Month,
            (null, 2, null),
            out _
        );

        // Assert
        Assert.False(success);
    }

    [Theory]
    [InlineData(null, 4, 2026)]
    [InlineData(14, null, 2026)]
    [InlineData(14, 4, null)]
    [InlineData(0, 4, 2026)]
    [InlineData(31, 4, 2026)]
    [InlineData(14, 0, 2026)]
    [InlineData(14, 13, 2026)]
    [InlineData(14, 4, 0)]
    [InlineData(14, 4, 10000)]
    public void TryResolve_InvalidOrMissingEditablePart_ReturnsFalse(
        int? day,
        int? month,
        int? year
    )
    {
        // Arrange
        var selected = new DateOnly(2026, 4, 14);

        // Act
        var success = DatePickerValidator.TryResolve(
            selected,
            null,
            DateParts.All,
            (day, month, year),
            out _
        );

        // Assert
        Assert.False(success);
    }

    [Theory]
    [InlineData(DateParts.None)]
    [InlineData((DateParts)8)]
    public void TryResolve_UnsupportedParts_ReturnsFalse(DateParts parts)
    {
        // Arrange
        var selected = new DateOnly(2026, 4, 14);

        // Act
        var success = DatePickerValidator.TryResolve(selected, null, parts, (1, 1, 2025), out _);

        // Assert
        Assert.False(success);
    }

    [Fact]
    public void IsAllowed_WithoutRestrictions_AcceptsDate()
    {
        // Arrange
        var date = new DateOnly(2026, 4, 14);

        // Act
        var allowed = DatePickerValidator.IsAllowed(date, null, null, []);

        // Assert
        Assert.True(allowed);
    }

    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    [InlineData(11, false)]
    [InlineData(12, true)]
    [InlineData(14, false)]
    [InlineData(15, false)]
    [InlineData(16, false)]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void IsAllowed_WithBoundsAndBlackouts_IncludesLimitsAndExcludesBlockedDays(
        int day,
        bool expected
    )
    {
        // Arrange
        var min = new DateOnly(2026, 4, 10);
        var max = new DateOnly(2026, 4, 20);
        var excluded = new DateOnly(2026, 4, 11);
        var start = new DateOnly(2026, 4, 14);
        var end = new DateOnly(2026, 4, 16);

        // Act
        var allowed = DatePickerValidator.IsAllowed(
            new DateOnly(2026, 4, day),
            min,
            max,
            [(excluded, excluded), (start, end)]
        );

        // Assert
        Assert.Equal(expected, allowed);
    }
}
