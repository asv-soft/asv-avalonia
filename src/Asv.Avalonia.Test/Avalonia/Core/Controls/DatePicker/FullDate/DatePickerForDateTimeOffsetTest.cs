using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class DatePickerForDateTimeOffsetTest
{
    [AvaloniaFact]
    public void Enter_AfterContextSwitchToSameInstant_UsesNewLeapDayAndOffset()
    {
        // Arrange
        var original = new DateTimeOffset(2024, 3, 1, 0, 15, 0, TimeSpan.FromHours(14));
        using var first = new BindableReactiveProperty<DateTimeOffset?>(original);
        using var second = new BindableReactiveProperty<DateTimeOffset?>(
            original.ToUniversalTime()
        );
        var picker = new DatePickerForDateTimeOffset
        {
            Parts = DateParts.Year,
            Culture = CultureInfo.InvariantCulture,
        };
        picker.Bind(DatePickerForDateTimeOffset.ValueProperty, new Binding(nameof(first.Value)));
        using var scene = new DatePickerTestScene(picker);
        scene.Window.DataContext = first;
        scene.Input.Focus();

        // Act
        scene.Window.DataContext = second;
        scene.Enter("2025");
        var invalid = DataValidationErrors.GetHasErrors(scene.Input);
        var unchanged = second.Value;
        scene.Enter("2028");

        // Assert
        Assert.True(invalid);
        Assert.True(original.EqualsExact(first.Value.GetValueOrDefault()));
        Assert.True(original.ToUniversalTime().EqualsExact(unchanged.GetValueOrDefault()));
        Assert.True(
            original.ToUniversalTime().AddYears(4).EqualsExact(second.Value.GetValueOrDefault())
        );
        Assert.False(DataValidationErrors.GetHasErrors(scene.Input));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Type_WithValueOrDefault_PreservesClockTimeOffsetAndHiddenDate(bool hasValue)
    {
        // Arrange
        var original = new DateTimeOffset(
            2026,
            4,
            14,
            0,
            15,
            27,
            TimeSpan.FromHours(5.75)
        ).AddTicks(1);
        using var model = new BindableReactiveProperty<DateTimeOffset?>(hasValue ? original : null);
        var picker = new DatePickerForDateTimeOffset
        {
            Parts = DateParts.Year,
            Culture = CultureInfo.InvariantCulture,
            DefaultValue = hasValue ? DateTimeOffset.UnixEpoch : original,
        };
        picker.Bind(
            DatePickerForDateTimeOffset.ValueProperty,
            new Binding(nameof(model.Value)) { Source = model }
        );
        using var scene = new DatePickerTestScene(picker);
        var empty = string.IsNullOrEmpty(scene.Input.Text);
        scene.Input.Focus();
        scene.Input.SelectAll();

        // Act
        scene.Window.KeyTextInput("2030");

        // Assert
        Assert.Equal(!hasValue, empty);
        var result = model.Value;
        ArgumentNullException.ThrowIfNull(result);
        Assert.True(original.AddYears(4).EqualsExact(result.Value));
    }

    [AvaloniaTheory]
    [InlineData("2026-01-15")]
    [InlineData("2026-07-15")]
    public void Enter_WithoutValueOrDefault_UsesLocalOffsetOnSelectedDate(string text)
    {
        // Arrange
        var picker = new DatePickerForDateTimeOffset { EditFormat = "O" };
        using var scene = new DatePickerTestScene(picker);
        var midnight = DateOnly
            .ParseExact(text, "O", CultureInfo.InvariantCulture)
            .ToDateTime(TimeOnly.MinValue);

        // Act
        scene.Enter(text);

        // Assert
        Assert.Equal(midnight, picker.Value?.DateTime);
        Assert.Equal(TimeZoneInfo.Local.GetUtcOffset(midnight), picker.Value?.Offset);
    }

    [AvaloniaFact]
    public void Value_WithSameInstantInAnotherOffset_RefreshesDisplayedDay()
    {
        // Arrange
        var original = new DateTimeOffset(2026, 4, 14, 0, 15, 0, TimeSpan.FromHours(14));
        var picker = new DatePickerForDateTimeOffset { Value = original, DisplayFormat = "O" };
        using var scene = new DatePickerTestScene(picker);
        var before = scene.Input.Text;

        // Act
        picker.Value = original.ToUniversalTime();

        // Assert
        Assert.Equal("2026-04-14", before);
        Assert.Equal("2026-04-13", scene.Input.Text);
    }

    [AvaloniaTheory]
    [InlineData("0001-01-01", 14, 0)]
    [InlineData("9999-12-31", -14, 23)]
    public void Enter_OutsideUtcRange_RejectsDateAndKeepsOriginal(string text, int offset, int hour)
    {
        // Arrange
        var original = new DateTimeOffset(2026, 4, 14, hour, 0, 0, TimeSpan.FromHours(offset));
        var picker = new DatePickerForDateTimeOffset { Value = original, EditFormat = "O" };
        using var scene = new DatePickerTestScene(picker);

        // Act
        scene.Enter(text);

        // Assert
        Assert.True(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.Equal(original, picker.Value);
    }

    [AvaloniaFact]
    public void Clear_AfterEdit_RetainsTwoWayBinding()
    {
        // Arrange
        using var model = new BindableReactiveProperty<DateTimeOffset?>(DateTimeOffset.UnixEpoch);
        var picker = new DatePickerForDateTimeOffset { DisplayFormat = "O" };
        picker.Bind(
            DatePickerForDateTimeOffset.ValueProperty,
            new Binding(nameof(model.Value)) { Source = model }
        );
        using var scene = new DatePickerTestScene(picker);
        scene.Enter("2026-04-14");

        // Act
        picker.Clear();
        var cleared = model.Value;
        model.Value = DateTimeOffset.UnixEpoch;

        // Assert
        Assert.Null(cleared);
        Assert.Equal("1970-01-01", scene.Input.Text);
    }
}
