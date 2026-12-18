using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Microsoft.Extensions.Time.Testing;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class DatePickerRelativeDisplayTest
{
    private static readonly DateOnly Today = new(2026, 4, 14);

    [AvaloniaTheory]
    [InlineData("ru-RU", -2, "12.04.2026")]
    [InlineData("ru-RU", -1, "Вчера")]
    [InlineData("ru-RU", 0, "Сегодня")]
    [InlineData("ru-RU", 1, "Завтра")]
    [InlineData("ru-RU", 2, "16.04.2026")]
    [InlineData("en-US", -1, "Yesterday")]
    [InlineData("en-US", 0, "Today")]
    [InlineData("en-US", 1, "Tomorrow")]
    public void Toggle_WithFullDate_ChangesOnlyThisField(string culture, int days, string expected)
    {
        // Arrange
        var picker = new DatePickerForDateOnly
        {
            Clock = BeforeMidnight(),
            Culture = new CultureInfo(culture),
            Value = Today.AddDays(days),
            DisplayFormat = "dd.MM.yyyy",
        };
        using var scene = new DatePickerTestScene(picker);
        var initial = scene.Input.Text;

        // Act
        picker.UseRelativeDates = true;
        var label = scene.Input.Text;
        picker.UseRelativeDates = false;

        // Assert
        Assert.Equal(
            Today.AddDays(days).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
            initial
        );
        Assert.Equal(expected, label);
        Assert.Equal(initial, scene.Input.Text);
        Assert.Equal(Today.AddDays(days), picker.Value);
    }

    [AvaloniaFact]
    public void Midnight_WithBoundValue_RefreshesWithoutWritingToModel()
    {
        // Arrange
        var clock = BeforeMidnight();
        using var model = new BindableReactiveProperty<DateOnly?>(Today.AddDays(1));
        var picker = new DatePickerForDateOnly
        {
            Clock = clock,
            DataContext = model,
            UseRelativeDates = true,
            Culture = CultureInfo.InvariantCulture,
            DisplayFormat = "yyyy-MM-dd",
        };
        picker.Bind(DatePickerForDateOnly.ValueProperty, new Binding(nameof(model.Value)));
        using var scene = new DatePickerTestScene(picker);
        var changes = new List<DateOnly?>();
        using var subscription = model.Skip(1).Subscribe(changes.Add);
        var labels = new List<string?> { scene.Input.Text };

        // Act
        foreach (
            var elapsed in new[]
            {
                TimeSpan.FromSeconds(1),
                TimeSpan.FromDays(1),
                TimeSpan.FromDays(1),
            }
        )
        {
            clock.Advance(elapsed);
            scene.Flush();
            labels.Add(scene.Input.Text);
        }

        // Assert
        Assert.Equal(["Tomorrow", "Today", "Yesterday", "2026-04-15"], labels);
        Assert.Empty(changes);
    }

    [AvaloniaFact]
    public void Midnight_WhileEditing_PreservesPendingTextAndExactFormat()
    {
        // Arrange
        var clock = BeforeMidnight();
        var original = new DateTime(2026, 4, 14, 17, 21, 0, DateTimeKind.Utc);
        var picker = new DatePickerForDateTime
        {
            Value = original,
            Culture = CultureInfo.InvariantCulture,
            Clock = clock,
            UseRelativeDates = true,
            InputMode = DateInputMode.TextOnly,
            EditFormat = "dd.MM.yyyy",
        };
        using var scene = new DatePickerTestScene(picker);
        var label = scene.Input.Text;
        scene.Input.Focus();
        var editing = scene.Input.Text;
        scene.Input.SelectAll();
        scene.Window.KeyTextInput("16.04.");

        // Act
        clock.Advance(TimeSpan.FromSeconds(1));
        scene.Flush();
        var draft = scene.Input.Text;
        picker.UseRelativeDates = false;

        // Assert
        Assert.Equal("Today", label);
        Assert.Equal("14.04.2026", editing);
        Assert.Equal("16.04.", draft);
        Assert.Equal(draft, scene.Input.Text);
        Assert.Equal(original, picker.Value);
        Assert.Equal(DateTimeKind.Utc, picker.Value?.Kind);
    }

    [AvaloniaFact]
    public void Midnight_AfterInvalidInput_PreservesValidationError()
    {
        // Arrange
        var clock = BeforeMidnight();
        var picker = new DatePickerForDateOnly
        {
            Clock = clock,
            UseRelativeDates = true,
            Value = Today,
        };
        using var scene = new DatePickerTestScene(picker);
        scene.Enter("invalid");
        scene.Window.FocusManager?.Focus(null);

        // Act
        clock.Advance(TimeSpan.FromSeconds(1));
        scene.Flush();

        // Assert
        Assert.False(scene.Input.IsFocused);
        Assert.True(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.Equal("invalid", scene.Input.Text);
        Assert.Equal(Today, picker.Value);
    }

    [AvaloniaFact]
    public void Format_WithPartialDateOrConverter_KeepsExplicitRepresentation()
    {
        // Arrange
        var picker = new DatePickerForDateOnly
        {
            Clock = BeforeMidnight(),
            Culture = CultureInfo.InvariantCulture,
            Parts = DateParts.MonthYear,
            DisplayFormat = "MMMM yyyy",
            UseRelativeDates = true,
            Value = Today,
        };
        using var scene = new DatePickerTestScene(picker);

        // Act
        var partial = scene.Input.Text;
        picker.Parts = DateParts.All;
        picker.TextConverter = new FuncValueConverter<DateOnly, string>(_ => "Custom");

        // Assert
        Assert.Equal("April 2026", partial);
        Assert.Equal("Custom", scene.Input.Text);
    }

    [AvaloniaFact]
    public void Reattach_AfterMidnight_RefreshesWithoutAnotherModelNotification()
    {
        // Arrange
        var clock = BeforeMidnight();
        var picker = new DatePickerForDateOnly
        {
            Value = Today,
            Clock = clock,
            UseRelativeDates = true,
            Culture = CultureInfo.InvariantCulture,
            InputMode = DateInputMode.PickerOnly,
        };
        using var scene = new DatePickerTestScene(picker);
        var input = scene.Input;

        // Act
        scene.Window.Content = null;
        scene.Flush();
        clock.Advance(TimeSpan.FromSeconds(1));
        scene.Flush();
        var detached = input.Text;
        scene.Window.Content = picker;
        scene.Flush();

        // Assert
        Assert.Equal("Today", detached);
        Assert.Equal("Yesterday", scene.Input.Text);
        Assert.Equal(Today, picker.Value);
    }

    [AvaloniaFact]
    public void Focus_WithRelativeDate_UsesDisplayFormatUntilFocusLeaves()
    {
        // Arrange
        var picker = new DatePickerForDateOnly
        {
            Clock = BeforeMidnight(),
            UseRelativeDates = true,
            Culture = CultureInfo.InvariantCulture,
            Value = Today,
            DisplayFormat = "dd.MM.yyyy",
        };
        using var scene = new DatePickerTestScene(picker);

        // Act
        scene.Input.Focus();
        var editing = scene.Input.Text;
        scene.Enter("15.04.2026");
        var confirmed = scene.Input.Text;
        scene.Window.FocusManager?.Focus(null);

        // Assert
        Assert.Equal("14.04.2026", editing);
        Assert.Equal("15.04.2026", confirmed);
        Assert.Equal("Tomorrow", scene.Input.Text);
        Assert.Equal(Today.AddDays(1), picker.Value);
    }

    [AvaloniaFact]
    public void Format_WithDefaultOnly_LeavesFieldEmpty()
    {
        // Arrange
        var picker = new DatePickerForDateOnly
        {
            DefaultValue = Today,
            Clock = BeforeMidnight(),
            UseRelativeDates = true,
        };

        // Act
        using var scene = new DatePickerTestScene(picker);

        // Assert
        Assert.True(string.IsNullOrEmpty(scene.Input.Text));
        Assert.Null(picker.Value);
    }

    [AvaloniaFact]
    public void Midnight_WithDifferentStoredOffset_UsesTheSystemDayAndKeepsTheStoredDate()
    {
        // Arrange
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 4, 14, 19, 30, 0, TimeSpan.Zero));
        clock.SetLocalTimeZone(
            TimeZoneInfo.CreateCustomTimeZone("UTC+03", TimeSpan.FromHours(3), "UTC+03", "UTC+03")
        );
        var original = new DateTimeOffset(2026, 4, 15, 4, 30, 0, TimeSpan.FromHours(9));
        var picker = new DatePickerForDateTimeOffset
        {
            Value = original,
            Clock = clock,
            Culture = new CultureInfo("ru-RU"),
            UseRelativeDates = true,
            DisplayFormat = "dd.MM.yyyy",
        };
        using var scene = new DatePickerTestScene(picker);

        // Act
        clock.Advance(TimeSpan.FromMinutes(89));
        scene.Flush();
        var before = scene.Input.Text;
        clock.Advance(TimeSpan.FromMinutes(1));
        scene.Flush();
        var after = scene.Input.Text;
        scene.Input.Focus();

        // Assert
        Assert.Equal("Завтра", before);
        Assert.Equal("Сегодня", after);
        Assert.Equal("15.04.2026", scene.Input.Text);
        Assert.True(original.EqualsExact(picker.Value.GetValueOrDefault()));
    }

    [AvaloniaTheory]
    [InlineData(3, 8, 5, 23)]
    [InlineData(11, 1, 4, 25)]
    public void Midnight_OnDaylightSavingTransition_FollowsLocalMidnight(
        int month,
        int day,
        int utcHour,
        int hours
    )
    {
        // Arrange
        var clock = new FakeTimeProvider(
            new DateTimeOffset(2026, month, day, utcHour, 0, 0, TimeSpan.Zero)
        );
        clock.SetLocalTimeZone(TimeZoneInfo.FindSystemTimeZoneById("America/New_York"));
        var picker = new DatePickerForDateOnly
        {
            Value = new DateOnly(2026, month, day),
            Clock = clock,
            Culture = CultureInfo.InvariantCulture,
            UseRelativeDates = true,
        };
        using var scene = new DatePickerTestScene(picker);

        // Act
        clock.Advance(TimeSpan.FromHours(hours) - TimeSpan.FromSeconds(1));
        scene.Flush();
        var before = scene.Input.Text;
        clock.Advance(TimeSpan.FromSeconds(1));
        scene.Flush();

        // Assert
        Assert.Equal("Today", before);
        Assert.Equal("Yesterday", scene.Input.Text);
    }

    private static FakeTimeProvider BeforeMidnight() =>
        new(new DateTimeOffset(2026, 4, 14, 23, 59, 59, TimeSpan.Zero));
}
