using Asv.Modeling;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class PropertyCalendarDatePickerReactiveTest
{
    private static readonly DateTime LeapDay = new(2024, 2, 29);

    [AvaloniaTheory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void SelectedDate_WithInitialDisplayBounds_ShowsOnlyAllowedDates(
        int offset,
        bool visible
    )
    {
        // Arrange
        var initial = LeapDay.AddDays(offset).AddHours(14);
        using var model = new ReactiveProperty<DateTime?>(initial);

        // Act
        using var property = new PropertyCalendarDatePickerReactive("date", model)
        {
            DisplayDateStart = LeapDay,
            DisplayDateEnd = LeapDay,
        };

        // Assert
        Assert.Equal(visible ? initial : null, property.SelectedDate);
        Assert.True(property.IsSync);
        Assert.Equal(initial, model.Value);
    }

    [AvaloniaFact]
    public async Task Model_BackgroundClear_UpdatesViewOnDispatcherWithoutPublishing()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>(LeapDay);
        using var property = new PropertyCalendarDatePickerReactive("date", model);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        var changes = new List<bool>();
        using var subscription = property
            .Value.Skip(1)
            .Subscribe(_ => changes.Add(Dispatcher.UIThread.CheckAccess()));

        // Act
        await Task.Run(() => model.Value = null, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Equal([true], changes);
        Assert.Null(property.Value.Value);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void SelectedDate_WithExistingTime_NotifiesRawSelectionWithoutCommitting()
    {
        // Arrange
        var original = DateTime.SpecifyKind(LeapDay.AddHours(14), DateTimeKind.Local);
        var selected = LeapDay.AddDays(1);
        using var model = new ReactiveProperty<DateTime?>(original);
        using var property = new PropertyCalendarDatePickerReactive("date", model);
        var changes = new List<DateTime?>();
        property.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(property.SelectedDate))
            {
                changes.Add(property.SelectedDate);
            }
        };

        // Act
        property.SelectedDate = selected;

        // Assert
        Assert.Equal(original, model.Value);
        Assert.Equal([selected], changes);
        Assert.Equal(selected.Kind, property.SelectedDate?.Kind);
        Assert.False(property.IsSync);
    }

    [AvaloniaFact]
    public void SelectedDate_WithSameDayAtMidnight_KeepsEditorInSync()
    {
        // Arrange
        var original = LeapDay.AddHours(14);
        using var model = new ReactiveProperty<DateTime?>(original);
        using var property = new PropertyCalendarDatePickerReactive("date", model);

        // Act
        property.SelectedDate = LeapDay;

        // Assert
        Assert.True(property.IsSync);
        Assert.Equal(LeapDay, property.SelectedDate);
        Assert.Equal(original, model.Value);
    }

    [AvaloniaFact]
    public async Task ApplyFromUser_WithMultipleSelections_RecordsOnlyFinalDay()
    {
        // Arrange
        var original = DateTime.SpecifyKind(LeapDay.AddHours(14).AddTicks(1), DateTimeKind.Utc);
        using var model = new ReactiveProperty<DateTime?>(original);
        using var property = new PropertyCalendarDatePickerReactive("date", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        property.SelectedDate = LeapDay.AddDays(1);
        property.SelectedDate = LeapDay.AddDays(2);
        var before = model.Value;

        // Act
        property.ApplyFromUser();
        property.ApplyFromUser();
        var committed = model.Value;
        await history.UndoAsync(TestContext.Current.CancellationToken);
        var restored = property.SelectedDate;
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(original, before);
        Assert.Equal(original.AddDays(2), committed);
        Assert.Equal(original.Kind, committed?.Kind);
        Assert.Equal(original, restored);
        Assert.Equal(original.Kind, restored?.Kind);
        Assert.Equal(committed, property.SelectedDate);
        Assert.Equal(original.Kind, property.SelectedDate?.Kind);
        Assert.True(property.IsSync);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public void Model_DuringDraft_ReplacesStaleSelectionWithoutPublishing()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>(LeapDay);
        using var property = new PropertyCalendarDatePickerReactive("date", model);
        property.SelectedDate = null;
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        model.Value = LeapDay.AddDays(1);
        property.ApplyFromUser();

        // Assert
        Assert.Equal(LeapDay.AddDays(1), model.Value);
        Assert.Equal(model.Value, property.SelectedDate);
        Assert.True(property.IsSync);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void ApplyFromUser_WithQueuedModelChange_DiscardsStaleDraft()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>(LeapDay);
        using var property = new PropertyCalendarDatePickerReactive("date", model);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        property.SelectedDate = LeapDay.AddDays(1);
        var worker = new Thread(() => model.Value = LeapDay.AddDays(2));
        worker.Start();
        worker.Join();

        // Act
        property.ApplyFromUser();
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Equal(LeapDay.AddDays(2), model.Value);
        Assert.Equal(model.Value, property.SelectedDate);
        Assert.True(property.IsSync);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void Value_WithSharedEditors_SynchronizesAndPublishesOnce()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>();
        using var editor = new PropertyEditorViewModel("editor");
        var first = new PropertyCalendarDatePickerReactive("first", model);
        var second = new PropertyCalendarDatePickerReactive("second", model);
        editor.ItemsSource.Add(first);
        editor.ItemsSource.Add(second);
        var publications = 0;
        using var subscription = editor.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        second.Value.Value = LeapDay;

        // Assert
        Assert.Equal(LeapDay, model.Value);
        Assert.Equal(LeapDay, first.Value.Value);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public async Task Undo_AfterSelectingDate_RestoresEmptySelectionWithoutPublishing()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>();
        using var property = new PropertyCalendarDatePickerReactive("date", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var publications = 0;
        using var subscription = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        property.Value.Value = LeapDay;

        // Act
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(model.Value);
        Assert.Null(property.Value.Value);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public async Task Redo_AfterUndoingSelection_RestoresDateAndKind()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>();
        using var property = new PropertyCalendarDatePickerReactive("date", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var publications = 0;
        using var subscription = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        property.Value.Value = LeapDay;
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Act
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(LeapDay, model.Value);
        Assert.Equal(DateTimeKind.Unspecified, model.Value?.Kind);
        Assert.Equal(LeapDay, property.Value.Value);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public void Value_WithUndoDisabled_ClearsModelWithoutPublishing()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>(LeapDay);
        using var property = new PropertyCalendarDatePickerReactive(
            "date",
            model,
            enableUndo: false
        );
        var publications = 0;
        using var subscription = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        property.Value.Value = null;

        // Assert
        Assert.Null(model.Value);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void Model_WithRecoverableError_ExposesErrorMessage()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>();
        using var property = new PropertyCalendarDatePickerReactive("date", model);

        // Act
        model.OnErrorResume(new InvalidOperationException("Date unavailable"));

        // Assert
        Assert.Equal("Date unavailable", property.ErrorMessage);
    }

    [AvaloniaFact]
    public void Model_AfterRecoverableError_ClearsErrorOnNextValue()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>();
        using var property = new PropertyCalendarDatePickerReactive("date", model);
        model.OnErrorResume(new InvalidOperationException("Date unavailable"));

        // Act
        model.Value = LeapDay;

        // Assert
        Assert.Null(property.ErrorMessage);
        Assert.Equal(LeapDay, property.Value.Value);
    }
}
