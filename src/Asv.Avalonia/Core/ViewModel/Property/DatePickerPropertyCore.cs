using System.Collections.Concurrent;
using Asv.Modeling;
using Avalonia.Threading;
using R3;

namespace Asv.Avalonia;

/// <summary>Records complete values after the picker has resolved all hidden components.</summary>
internal static class DatePickerPropertyCore
{
    public static DatePickerPropertyCore<DateOnly> Create(
        ReactiveProperty<DateOnly?> model,
        IUndoController? undo,
        string changeId
    ) => CreateDirect(model, undo, changeId);

    public static DatePickerPropertyCore<int> Create(
        ReactiveProperty<int?> model,
        IUndoController? undo,
        string changeId
    ) => CreateDirect(model, undo, changeId);

    public static DatePickerPropertyCore<DateTimeOffset> Create(
        ReactiveProperty<DateTimeOffset?> model,
        IUndoController? undo,
        string changeId
    ) => CreateDirect(model, undo, changeId, DatePickerComparers.DateTimeOffset);

    /// <summary>
    /// Stores ticks and kind separately so MessagePack's UTC conversion cannot
    /// change the calendar day.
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
            static value => (value.Ticks, value.Kind),
            static value => new DateTime(value.Ticks, value.Kind)
        );

    private static DatePickerPropertyCore<T> CreateDirect<T>(
        ReactiveProperty<T?> model,
        IUndoController? undo,
        string changeId,
        IEqualityComparer<T?>? comparer = null
    )
        where T : struct =>
        DatePickerPropertyCore<T>.Create<T>(
            model,
            undo,
            changeId,
            comparer ?? EqualityComparer<T?>.Default,
            static value => value,
            static value => value
        );
}

internal sealed class DatePickerPropertyCore<T> : IDisposable
    where T : struct
{
    private readonly ConcurrentQueue<Action> _pending = new();
    private IDisposable? _undo;
    private Action<T?, T?>? _publish;
    private bool _updatingView;

    private DatePickerPropertyCore(ReactiveProperty<T?> model, IEqualityComparer<T?> comparer)
    {
        ArgumentNullException.ThrowIfNull(model);
        Model = model;
        Value = new BindableReactiveProperty<T?>(null, comparer);
        Comparer = comparer;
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
        Func<T, TStored> save,
        Func<TStored, T> load
    )
        where TStored : struct
    {
        var core = new DatePickerPropertyCore<T>(model, comparer);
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

    /// <summary>Compares model values and history entries with the same precision as the picker.</summary>
    public IEqualityComparer<T?> Comparer { get; }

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

    /// <summary>Drains this property's queued updates on the UI thread before an edit reads hidden components.</summary>
    public void ApplyPending()
    {
        Dispatcher.UIThread.VerifyAccess();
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
    /// Synchronous model subscribers may normalize or reject the requested value.
    /// </summary>
    public void Edit(T? date)
    {
        var previous = Model.Value;
        if (_updatingView)
        {
            return;
        }

        if (Comparer.Equals(previous, date))
        {
            UpdateView(previous);
            return;
        }

        Model.OnNext(date);
        var accepted = Model.Value;
        if (!Comparer.Equals(date, accepted))
        {
            UpdateView(accepted);
        }
        if (!Comparer.Equals(previous, accepted))
        {
            _publish?.Invoke(previous, accepted);
        }
    }

    public void Dispose()
    {
        _undo?.Dispose();
        Value.Dispose();
        _pending.Clear();
    }
}
