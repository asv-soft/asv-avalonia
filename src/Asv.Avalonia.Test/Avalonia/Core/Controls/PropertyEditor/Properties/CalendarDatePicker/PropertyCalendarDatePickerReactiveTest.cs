using Asv.Modeling;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class PropertyCalendarDatePickerReactiveTest
{
    private static readonly DateTime LeapDay = new(2024, 2, 29);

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
