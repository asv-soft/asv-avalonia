using Asv.Modeling;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class PropertyDatePickerReactiveTest
{
    private static readonly DateTimeOffset LeapDay = new(
        new DateTime(2024, 2, 29),
        TimeSpan.FromHours(14)
    );

    [AvaloniaFact]
    public void Constructor_WithInitialDate_PopulatesValue()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>(LeapDay);

        // Act
        using var property = new PropertyDatePickerReactive("date", model);

        // Assert
        Assert.Equal(LeapDay, property.Value.Value);
    }

    [AvaloniaFact]
    public void Model_WithSharedEditors_ClearsBothWithoutPublishing()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>(LeapDay);
        using var editor = new PropertyEditorViewModel("editor");
        var (first, second) = AddEditors(editor, model);
        var publications = 0;
        using var subscription = editor.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        model.Value = null;

        // Assert
        Assert.Null(first.Value.Value);
        Assert.Null(second.Value.Value);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void Value_WithSharedEditors_SynchronizesAndPublishesOnce()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var editor = new PropertyEditorViewModel("editor");
        var (first, second) = AddEditors(editor, model);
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
    public async Task Undo_WithSharedEditors_ClearsBothWithoutPublishing()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var editor = new PropertyEditorViewModel("editor");
        var (first, second) = AddEditors(editor, model);
        using var history = new UndoHistory<IViewModel>(editor, new InMemoryUndoHistoryStore());
        var publications = 0;
        using var subscription = editor.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        second.Value.Value = LeapDay;

        // Act
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(model.Value);
        Assert.Null(first.Value.Value);
        Assert.Null(second.Value.Value);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public async Task Redo_WithSharedEditors_RestoresDateAndOffset()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var editor = new PropertyEditorViewModel("editor");
        var (first, second) = AddEditors(editor, model);
        using var history = new UndoHistory<IViewModel>(editor, new InMemoryUndoHistoryStore());
        var publications = 0;
        using var subscription = editor.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        second.Value.Value = LeapDay;
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Act
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        var restoredDate = first.Value.Value;
        ArgumentNullException.ThrowIfNull(restoredDate);
        Assert.True(LeapDay.EqualsExact(restoredDate.Value));
        Assert.Equal(LeapDay, second.Value.Value);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public void Value_WithUndoDisabled_UpdatesModelWithoutPublishing()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = new PropertyDatePickerReactive("date", model, enableUndo: false);
        var publications = 0;
        using var subscription = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        property.Value.Value = LeapDay;

        // Assert
        Assert.Equal(LeapDay, model.Value);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void Dispose_WithUndoDisabled_ReleasesModelAndDisposesValue()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        var property = new PropertyDatePickerReactive("date", model, enableUndo: false);

        // Act
        property.Dispose();
        model.Value = LeapDay;

        // Assert
        Assert.False(model.HasObservers);
        Assert.Equal(LeapDay, model.Value);
        Assert.True(property.Value.IsDisposed);
    }

    [AvaloniaFact]
    public async Task Model_BackgroundChange_UpdatesViewOnDispatcher()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = new PropertyDatePickerReactive("date", model);
        var changes = new List<bool>();
        using var subscription = property
            .Value.Skip(1)
            .Subscribe(_ => changes.Add(Dispatcher.UIThread.CheckAccess()));

        // Act
        await Task.Run(() => model.Value = LeapDay, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Equal([true], changes);
        Assert.Equal(LeapDay, property.Value.Value);
    }

    [AvaloniaFact]
    public void Model_WithRecoverableError_ExposesErrorMessage()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = new PropertyDatePickerReactive("date", model);

        // Act
        model.OnErrorResume(new InvalidOperationException("Date unavailable"));

        // Assert
        Assert.Equal("Date unavailable", property.ErrorMessage);
    }

    [AvaloniaFact]
    public void Model_AfterRecoverableError_ClearsErrorOnNextValue()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = new PropertyDatePickerReactive("date", model);
        model.OnErrorResume(new InvalidOperationException("Date unavailable"));

        // Act
        model.Value = LeapDay;

        // Assert
        Assert.Null(property.ErrorMessage);
        Assert.Equal(LeapDay, property.Value.Value);
    }

    [AvaloniaFact]
    public void Model_WithPendingBackgroundError_AppliesLatestDate()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = new PropertyDatePickerReactive("date", model);
        var error = new InvalidOperationException("Date unavailable");

        var worker = new Thread(() => model.OnErrorResume(error));
        worker.Start();
        worker.Join();

        // Act
        model.Value = LeapDay;
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Null(property.ErrorMessage);
        Assert.Equal(LeapDay, property.Value.Value);
    }

    [AvaloniaFact]
    public void Model_WithPendingBackgroundClear_PreservesLatestError()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>(LeapDay);
        using var property = new PropertyDatePickerReactive("date", model);
        var error = new InvalidOperationException("Date unavailable");
        var worker = new Thread(() => model.Value = null);
        worker.Start();
        worker.Join();

        // Act
        model.OnErrorResume(error);
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Null(property.Value.Value);
        Assert.Equal(error.Message, property.ErrorMessage);
    }

    private static (PropertyDatePickerReactive First, PropertyDatePickerReactive Second) AddEditors(
        PropertyEditorViewModel editor,
        ReactiveProperty<DateTimeOffset?> model
    )
    {
        var first = new PropertyDatePickerReactive("first", model);
        var second = new PropertyDatePickerReactive("second", model);
        editor.ItemsSource.Add(first);
        editor.ItemsSource.Add(second);
        return (first, second);
    }
}
