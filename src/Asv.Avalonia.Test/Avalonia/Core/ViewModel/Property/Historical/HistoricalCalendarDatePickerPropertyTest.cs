using Asv.Modeling;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class HistoricalCalendarDatePickerPropertyTest
{
    private static readonly DateTime LeapDay = new(2024, 2, 29);

    [AvaloniaFact]
    public void Model_WithKindOnlyChange_UpdatesPickerWithoutPublishing()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>(LeapDay);
        using var property = new HistoricalCalendarDatePickerProperty("date", model);
        var picker = new DatePickerForDateTime();
        using var binding = property.ViewValue.Subscribe(value => picker.Value = value);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        model.OnNext(DateTime.SpecifyKind(LeapDay, DateTimeKind.Utc));

        // Assert
        Assert.Equal(DateTimeKind.Utc, picker.Value?.Kind);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public async Task Model_BackgroundChange_UpdatesViewOnDispatcherWithoutPublishing()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>();
        using var property = new HistoricalCalendarDatePickerProperty("date", model);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        var changes = new List<bool>();
        using var subscription = property
            .ViewValue.Skip(1)
            .Subscribe(_ => changes.Add(Dispatcher.UIThread.CheckAccess()));

        // Act
        await Task.Run(() => model.Value = LeapDay, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Equal([true], changes);
        Assert.Equal(LeapDay, property.ViewValue.Value);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void ViewValue_WithSelectedDate_UpdatesModelAndPublishesOnce()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>();
        using var property = new HistoricalCalendarDatePickerProperty("date", model);
        var publications = 0;
        using var subscription = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        property.ViewValue.Value = LeapDay;

        // Assert
        Assert.Equal(LeapDay, model.Value);
        Assert.Equal(1, publications);
    }

    [AvaloniaTheory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Utc)]
    public async Task Undo_AfterClearingDate_RestoresDateAndKind(DateTimeKind kind)
    {
        // Arrange
        var initialDate = DateTime.SpecifyKind(LeapDay, kind);
        using var model = new ReactiveProperty<DateTime?>(initialDate);
        using var property = new HistoricalCalendarDatePickerProperty("date", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var publications = 0;
        using var subscription = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        property.ViewValue.Value = null;

        // Act
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(initialDate, model.Value);
        Assert.Equal(kind, model.Value?.Kind);
        Assert.Equal(initialDate, property.ViewValue.Value);
        Assert.Equal(kind, property.ViewValue.Value?.Kind);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public async Task Redo_AfterUndoingClear_ClearsDateWithoutPublishing()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>(LeapDay);
        using var property = new HistoricalCalendarDatePickerProperty("date", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var publications = 0;
        using var subscription = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        property.ViewValue.Value = null;
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Act
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(model.Value);
        Assert.Null(property.ViewValue.Value);
        Assert.Equal(1, publications);
    }
}
