using Asv.Modeling;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class DatePickerPropertyCoreTest
{
    private static readonly DateTimeOffset Date = new(2024, 2, 29, 0, 0, 0, TimeSpan.Zero);

    [AvaloniaFact]
    public void UpdateView_WithSameInstant_EmitsOnlyExactOffsetChanges()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>(Date);
        using var core = DatePickerPropertyCore.Create(model, null, "date");
        core.UpdateView(Date);
        var updated = Date.ToOffset(TimeSpan.FromHours(-5));
        var changes = new List<DateTimeOffset?>();
        using var subscription = core.Value.Skip(1).Subscribe(changes.Add);

        // Act
        core.UpdateView(updated);
        core.UpdateView(updated);

        // Assert
        Assert.Equal(updated.Offset, Assert.Single(changes)?.Offset);
        Assert.Equal(Date.Offset, model.Value?.Offset);
    }

    [AvaloniaFact]
    public void UpdateView_WithStaleDate_PreservesLatestModelValue()
    {
        // Arrange
        var latest = Date.AddDays(1);
        using var model = new ReactiveProperty<DateTimeOffset?>(latest);
        using var core = DatePickerPropertyCore.Create(model, null, "date");
        using var subscription = core.Value.Skip(1).Subscribe(core.Edit);

        // Act
        core.UpdateView(Date);

        // Assert
        Assert.Equal(Date, core.Value.Value);
        Assert.Equal(latest, model.Value);
    }

    [AvaloniaFact]
    public void Edit_AfterViewUpdate_ClearsModelValue()
    {
        // Arrange
        var latest = Date.AddDays(1);
        using var model = new ReactiveProperty<DateTimeOffset?>(latest);
        using var core = DatePickerPropertyCore.Create(model, null, "date");
        using var subscription = core.Value.Skip(1).Subscribe(core.Edit);
        core.UpdateView(Date);

        // Act
        core.Value.Value = null;

        // Assert
        Assert.Null(model.Value);
    }

    [AvaloniaFact]
    public void Edit_WithUnchangedDate_SkipsHistory()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>(Date);
        using var owner = new UndoOwner();
        using var core = DatePickerPropertyCore.Create(model, owner.Undo, "date");
        var publications = 0;
        using var subscription = owner.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        core.Edit(Date);

        // Assert
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public async Task Undo_AfterClearingDate_RestoresDateWithoutPublishing()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>(Date);
        using var owner = new UndoOwner();
        using var core = DatePickerPropertyCore.Create(model, owner.Undo, "date");
        using var history = new UndoHistory<IViewModel>(owner, new InMemoryUndoHistoryStore());
        var publications = 0;
        using var subscription = owner.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        core.Edit(null);

        // Act
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(Date, model.Value);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public async Task Redo_AfterUndoingClear_ClearsDateWithoutPublishing()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>(Date);
        using var owner = new UndoOwner();
        using var core = DatePickerPropertyCore.Create(model, owner.Undo, "date");
        using var history = new UndoHistory<IViewModel>(owner, new InMemoryUndoHistoryStore());
        var publications = 0;
        using var subscription = owner.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        core.Edit(null);
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Act
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(model.Value);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public void Dispatch_WithPendingBackgroundWork_RunsCallbacksInOrderOnce()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var core = DatePickerPropertyCore.Create(model, null, "date");
        var calls = new List<string>();
        var worker = new Thread(() => core.Dispatch(() => calls.Add("background")));
        worker.Start();
        worker.Join();
        var pendingCount = calls.Count;

        // Act
        core.Dispatch(() => calls.Add("ui"));
        var immediate = calls.ToArray();
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Equal(0, pendingCount);
        Assert.Equal(["background", "ui"], immediate);
        Assert.Equal(immediate, calls);
    }

    [AvaloniaFact]
    public void Dispose_WithPendingWork_DiscardsUpdatesAndPreservesModel()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        var core = DatePickerPropertyCore.Create(model, null, "date");
        var wasCalled = false;
        var worker = new Thread(() => core.Dispatch(() => wasCalled = true));
        worker.Start();
        worker.Join();

        // Act
        core.Dispose();
        Dispatcher.UIThread.RunJobs();
        model.Value = Date;

        // Assert
        Assert.False(wasCalled);
        Assert.True(core.Value.IsDisposed);
        Assert.Equal(Date, model.Value);
    }

    [AvaloniaFact]
    public void Edit_WithFirstDayAndValidTime_PreservesOffsetAndTicks()
    {
        // Arrange
        var initial = new DateTimeOffset(2024, 3, 1, 15, 15, 0, TimeSpan.FromHours(14)).AddTicks(1);
        using var model = new ReactiveProperty<DateTimeOffset?>(initial);
        using var core = DatePickerPropertyCore.Create(model, null, "date");

        // Act
        core.Edit(DateTimeOffset.MinValue);

        // Assert
        Assert.Equal(initial.TimeOfDay.Ticks, model.Value?.Ticks);
        Assert.Equal(initial.Offset, model.Value?.Offset);
    }

    [AvaloniaTheory]
    [InlineData(14, 0)]
    [InlineData(-14, 23)]
    public void Edit_WithUnrepresentableUtcInstant_RestoresViewWithoutPublishing(
        int offset,
        int hour
    )
    {
        // Arrange
        var initial = new DateTimeOffset(2024, 3, 1, hour, 0, 0, TimeSpan.FromHours(offset));
        using var model = new ReactiveProperty<DateTimeOffset?>(initial);
        using var owner = new UndoOwner();
        using var core = DatePickerPropertyCore.Create(model, owner.Undo, "date");
        core.UpdateView(initial);
        var publications = 0;
        using var events = owner.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        using var subscription = core.Value.Skip(1).Subscribe(core.Edit);

        // Act
        core.Value.Value = offset > 0 ? DateTimeOffset.MinValue : DateTimeOffset.MaxValue;

        // Assert
        Assert.Equal(initial, model.Value);
        Assert.Equal(initial, core.Value.Value);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void Edit_WithNewCalendarDay_PreservesTimeAndOffset()
    {
        // Arrange
        var initial = new DateTimeOffset(2024, 2, 29, 14, 30, 0, TimeSpan.FromHours(14));
        using var model = new ReactiveProperty<DateTimeOffset?>(initial);
        using var core = DatePickerPropertyCore.Create(model, null, "date");

        // Act
        core.Edit(Date.AddDays(1));

        // Assert
        var actual = model.Value;
        ArgumentNullException.ThrowIfNull(actual);
        Assert.True(initial.AddDays(1).EqualsExact(actual.Value));
    }

    [AvaloniaFact]
    public void Edit_WithNewCalendarDay_PreservesTimeAndKind()
    {
        // Arrange
        var initial = new DateTime(2024, 2, 29, 14, 30, 0, DateTimeKind.Utc).AddTicks(1);
        using var model = new ReactiveProperty<DateTime?>(initial);
        using var core = DatePickerPropertyCore.Create(model, null, "date");

        // Act
        core.Edit(new DateTime(2024, 3, 1));

        // Assert
        Assert.Equal(initial.AddDays(1), model.Value);
        Assert.Equal(initial.Kind, model.Value?.Kind);
    }

    [AvaloniaFact]
    public async Task Undo_WithLocalCalendarDate_RestoresTicksAndKind()
    {
        // Arrange
        var initial = new DateTime(2024, 2, 29, 0, 15, 0, DateTimeKind.Local).AddTicks(1);
        using var model = new ReactiveProperty<DateTime?>(initial);
        using var owner = new UndoOwner();
        using var core = DatePickerPropertyCore.Create(model, owner.Undo, "date");
        using var history = new UndoHistory<IViewModel>(owner, new InMemoryUndoHistoryStore());
        core.Edit(null);

        // Act
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(initial.Ticks, model.Value?.Ticks);
        Assert.Equal(initial.Kind, model.Value?.Kind);
    }

    [AvaloniaFact]
    public void Edit_WithSameDayAtMidnight_KeepsViewAndModelInSync()
    {
        // Arrange
        var initial = Date.AddHours(14);
        using var model = new ReactiveProperty<DateTimeOffset?>(initial);
        using var core = DatePickerPropertyCore.Create(model, null, "date");
        core.UpdateView(initial);
        using var subscription = core.Value.Skip(1).Subscribe(core.Edit);

        // Act
        core.Value.Value = Date;

        // Assert
        Assert.Equal(initial, model.Value);
        Assert.Equal(initial, core.Value.Value);
    }

    [AvaloniaFact]
    public async Task Undo_AfterModelAlreadyRestoredDate_SkipsDuplicateNotification()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>(Date);
        using var owner = new UndoOwner();
        using var core = DatePickerPropertyCore.Create(model, owner.Undo, "date");
        using var history = new UndoHistory<IViewModel>(owner, new InMemoryUndoHistoryStore());
        core.Edit(null);
        model.Value = Date;
        var changes = new List<DateTimeOffset?>();
        using var subscription = model.Skip(1).Subscribe(changes.Add);

        // Act
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(changes);
    }

    [AvaloniaFact]
    public async Task Edit_WithSameInstantAtAnotherOffset_RoundTripsBothExactValuesOnce()
    {
        // Arrange
        var initial = new DateTimeOffset(2024, 3, 1, 0, 15, 0, TimeSpan.FromHours(14)).AddTicks(1);
        var edited = initial.ToUniversalTime();
        using var model = new ReactiveProperty<DateTimeOffset?>(initial);
        using var owner = new UndoOwner();
        using var core = DatePickerPropertyCore.CreateTyped(model, owner.Undo, "date");
        using var history = new UndoHistory<IViewModel>(owner, new InMemoryUndoHistoryStore());
        var publications = 0;
        using var events = owner.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        var changes = new List<DateTimeOffset?>();
        using var subscription = model.Skip(1).Subscribe(changes.Add);

        // Act
        core.Edit(edited);
        core.Edit(edited);
        await history.UndoAsync(TestContext.Current.CancellationToken);
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(1, publications);
        Assert.Equal([edited, initial, edited], changes, DatePickerComparers.DateTimeOffset);
        Assert.Equal(edited, model.Value, DatePickerComparers.DateTimeOffset);
    }

    [AvaloniaFact]
    public async Task Edit_WithOnlyKindChanged_RestoresExactTicksAndKind()
    {
        // Arrange
        var initial = new DateTime(2024, 2, 29, 15, 30, 0, DateTimeKind.Local).AddTicks(1);
        var edited = DateTime.SpecifyKind(initial, DateTimeKind.Utc);
        using var model = new ReactiveProperty<DateTime?>(initial);
        using var owner = new UndoOwner();
        using var core = DatePickerPropertyCore.CreateTyped(model, owner.Undo, "date");
        using var history = new UndoHistory<IViewModel>(owner, new InMemoryUndoHistoryStore());
        var changes = new List<DateTime?>();
        using var subscription = model.Skip(1).Subscribe(changes.Add);

        // Act
        core.Edit(edited);
        await history.UndoAsync(TestContext.Current.CancellationToken);
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([edited, initial, edited], changes, DatePickerComparers.DateTime);
        Assert.Equal(edited, model.Value, DatePickerComparers.DateTime);
    }

    [AvaloniaFact]
    public async Task Edit_WhenClearingDateOnly_RoundTripsLeapDayAndNull()
    {
        // Arrange
        var initial = new DateOnly(2024, 2, 29);
        using var model = new ReactiveProperty<DateOnly?>(initial);
        using var owner = new UndoOwner();
        using var core = DatePickerPropertyCore.CreateTyped(model, owner.Undo, "date");
        using var history = new UndoHistory<IViewModel>(owner, new InMemoryUndoHistoryStore());
        using var changes = model.Subscribe(core.UpdateView);
        using var edits = core.Value.Skip(1).Subscribe(core.Edit);
        var publications = 0;
        using var events = owner.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        core.Value.Value = null;
        await history.UndoAsync(TestContext.Current.CancellationToken);
        var restored = core.Value.Value;
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(initial, restored);
        Assert.Null(core.Value.Value);
        Assert.Null(model.Value);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public async Task Dispatch_WithQueuedYearUpdate_UndoesToLatestModelYear()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(2024);
        using var owner = new UndoOwner();
        using var core = DatePickerPropertyCore.CreateTyped(model, owner.Undo, "year");
        using var history = new UndoHistory<IViewModel>(owner, new InMemoryUndoHistoryStore());
        using var changes = model.Subscribe(year => core.Dispatch(() => core.UpdateView(year)));
        using var edits = core.Value.Skip(1).Subscribe(core.Edit);
        var publications = 0;
        using var events = owner.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        var worker = new Thread(() => model.Value = 2025);
        worker.Start();
        worker.Join();

        // Act
        core.Dispatch(() => core.Edit(core.Value.Value + 1));
        await history.UndoAsync(TestContext.Current.CancellationToken);
        var restored = core.Value.Value;
        await history.RedoAsync(TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Equal(2025, restored);
        Assert.Equal(2026, core.Value.Value);
        Assert.Equal(2026, model.Value);
        Assert.Equal(1, publications);
    }

    [AvaloniaTheory]
    [InlineData(14, 0)]
    [InlineData(-14, 23)]
    public void Edit_WithCompleteBoundaryValue_SkipsNativeTimeMerge(int offset, int hour)
    {
        // Arrange
        var initial = new DateTimeOffset(2024, 3, 1, hour, 0, 0, TimeSpan.FromHours(offset));
        var edited = offset > 0 ? DateTimeOffset.MinValue : DateTimeOffset.MaxValue;
        using var model = new ReactiveProperty<DateTimeOffset?>(initial);
        using var core = DatePickerPropertyCore.CreateTyped(model, null, "date");

        // Act
        core.Edit(edited);

        // Assert
        Assert.Equal(edited, model.Value, DatePickerComparers.DateTimeOffset);
    }

    private sealed class UndoOwner() : ViewModel("owner");
}
