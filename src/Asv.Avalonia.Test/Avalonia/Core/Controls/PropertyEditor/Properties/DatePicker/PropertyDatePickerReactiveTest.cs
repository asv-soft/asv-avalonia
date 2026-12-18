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
    public void Cancel_AfterSelectionAndClear_RestoresModelWithoutHistory()
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>(Initial);
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model);
        var writes = new List<DateOnly?>();
        using var changes = model.Skip(1).Subscribe(writes.Add);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        property.Value.Value = Initial.AddDays(1);
        var syncAfterSelection = property.IsSync;
        property.Value.Value = null;
        var syncAfterClear = property.IsSync;
        property.Cancel();

        // Assert
        Assert.False(syncAfterSelection);
        Assert.False(syncAfterClear);
        Assert.True(property.IsSync);
        Assert.Equal(Initial, property.Value.Value);
        Assert.Empty(writes);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public async Task ApplyFromUser_WithRepeatedConfirmation_RecordsOnlyFinalTimestamp()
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
        property.Value.Value = initial.AddDays(1);
        property.Value.Value = final;
        var before = model.Value;
        property.ApplyFromUserCommand.Execute(Unit.Default);
        var applied = model.Value;
        property.ApplyFromUser();
        await history.UndoAsync(TestContext.Current.CancellationToken);
        var restored = property.Value.Value;
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(initial, before, DatePickerComparers.DateTimeOffset);
        Assert.Equal(final, applied, DatePickerComparers.DateTimeOffset);
        Assert.Equal(initial, restored, DatePickerComparers.DateTimeOffset);
        Assert.Equal(final, property.Value.Value, DatePickerComparers.DateTimeOffset);
        Assert.True(property.IsSync);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public void ApplyFromUser_WithQueuedKindChange_DiscardsStaleDraft()
    {
        // Arrange
        var initial = Initial.ToDateTime(new TimeOnly(16, 45), DateTimeKind.Local);
        var latest = DateTime.SpecifyKind(initial, DateTimeKind.Utc);
        using var model = new ReactiveProperty<DateTime?>(initial);
        using var property = new PropertyCalendarPickerReactive<DateTime>("date", model);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        property.Value.Value = initial.AddYears(4);
        var worker = new Thread(() => model.OnNext(latest));

        // Act
        worker.Start();
        worker.Join();
        property.ApplyFromUser();
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Equal(latest, model.Value, DatePickerComparers.DateTime);
        Assert.Equal(latest, property.Value.Value, DatePickerComparers.DateTime);
        Assert.True(property.IsSync);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void Cancel_AfterNestedModelUpdate_RestoresLatestAcceptedYear()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(2026);
        using var limit = model.Where(year => year > 2030).Subscribe(_ => model.Value = 2030);
        using var property = new PropertyDatePartPickerReactive("year", model)
        {
            Part = DatePart.Year,
        };
        property.Value.Value = 2029;

        // Act
        model.Value = 2031;
        var displayed = property.Value.Value;
        property.Value.Value = 2028;
        property.Cancel();

        // Assert
        Assert.Equal(2030, displayed);
        Assert.Equal(2030, model.Value);
        Assert.Equal(model.Value, property.Value.Value);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public void Model_WithRepeatedValue_PreservesPendingClearUntilConfirmation()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(2026);
        using var property = new PropertyDatePartPickerReactive("year", model, enableUndo: false)
        {
            Part = DatePart.Year,
        };
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        property.Value.Value = null;

        // Act
        model.OnNext(2026);
        var before = model.Value;
        var syncAfterRepeat = property.IsSync;
        property.ApplyFromUser();

        // Assert
        Assert.Equal(2026, before);
        Assert.False(syncAfterRepeat);
        Assert.Null(model.Value);
        Assert.True(property.IsSync);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void Model_WhenUpdateMatchesDraft_MarksItSynchronizedWithoutHistory()
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>();
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        property.Value.Value = Initial;

        // Act
        model.Value = Initial;
        var synchronized = property.IsSync;
        property.ApplyFromUser();

        // Assert
        Assert.True(synchronized);
        Assert.Equal(Initial, property.Value.Value);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void ApplyFromUser_WithUnparsedText_DoesNotCommitEarlierSelection()
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>(Initial);
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model);
        property.Value.Value = Initial.AddDays(3);
        property.HasPendingText = true;

        // Act
        property.ApplyFromUser();
        var syncAfterApply = property.IsSync;
        property.CancelCommand.Execute(Unit.Default);

        // Assert
        Assert.False(syncAfterApply);
        Assert.Equal(Initial, model.Value);
        Assert.Equal(Initial, property.Value.Value);
        Assert.False(property.HasPendingText);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public void Model_AfterRecoverableError_ReplacesPendingTextAndClearsError()
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>(Initial);
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model);
        property.HasPendingText = true;

        // Act
        model.OnErrorResume(new InvalidOperationException("Unavailable"));
        var message = property.ErrorMessage;
        var syncDuringInput = property.IsSync;
        model.Value = null;
        property.ApplyFromUser();

        // Assert
        Assert.Equal("Unavailable", message);
        Assert.False(syncDuringInput);
        Assert.Null(property.ErrorMessage);
        Assert.Null(property.Value.Value);
        Assert.False(property.HasPendingText);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public void ApplyFromUser_AfterModelFailure_DoesNotPublishUnacceptedEdit()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(2026);
        using var property = new PropertyDatePartPickerReactive("year", model)
        {
            Part = DatePart.Year,
        };
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        property.Value.Value = 2030;

        // Act
        model.OnCompleted(Result.Failure(new InvalidOperationException("Disconnected")));
        property.ApplyFromUser();

        // Assert
        Assert.Equal("Disconnected", property.ErrorMessage);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void Dispose_WithQueuedUpdate_ReleasesDraftAndLeavesModelUsable()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(2026);
        var property = new PropertyDatePartPickerReactive("year", model) { Part = DatePart.Year };
        var changes = new List<int?>();
        using var subscription = property.Value.Skip(1).Subscribe(changes.Add);
        var worker = new Thread(() => model.Value = 2027);
        worker.Start();
        worker.Join();

        // Act
        property.Dispose();
        Dispatcher.UIThread.RunJobs();
        model.Value = 2028;

        // Assert
        Assert.True(property.Value.IsDisposed);
        Assert.Empty(changes);
        Assert.Equal(2028, model.Value);
    }
}
