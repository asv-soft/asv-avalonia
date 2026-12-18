using Asv.Modeling;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class HistoricalDatePickerPropertyTest
{
    private static readonly DateTimeOffset LeapDay = new(
        new DateTime(2024, 2, 29),
        TimeSpan.FromHours(14)
    );

    [AvaloniaFact]
    public async Task ViewValue_WithCompleteTimestamp_RestoresExactOffsetAndTime()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>(LeapDay);
        using var property = HistoricalDatePickerProperty.Create("date", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var edited = LeapDay.ToUniversalTime().AddTicks(1);

        // Act
        property.ViewValue.Value = edited;
        var committed = model.Value;
        await history.UndoAsync(TestContext.Current.CancellationToken);
        var restored = property.ViewValue.Value;
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(edited, committed, DatePickerComparers.DateTimeOffset);
        Assert.Equal(LeapDay, restored, DatePickerComparers.DateTimeOffset);
        Assert.Equal(edited, model.Value, DatePickerComparers.DateTimeOffset);
    }

    [AvaloniaFact]
    public void Model_WithNestedNormalization_DisplaysAcceptedYearWithoutHistory()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(2026);
        using var limit = model.Where(year => year > 2030).Subscribe(_ => model.Value = 2030);
        using var property = HistoricalDatePickerProperty.Create("year", model);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        model.Value = 2031;

        // Assert
        Assert.Equal(2030, model.Value);
        Assert.Equal(2030, property.ViewValue.Value);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void Model_WithExternalChange_UpdatesViewWithoutPublishing()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = HistoricalDatePickerProperty.Create("date", model);
        var publications = 0;
        using var subscription = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        model.Value = LeapDay.AddDays(-1);

        // Assert
        Assert.Equal(model.Value, property.ViewValue.Value);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void ViewValue_WithSelectedDate_UpdatesModelAndPublishesOnce()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = HistoricalDatePickerProperty.Create("date", model);
        var publications = 0;
        using var subscription = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        property.ViewValue.Value = LeapDay;

        // Assert
        Assert.Equal(LeapDay, model.Value);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public void ViewValue_WhenCleared_UpdatesModelAndPublishesAgain()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = HistoricalDatePickerProperty.Create("date", model);
        var publications = 0;
        using var subscription = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        property.ViewValue.Value = LeapDay;

        // Act
        property.ViewValue.Value = null;

        // Assert
        Assert.Null(model.Value);
        Assert.Equal(2, publications);
    }

    [AvaloniaFact]
    public async Task Undo_AfterClearingDate_RestoresDateAndOffset()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = HistoricalDatePickerProperty.Create("date", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var publications = 0;
        using var subscription = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        property.ViewValue.Value = LeapDay;
        property.ViewValue.Value = null;

        // Act
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Assert
        var restoredDate = model.Value;
        ArgumentNullException.ThrowIfNull(restoredDate);
        Assert.True(LeapDay.EqualsExact(restoredDate.Value));
        Assert.Equal(LeapDay, property.ViewValue.Value);
        Assert.Equal(2, publications);
    }

    [AvaloniaFact]
    public async Task Redo_AfterUndoingClear_ClearsDateWithoutPublishing()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = HistoricalDatePickerProperty.Create("date", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var publications = 0;
        using var subscription = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        property.ViewValue.Value = LeapDay;
        property.ViewValue.Value = null;
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Act
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(property.ViewValue.Value);
        Assert.Null(model.Value);
        Assert.Equal(2, publications);
    }

    [AvaloniaFact]
    public async Task Model_BackgroundChange_UpdatesViewOnDispatcher()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = HistoricalDatePickerProperty.Create("date", model);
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
    }
}
