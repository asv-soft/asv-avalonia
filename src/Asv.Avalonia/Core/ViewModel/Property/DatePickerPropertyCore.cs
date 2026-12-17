using System.Collections.Concurrent;
using Asv.Modeling;
using Avalonia.Threading;
using R3;

namespace Asv.Avalonia;

internal static class DatePickerPropertyCore
{
    public static DatePickerPropertyCore<DateTimeOffset> Create(
        ReactiveProperty<DateTimeOffset?> model,
        IUndoController? undo,
        string changeId
    ) =>
        DatePickerPropertyCore<DateTimeOffset>.Create<DateTimeOffset>(
            model,
            undo,
            changeId,
            DatePickerComparers.DateTimeOffset,
            static (current, selected) =>
                current is { } date && selected is { } day
                    ? DatePickerValidator.CreateDateTimeOffset(
                        DateOnly.FromDateTime(day.Date),
                        date
                    ) ?? date
                    : selected,
            static value => value,
            static value => value
        );

    /// <summary>
    /// Creates a date binding that stores ticks and kind separately in undo history
    /// so MessagePack's UTC conversion cannot change the calendar day.
    /// </summary>
    public static DatePickerPropertyCore<DateTime> Create(
        ReactiveProperty<DateTime?> model,
        IUndoController? undo,
        string changeId
    ) =>
        DatePickerPropertyCore<DateTime>.Create<(long Ticks, DateTimeKind Kind)>(
            model,
            undo,
            changeId,
            DatePickerComparers.DateTime,
            static (current, selected) =>
                current is { } date && selected is { } day
                    ? DateTime.SpecifyKind(day.Date, date.Kind).Add(date.TimeOfDay)
                    : selected,
            static value => (value.Ticks, value.Kind),
            static value => new DateTime(value.Ticks, value.Kind)
        );
}

internal sealed class DatePickerPropertyCore<T> : IDisposable
    where T : struct
{
    private readonly ConcurrentQueue<Action> _pending = new();
    private readonly Func<T?, T?, T?> _changeDay;
    private IDisposable? _undo;
    private Action<T?, T?>? _publish;
    private bool _updatingView;

    private DatePickerPropertyCore(
        ReactiveProperty<T?> model,
        IEqualityComparer<T?> comparer,
        Func<T?, T?, T?> changeDay
    )
    {
        ArgumentNullException.ThrowIfNull(model);
        Model = model;
        Value = new BindableReactiveProperty<T?>(null, comparer);
        _changeDay = changeDay;
    }

    public static DatePickerPropertyCore<T> Create<TStored>(
        ReactiveProperty<T?> model,
        IUndoController? undo,
        string changeId,
        IEqualityComparer<T?> comparer,
        Func<T?, T?, T?> changeDay,
        Func<T, TStored> save,
        Func<TStored, T> load
    )
        where TStored : struct
    {
        var core = new DatePickerPropertyCore<T>(model, comparer, changeDay);
        if (undo is not null)
        {
            var sink = undo.RegisterValue<TStored?>(changeId, Restore, Restore);
            core._undo = sink;
            core._publish = (previous, next) => sink.PublishUpdate(Store(previous), Store(next));
        }
        return core;

        void Restore(TStored? value) => model.Value = value is { } date ? load(date) : null;
        TStored? Store(T? value) => value is { } date ? save(date) : null;
    }

    public ReactiveProperty<T?> Model { get; }
    public BindableReactiveProperty<T?> Value { get; }

    /// <summary>
    /// Processes updates on the UI thread in the order they were queued, including
    /// background values and errors that arrived before a synchronous UI update.
    /// </summary>
    public void Dispatch(Action update)
    {
        _pending.Enqueue(update);
        if (Dispatcher.UIThread.CheckAccess())
        {
            ApplyPending();
        }
        else
        {
            Dispatcher.UIThread.Post(ApplyPending);
        }
    }

    private void ApplyPending()
    {
        while (!Value.IsDisposed && _pending.TryDequeue(out var update))
        {
            update();
        }
    }

    public void UpdateView(T? date)
    {
        _updatingView = true;
        try
        {
            Value.Value = date;
        }
        finally
        {
            _updatingView = false;
        }
    }

    /// <summary>
    /// Applies a user selection, preserving the existing time when changing the day.
    /// Only changes to the model are recorded in the optional undo history.
    /// </summary>
    public void Edit(T? date)
    {
        var previous = Model.Value;
        if (_updatingView)
        {
            return;
        }

        date = _changeDay(previous, date);
        if (Nullable.Equals(previous, date))
        {
            UpdateView(previous);
            return;
        }

        Model.Value = date;
        _publish?.Invoke(previous, date);
    }

    public void Dispose()
    {
        _undo?.Dispose();
        Value.Dispose();
        _pending.Clear();
    }
}
