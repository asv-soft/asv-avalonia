/*
using Asv.Modeling;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class HistoricalDatePickerTest
{
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Enter_WhenModelLimitsYear_RecordsAcceptedYearOnce(bool normalizeFirst)
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(2026);
        var attempts = 0;
        using var before = normalizeFirst ? LimitYear() : null;
        using var property = HistoricalDatePickerProperty.Create("year", model);
        using var after = normalizeFirst ? null : LimitYear();
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var picker = new DatePartPicker { Part = DatePart.Year };
        HistoricalDatePicker.SetProperty(picker, property);
        using var scene = new DatePickerTestScene(picker);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        scene.Input.Focus();
        scene.Input.SelectAll();
        scene.Window.KeyTextInput("2031");
        Assert.Equal(1, attempts);
        Assert.Equal(2030, picker.Value);
        scene.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        scene.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        var edited = (model.Value, property.ViewValue.Value, picker.Value, scene.Input.Text);
        await history.UndoAsync(TestContext.Current.CancellationToken);
        var restored = picker.Value;
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(1, attempts);
        Assert.Equal((2030, 2030, 2030, "2030"), edited);
        Assert.Equal(2026, restored);
        Assert.Equal(2030, model.Value);
        Assert.Equal(2030, picker.Value);
        Assert.Equal(1, publications);

        IDisposable LimitYear() =>
            model
                .Where(year => year > 2030)
                .Subscribe(_ =>
                {
                    if (++attempts <= 8)
                    {
                        model.Value = 2030;
                    }
                });
    }

    [AvaloniaFact]
    public async Task TypeYear_RecordsEachValidNumberWithoutReformattingOrRepeatingOnEnter()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(2026);
        using var property = HistoricalDatePickerProperty.Create("year", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var picker = new DatePartPicker { Part = DatePart.Year };
        HistoricalDatePicker.SetProperty(picker, property);
        using var scene = new DatePickerTestScene(picker);
        var changes = new List<int?>();
        using var subscription = model.Skip(1).Subscribe(changes.Add);
        scene.Input.Focus();
        scene.Input.SelectAll();

        // Act
        foreach (var digit in "2030")
        {
            scene.Window.KeyTextInput(digit.ToString());
        }
        var typed = (model.Value, scene.Input.Text);
        scene.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        scene.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        await history.UndoAsync(TestContext.Current.CancellationToken);
        var undone = (model.Value, scene.Input.Text);
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal((2030, "2030"), typed);
        Assert.Equal((203, "0203"), undone);
        Assert.Equal([2, 20, 203, 2030, 203, 2030], changes);
    }

    [AvaloniaFact]
    public void TypeDate_IgnoresIncompleteInputAndAppliesValidTextAndDeletionImmediately()
    {
        // Arrange
        var initial = new DateOnly(2026, 4, 15);
        using var model = new ReactiveProperty<DateOnly?>(initial);
        using var property = HistoricalDatePickerProperty.Create("date", model);
        var picker = new DatePickerForDateOnly { DisplayFormat = "O" };
        HistoricalDatePicker.SetProperty(picker, property);
        using var scene = new DatePickerTestScene(picker);
        scene.Input.Focus();
        scene.Input.SelectAll();

        // Act
        scene.Window.KeyTextInput("2026-04-1");
        var incomplete = model.Value;
        scene.Window.KeyTextInput("6");
        var complete = model.Value;
        scene.Input.SelectAll();
        scene.Window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
        scene.Window.KeyRelease(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);

        // Assert
        Assert.Equal(initial, incomplete);
        Assert.Equal(initial.AddDays(1), complete);
        Assert.Null(model.Value);
    }

    [AvaloniaFact]
    public async Task Enter_AfterModelChangesDuringInput_DoesNotReplayEarlierInput()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = HistoricalDatePickerProperty.Create("day", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var picker = new DatePartPicker();
        HistoricalDatePicker.SetProperty(picker, property);
        using var scene = new DatePickerTestScene(picker);
        scene.Input.Focus();
        scene.Input.SelectAll();
        scene.Window.KeyTextInput("16");
        Assert.Equal(16, model.Value);

        // Act
        model.Value = 17;
        scene.Input.RaiseEvent(
            new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter }
        );
        scene.Flush();
        var edited = (model.Value, scene.Input.Text);
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal((17, "17"), edited);
        Assert.Equal(15, model.Value);
        Assert.Equal("15", scene.Input.Text);
    }

    [AvaloniaFact]
    public async Task TypeYear_AfterModelUpdate_AppliesImmediatelyToLatestTimestampAndHistory()
    {
        // Arrange
        var initial = new DateTimeOffset(2026, 4, 15, 1, 30, 0, TimeSpan.FromHours(3));
        var latest = new DateTimeOffset(2026, 5, 25, 16, 45, 0, TimeSpan.Zero).AddTicks(1);
        using var model = new ReactiveProperty<DateTimeOffset?>(initial);
        using var property = HistoricalDatePickerProperty.Create("date", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var picker = new DatePickerForDateTimeOffset { Parts = DateParts.Year };
        HistoricalDatePicker.SetProperty(picker, property);
        using var scene = new DatePickerTestScene(picker);
        var other = new TextBox();
        scene.Window.Content = null;
        scene.Window.Content = new StackPanel { Children = { picker, other } };
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        scene.Input.Focus();
        model.Value = latest;
        scene.Input.SelectAll();

        // Act
        scene.Window.KeyTextInput("2030");
        var edited = model.Value;
        other.Focus();
        await history.UndoAsync(TestContext.Current.CancellationToken);
        var restored = model.Value;
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(latest.AddYears(4), edited, DatePickerComparers.DateTimeOffset);
        Assert.Equal(latest, restored, DatePickerComparers.DateTimeOffset);
        Assert.Equal(edited, model.Value, DatePickerComparers.DateTimeOffset);
        Assert.Equal(edited, picker.Value, DatePickerComparers.DateTimeOffset);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public void Enter_AfterModelChangesToLeapDay_RejectsImpossibleYearWithoutHistory()
    {
        // Arrange
        var latest = new DateOnly(2028, 2, 29);
        using var model = new ReactiveProperty<DateOnly?>(new DateOnly(2026, 4, 15));
        using var property = HistoricalDatePickerProperty.Create("date", model);
        var picker = new DatePickerForDateOnly { Parts = DateParts.Year };
        HistoricalDatePicker.SetProperty(picker, property);
        using var scene = new DatePickerTestScene(picker);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        scene.Input.Focus();
        model.Value = latest;
        scene.Input.SelectAll();

        // Act
        scene.Window.KeyTextInput("2030");
        scene.Input.RaiseEvent(
            new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter }
        );
        scene.Flush();

        // Assert
        Assert.Equal(latest, model.Value);
        Assert.Equal(latest, picker.Value);
        Assert.Equal("2030", scene.Input.Text);
        Assert.True(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.Equal(0, publications);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UndoAndRedo_WithInvalidDate_RefreshInputOnlyWhenModelChanges(
        bool alreadyRestored
    )
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>(new DateOnly(2026, 4, 15));
        using var property = HistoricalDatePickerProperty.Create("date", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var picker = new DatePickerForDateOnly { DisplayFormat = "O" };
        HistoricalDatePicker.SetProperty(picker, property);
        using var scene = new DatePickerTestScene(picker);
        scene.Enter("2026-04-16");
        if (alreadyRestored)
        {
            model.Value = new DateOnly(2026, 4, 15);
        }
        scene.Enter("2026-04-31");
        Assert.True(DataValidationErrors.GetHasErrors(scene.Input));

        // Act
        await history.UndoAsync(TestContext.Current.CancellationToken);
        var undone = (scene.Input.Text, DataValidationErrors.GetHasErrors(scene.Input));
        if (alreadyRestored)
        {
            model.Value = new DateOnly(2026, 4, 16);
        }
        scene.Input.SelectAll();
        scene.Window.KeyTextInput("2026-04-");
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(alreadyRestored ? ("2026-04-31", true) : ("2026-04-15", false), undone);
        Assert.Equal(alreadyRestored ? "2026-04-" : "2026-04-16", scene.Input.Text);
        Assert.Equal(new DateOnly(2026, 4, 16), model.Value);
        Assert.True(scene.Input.IsFocused);
        scene.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        scene.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Assert.Equal("2026-04-16", scene.Input.Text);
        Assert.False(DataValidationErrors.GetHasErrors(scene.Input));
    }

    [AvaloniaFact]
    public async Task Enter_WithSharedDate_CommitsOnceAndRefreshesBothPickersOnUndo()
    {
        // Arrange
        var initial = new DateOnly(2026, 4, 14);
        using var model = new ReactiveProperty<DateOnly?>(initial);
        using var property = HistoricalDatePickerProperty.Create("date", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var picker = new DatePickerForDateOnly { DisplayFormat = "O" };
        var other = new DatePickerForDateOnly { Parts = DateParts.Year, DisplayFormat = "yyyy" };
        HistoricalDatePicker.SetProperty(picker, property);
        HistoricalDatePicker.SetProperty(other, property);
        using var scene = new DatePickerTestScene(picker);
        scene.Window.Content = null;
        scene.Window.Content = new StackPanel { Children = { picker, other } };
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        scene.Enter("2026-05-15");
        var edited = other.Value;
        scene.Enter("invalid");
        var year = other.GetTemplateDescendants().OfType<TextBox>().Single();
        year.Focus();
        year.SelectAll();
        scene.Window.KeyTextInput("invalid year");
        var inputs = (scene.Input.Text, year.Text, model.Value);
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new DateOnly(2026, 5, 15), edited);
        Assert.Equal(("invalid", "invalid year", edited), inputs);
        Assert.Equal("2026-04-14", scene.Input.Text);
        Assert.False(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.Equal("2026", year.Text);
        Assert.Equal(initial, picker.Value);
        Assert.Equal(initial, other.Value);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public async Task Clear_WithNumericYear_RoundTripsNullWithoutExtraHistory()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(2026);
        using var property = HistoricalDatePickerProperty.Create("year", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var picker = new DatePartPicker { Part = DatePart.Year };
        HistoricalDatePicker.SetProperty(picker, property);
        using var scene = new DatePickerTestScene(picker);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        picker.Clear();
        var cleared = model.Value;
        await history.UndoAsync(TestContext.Current.CancellationToken);
        var restored = picker.Value;
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(cleared);
        Assert.Equal(2026, restored);
        Assert.Null(model.Value);
        Assert.Null(picker.Value);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public void Enter_AfterExternalOffsetChange_PreservesLatestTimeAndOffset()
    {
        // Arrange
        var initial = new DateTimeOffset(2024, 3, 1, 0, 15, 0, TimeSpan.FromHours(14)).AddTicks(1);
        using var model = new ReactiveProperty<DateTimeOffset?>(initial);
        using var property = HistoricalDatePickerProperty.Create("date", model);
        var picker = new DatePickerForDateTimeOffset { DisplayFormat = "O" };
        HistoricalDatePicker.SetProperty(picker, property);
        using var scene = new DatePickerTestScene(picker);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        model.OnNext(initial.ToUniversalTime());
        var text = scene.Input.Text;
        scene.Enter("2024-03-01");

        // Assert
        Assert.Equal("2024-02-29", text);
        Assert.Equal(
            initial.ToUniversalTime().AddDays(1),
            model.Value,
            DatePickerComparers.DateTimeOffset
        );
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public async Task Enter_WithValidTimeOnFirstDay_RoundTripsTheFullTimestamp()
    {
        // Arrange
        var initial = new DateTimeOffset(2024, 3, 1, 15, 15, 0, TimeSpan.FromHours(14)).AddTicks(1);
        using var model = new ReactiveProperty<DateTimeOffset?>(initial);
        using var property = HistoricalDatePickerProperty.Create("date", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var picker = new DatePickerForDateTimeOffset { DisplayFormat = "O" };
        HistoricalDatePicker.SetProperty(picker, property);
        using var scene = new DatePickerTestScene(picker);

        // Act
        scene.Enter("0001-01-01");
        var edited = model.Value;
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(initial.TimeOfDay.Ticks, edited?.Ticks);
        Assert.Equal(initial.Offset, edited?.Offset);
        Assert.Equal(initial, picker.Value, DatePickerComparers.DateTimeOffset);
    }

    [AvaloniaFact]
    public void SetProperty_WhenRemoved_ClearsPickerWithoutClearingModel()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(2026);
        using var property = HistoricalDatePickerProperty.Create("year", model);
        var picker = new DatePartPicker { Part = DatePart.Year, IsClearable = false };
        HistoricalDatePicker.SetProperty(picker, property);
        using var scene = new DatePickerTestScene(picker);

        // Act
        HistoricalDatePicker.SetProperty(picker, null);
        var original = model.Value;
        model.Value = 2027;

        // Assert
        Assert.Equal(2026, original);
        Assert.Null(picker.Value);
    }

    [AvaloniaFact]
    public void Enter_AfterPropertyReplacement_IgnoresPreviousModelAndDraft()
    {
        // Arrange
        var initial = new DateTime(2026, 4, 14, 15, 30, 0, DateTimeKind.Utc);
        using var first = new ReactiveProperty<DateTime?>(initial);
        using var second = new ReactiveProperty<DateTime?>(initial);
        using var previous = HistoricalDatePickerProperty.Create("first", first);
        using var current = HistoricalDatePickerProperty.Create("second", second);
        var picker = new DatePickerForDateTime { DisplayFormat = "O" };
        using var source = new BindableReactiveProperty<IViewModel?>(previous);
        picker.Bind(
            HistoricalDatePicker.PropertyProperty,
            new Binding(nameof(source.Value)) { Source = source }
        );
        using var scene = new DatePickerTestScene(picker);
        scene.Input.Focus();
        scene.Input.SelectAll();
        scene.Window.KeyTextInput("2026-04-15");

        // Act
        source.Value = current;
        first.Value = initial.AddDays(2);
        scene.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        scene.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        var afterSwitch = second.Value;
        scene.Enter("2026-04-17");

        // Assert
        Assert.Equal(initial, afterSwitch);
        Assert.Equal(initial.AddDays(2), first.Value);
        Assert.Equal(initial.AddDays(3), second.Value, DatePickerComparers.DateTime);
    }

    [AvaloniaFact]
    public void Attach_AfterDetaching_ResumesFromCurrentModelWithoutStaleWrites()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(2024);
        using var property = HistoricalDatePickerProperty.Create("year", model);
        var picker = new DatePartPicker { Part = DatePart.Year };
        HistoricalDatePicker.SetProperty(picker, property);
        using var scene = new DatePickerTestScene(picker);

        // Act
        scene.Window.Content = null;
        model.Value = 2025;
        var detached = picker.Value;
        picker.Value = 2026;
        scene.Window.Content = picker;

        // Assert
        Assert.Equal(2024, detached);
        Assert.Equal(2025, model.Value);
        Assert.Equal(2025, picker.Value);
    }
}
*/
