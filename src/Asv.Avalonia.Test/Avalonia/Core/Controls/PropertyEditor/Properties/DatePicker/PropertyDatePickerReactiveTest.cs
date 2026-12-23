/*
using Asv.Modeling;
using Avalonia.Headless.XUnit;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class PropertyDatePickerReactiveTest
{
    [AvaloniaFact]
    public async Task Draft_WithoutView_SurvivesModelUpdatesUntilCancelOrHistoryRestore()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        property.TryApplyFromPicker(16);

        // Act
        property.Edit("16");
        property.Edit(string.Empty);
        model.Value = 15;
        var pending = (property.Text.Value, property.IsSync, property.Value.Value);
        property.Cancel();
        var cancelled = (property.Text.Value, property.IsSync);
        property.Edit("15");
        property.Edit("17");
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal((string.Empty, false, 15), pending);
        Assert.Null(cancelled.Value);
        Assert.True(cancelled.IsSync);
        Assert.Null(property.Text.Value);
        Assert.True(property.IsSync);
        Assert.Equal(15, model.Value);
    }

    [AvaloniaFact]
    public void Edit_TracksTheInitialTextOfEachEditAcrossModelUpdates()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(4);
        using var property = new PropertyDatePartPickerReactive("month", model)
        {
            Part = DatePart.Month,
            EditFormat = "MM",
        };
        property.Edit("04");
        Assert.True(property.IsSync);

        // Act
        property.Edit("05");
        model.Value = 5;
        Assert.False(property.IsSync);
        property.Edit("04");
        Assert.True(property.IsSync);
        property.Cancel();
        property.Edit("05");
        Assert.True(property.IsSync);
        property.Edit("04");

        // Assert
        Assert.False(property.IsSync);
        Assert.Equal("04", property.Text.Value);
        Assert.Equal(5, model.Value);
    }

    [AvaloniaFact]
    public async Task TryApplyFromPicker_WithRepeatedSelection_RecordsOnlyOneOffsetChange()
    {
        // Arrange
        var initial = new DateTimeOffset(2026, 4, 15, 1, 30, 0, TimeSpan.FromHours(3)).AddTicks(1);
        var final = initial.ToUniversalTime();
        using var model = new ReactiveProperty<DateTimeOffset?>(initial);
        using var property = new PropertyCalendarPickerReactive<DateTimeOffset>("date", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        property.TryApplyFromPicker(final);
        var applied = model.Value;
        property.TryApplyFromPicker(final);
        await history.UndoAsync(TestContext.Current.CancellationToken);
        var restored = property.Value.Value;
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(final, applied, DatePickerComparers.DateTimeOffset);
        Assert.Equal(initial, restored, DatePickerComparers.DateTimeOffset);
        Assert.Equal(final, property.Value.Value, DatePickerComparers.DateTimeOffset);
        Assert.True(property.IsSync);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public void TryApplyFromPicker_AfterNestedModelUpdate_ReflectsOnlyAcceptedYear()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(2026);
        using var limit = model.Where(year => year > 2030).Subscribe(_ => model.Value = 2030);
        using var property = new PropertyDatePartPickerReactive("year", model)
        {
            Part = DatePart.Year,
        };
        var changes = new List<int?>();
        using var subscription = property.Value.AsObservable().Skip(1).Subscribe(changes.Add);

        // Act
        property.TryApplyFromPicker(2031);

        // Assert
        Assert.Equal(2030, Assert.Single(changes));
        Assert.Equal(2030, model.Value);
        Assert.Equal(model.Value, property.Value.Value);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public void TryApplyFromPicker_AfterDisposal_LeavesModelUnchanged()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        var property = new PropertyDatePartPickerReactive("day", model);
        property.Dispose();

        // Act
        var accepted = property.TryApplyFromPicker(16);

        // Assert
        Assert.False(accepted);
        Assert.Equal(15, model.Value);
    }

    [AvaloniaFact]
    public void Dispose_AfterModelChange_StopsNotificationsAndLeavesModelUsable()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(2026);
        var property = new PropertyDatePartPickerReactive("year", model) { Part = DatePart.Year };
        var changes = new List<int?>();
        using var subscription = property.Value.AsObservable().Skip(1).Subscribe(changes.Add);
        model.Value = 2027;

        // Act
        property.Dispose();
        model.Value = 2028;

        // Assert
        Assert.Equal([2027], changes);
        Assert.Equal(2028, model.Value);
    }
}
*/
