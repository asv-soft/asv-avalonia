using System.Globalization;
using Avalonia;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class DatePickerForDateTimeTest
{
    [AvaloniaFact]
    public void DefaultValue_WithNewKind_LeavesAcceptedYearUnchangedAndNotifiesOnce()
    {
        // Arrange
        var original = new DateTime(2026, 4, 14, 10, 15, 0, DateTimeKind.Local);
        var picker = new DatePickerForDateTime
        {
            DefaultValue = original,
            Parts = DateParts.Year,
            Culture = CultureInfo.InvariantCulture,
            InputMode = DateInputMode.TextOnly,
        };
        using var scene = new DatePickerTestScene(picker);
        var changes = 0;
        using var subscription = picker
            .GetPropertyChangedObservable(DatePickerForDateTime.DefaultValueProperty)
            .ToObservable()
            .Subscribe(_ => changes++);
        scene.Input.Focus();
        scene.Window.KeyTextInput("2030");
        Assert.Equal(original.AddYears(4), picker.Value, DatePickerComparers.DateTime);

        // Act
        var latest = DateTime.SpecifyKind(original, DateTimeKind.Utc);
        picker.DefaultValue = latest;
        picker.DefaultValue = latest;
        scene.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        scene.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);

        // Assert
        Assert.Equal(original.AddYears(4), picker.Value, DatePickerComparers.DateTime);
        Assert.Equal(latest, picker.DefaultValue, DatePickerComparers.DateTime);
        Assert.Equal(1, changes);
    }

    [AvaloniaFact]
    public void Enter_AfterContextSwitchWithEqualTicks_PreservesNewKind()
    {
        // Arrange
        var original = new DateTime(2024, 4, 14, 15, 30, 0, DateTimeKind.Utc).AddTicks(1);
        using var first = new BindableReactiveProperty<DateTime?>(original);
        using var second = new BindableReactiveProperty<DateTime?>(
            DateTime.SpecifyKind(original, DateTimeKind.Local)
        );
        var picker = new DatePickerForDateTime
        {
            DataContext = first,
            Parts = DateParts.Year,
            Culture = CultureInfo.InvariantCulture,
        };
        picker.Bind(DatePickerForDateTime.ValueProperty, new Binding(nameof(first.Value)));
        using var scene = new DatePickerTestScene(picker);

        // Act
        picker.DataContext = second;
        scene.Enter("2025");

        // Assert
        Assert.Equal(original, first.Value);
        Assert.Equal(DateTimeKind.Utc, first.Value?.Kind);
        Assert.Equal(original.AddYears(1).Ticks, second.Value?.Ticks);
        Assert.Equal(DateTimeKind.Local, second.Value?.Kind);
    }

    [AvaloniaTheory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Enter_WithBoundValue_PreservesTimeAndKind(DateTimeKind kind)
    {
        // Arrange
        var original = new DateTime(2026, 4, 14, 15, 30, 27, kind).AddTicks(1234567);
        using var model = new BindableReactiveProperty<DateTime?>(original);
        var picker = new DatePickerForDateTime
        {
            Parts = DateParts.Year,
            Culture = CultureInfo.InvariantCulture,
            DefaultValue = DateTime.UnixEpoch,
        };
        picker.Bind(
            DatePickerForDateTime.ValueProperty,
            new Binding(nameof(model.Value)) { Source = model }
        );
        using var scene = new DatePickerTestScene(picker);

        // Act
        scene.Enter("2030");

        // Assert
        var result = model.Value;
        ArgumentNullException.ThrowIfNull(result);
        Assert.Equal(original.AddYears(4).Ticks, result.Value.Ticks);
        Assert.Equal(kind, result.Value.Kind);
    }

    [AvaloniaFact]
    public void Enter_WithEmptyValue_UsesDefaultTimeKindAndHiddenParts()
    {
        // Arrange
        var fallback = new DateTime(2024, 2, 29, 8, 45, 17, DateTimeKind.Utc).AddTicks(1);
        var picker = new DatePickerForDateTime
        {
            DefaultValue = fallback,
            Parts = DateParts.Year,
            Culture = CultureInfo.InvariantCulture,
        };
        using var scene = new DatePickerTestScene(picker);
        var empty = scene.Input.Text;

        // Act
        scene.Enter("2028");

        // Assert
        Assert.True(string.IsNullOrEmpty(empty));
        Assert.Equal(fallback.AddYears(4), picker.Value);
        Assert.Equal(DateTimeKind.Utc, picker.Value?.Kind);
    }

    [AvaloniaFact]
    public void Enter_WithoutValueOrDefault_UsesUnspecifiedMidnight()
    {
        // Arrange
        var picker = new DatePickerForDateTime { EditFormat = "O" };
        using var scene = new DatePickerTestScene(picker);

        // Act
        scene.Enter("2026-04-14");

        // Assert
        Assert.Equal(new DateTime(2026, 4, 14), picker.Value);
        Assert.Equal(DateTimeKind.Unspecified, picker.Value?.Kind);
    }

    [AvaloniaFact]
    public void Enter_AfterKindOnlyChange_PreservesLatestKind()
    {
        // Arrange
        var picker = new DatePickerForDateTime { Value = DateTime.UnixEpoch, EditFormat = "O" };
        using var scene = new DatePickerTestScene(picker);

        // Act
        picker.Value = DateTime.SpecifyKind(DateTime.UnixEpoch, DateTimeKind.Local);
        scene.Enter("2026-04-14");

        // Assert
        Assert.Equal(DateTimeKind.Local, picker.Value?.Kind);
    }
}
