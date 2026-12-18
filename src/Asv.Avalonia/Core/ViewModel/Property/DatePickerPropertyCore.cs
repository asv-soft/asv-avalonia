using System.Collections.Concurrent;
using Asv.Modeling;
using Avalonia.Threading;
using R3;

namespace Asv.Avalonia;

/// <summary>
/// Native pickers supply a calendar day. Typed pickers have already resolved the
/// complete value, including any time inherited from their default value.
/// </summary>
internal static class DatePickerPropertyCore
{
    public static DatePickerPropertyCore<DateOnly> CreateTyped(
        ReactiveProperty<DateOnly?> model,
        IUndoController? undo,
        string changeId
    ) => CreateDirect(model, undo, changeId);

    public static DatePickerPropertyCore<int> CreateTyped(
        ReactiveProperty<int?> model,
        IUndoController? undo,
        string changeId
    ) => CreateDirect(model, undo, changeId);

    public static DatePickerPropertyCore<DateTimeOffset> Create(
        ReactiveProperty<DateTimeOffset?> model,
        IUndoController? undo,
        string changeId
    ) =>
        CreateTyped(
            model,
            undo,
            changeId,
            static (current, selected) =>
                current is { } date && selected is { } day
                    ? DatePickerValidator.CreateDateTimeOffset(
                        DateOnly.FromDateTime(day.Date),
                        date
                    ) ?? date
                    : selected
        );

    public static DatePickerPropertyCore<DateTime> Create(
        ReactiveProperty<DateTime?> model,
        IUndoController? undo,
        string changeId
    ) =>
        CreateTyped(
            model,
            undo,
            changeId,
            static (current, selected) =>
                current is { } date && selected is { } day
                    ? DateTime.SpecifyKind(day.Date, date.Kind).Add(date.TimeOfDay)
                    : selected
        );

    public static DatePickerPropertyCore<DateTimeOffset> CreateTyped(
        ReactiveProperty<DateTimeOffset?> model,
        IUndoController? undo,
        string changeId,
        Func<DateTimeOffset?, DateTimeOffset?, DateTimeOffset?>? changeDay = null
    ) => CreateDirect(model, undo, changeId, DatePickerComparers.DateTimeOffset, changeDay);

    /// <summary>
    /// Stores ticks and kind separately so MessagePack's UTC conversion cannot
    /// change the calendar day.
    /// </summary>
    public static DatePickerPropertyCore<DateTime> CreateTyped(
        ReactiveProperty<DateTime?> model,
        IUndoController? undo,
        string changeId,
        Func<DateTime?, DateTime?, DateTime?>? changeDay = null
    ) =>
        DatePickerPropertyCore<DateTime>.Create<(long Ticks, DateTimeKind Kind)>(
            model,
            undo,
            changeId,
            DatePickerComparers.DateTime,
            changeDay,
            static value => (value.Ticks, value.Kind),
            static value => new DateTime(value.Ticks, value.Kind)
        );

    private static DatePickerPropertyCore<T> CreateDirect<T>(
        ReactiveProperty<T?> model,
        IUndoController? undo,
        string changeId,
        IEqualityComparer<T?>? comparer = null,
        Func<T?, T?, T?>? changeDay = null
    )
        where T : struct =>
        DatePickerPropertyCore<T>.Create<T>(
            model,
            undo,
            changeId,
            comparer ?? EqualityComparer<T?>.Default,
            changeDay,
            static value => value,
            static value => value
        );
}

internal sealed class DatePickerPropertyCore<T> : IDisposable
    where T : struct
{
    private readonly ConcurrentQueue<Action> _pending = new();
    private readonly IEqualityComparer<T?> _comparer;
    private readonly Func<T?, T?, T?>? _changeDay;
    private IDisposable? _undo;
    private Action<T?, T?>? _publish;
    private bool _updatingView;

    private DatePickerPropertyCore(
        ReactiveProperty<T?> model,
        IEqualityComparer<T?> comparer,
        Func<T?, T?, T?>? changeDay
    )
    {
        ArgumentNullException.ThrowIfNull(model);
        Model = model;
        Value = new BindableReactiveProperty<T?>(null, comparer);
        _comparer = comparer;
        _changeDay = changeDay;
    }

    /// <summary>
    /// Registers the history representation for this type. Publish directly because
    /// PublishUpdate would compare the values again and discard offset-only edits.
    /// </summary>
    public static DatePickerPropertyCore<T> Create<TStored>(
        ReactiveProperty<T?> model,
        IUndoController? undo,
        string changeId,
        IEqualityComparer<T?> comparer,
        Func<T?, T?, T?>? changeDay,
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
            core._publish = (previous, next) =>
                sink.Publish(
                    new ValueUndoChange<TStored?>
                    {
                        Operation = ChangeOperation.Update,
                        OldValue = Store(previous),
                        NewValue = Store(next),
                    }
                );
        }
        return core;

        void Restore(TStored? value)
        {
            T? restored = value is { } date ? load(date) : null;
            if (!comparer.Equals(model.Value, restored))
            {
                model.OnNext(restored);
            }
        }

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
    /// Applies one distinct user edit. The same exact comparison guards the view
    /// and history. OnNext prevents R3 from dropping a kind or offset change.
    /// </summary>
    public void Edit(T? date)
    {
        var previous = Model.Value;
        if (_updatingView)
        {
            return;
        }

        if (_changeDay is not null)
        {
            date = _changeDay(previous, date);
        }
        if (_comparer.Equals(previous, date))
        {
            UpdateView(previous);
            return;
        }

        Model.OnNext(date);
        _publish?.Invoke(previous, date);
    }

    public void Dispose()
    {
        _undo?.Dispose();
        Value.Dispose();
        _pending.Clear();
    }
}
