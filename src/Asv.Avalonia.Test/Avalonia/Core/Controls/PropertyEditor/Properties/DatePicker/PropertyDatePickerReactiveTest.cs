using Asv.Modeling;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class PropertyDatePickerReactiveTest
{
    private static readonly DateOnly Initial = new(2026, 4, 15);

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
    public void TryApplyFromPicker_WithQueuedKindChange_DiscardsStaleEdit()
    {
        // Arrange
        var initial = Initial.ToDateTime(new TimeOnly(16, 45), DateTimeKind.Local);
        var latest = DateTime.SpecifyKind(initial, DateTimeKind.Utc);
        using var model = new ReactiveProperty<DateTime?>(initial);
        using var property = new PropertyCalendarPickerReactive<DateTime>("date", model);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        var worker = new Thread(() => model.OnNext(latest));

        // Act
        worker.Start();
        worker.Join();
        property.TryApplyFromPicker(initial.AddYears(4));
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Equal(latest, model.Value, DatePickerComparers.DateTime);
        Assert.Equal(latest, property.Value.Value, DatePickerComparers.DateTime);
        Assert.True(property.IsSync);
        Assert.Equal(0, publications);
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
    public void Dispose_WithQueuedUpdate_StopsNotificationsAndLeavesModelUsable()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(2026);
        var property = new PropertyDatePartPickerReactive("year", model) { Part = DatePart.Year };
        var changes = new List<int?>();
        using var subscription = property.Value.AsObservable().Skip(1).Subscribe(changes.Add);
        var worker = new Thread(() => model.Value = 2027);
        worker.Start();
        worker.Join();

        // Act
        property.Dispose();
        Dispatcher.UIThread.RunJobs();
        model.Value = 2028;

        // Assert
        Assert.Empty(changes);
        Assert.Equal(2028, model.Value);
    }
}
