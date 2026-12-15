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
            static (current, selected) =>
                new DateTimeOffset(selected.Date, current.Offset).Add(current.TimeOfDay),
            static value => value,
            static value => value
        );

    // MessagePack normalizes DateTime to UTC, which can change the calendar day.
    public static DatePickerPropertyCore<DateTime> Create(
        ReactiveProperty<DateTime?> model,
        IUndoController? undo,
        string changeId
    ) =>
        DatePickerPropertyCore<DateTime>.Create<(long Ticks, DateTimeKind Kind)>(
            model,
            undo,
            changeId,
            static (current, selected) =>
                DateTime.SpecifyKind(selected.Date, current.Kind).Add(current.TimeOfDay),
            static value => (value.Ticks, value.Kind),
            static value => new DateTime(value.Ticks, value.Kind)
        );
}

internal sealed class DatePickerPropertyCore<T> : IDisposable
    where T : struct
{
    private readonly ConcurrentQueue<Action> _pending = new();
    private readonly Func<T, T, T> _changeDay;
    private IDisposable? _undo;
    private Action<T?, T?>? _publish;
    private bool _updatingView;

    private DatePickerPropertyCore(ReactiveProperty<T?> model, Func<T, T, T> changeDay)
    {
        ArgumentNullException.ThrowIfNull(model);
        Model = model;
        _changeDay = changeDay;
    }

    public static DatePickerPropertyCore<T> Create<TStored>(
        ReactiveProperty<T?> model,
        IUndoController? undo,
        string changeId,
        Func<T, T, T> changeDay,
        Func<T, TStored> save,
        Func<TStored, T> load
    )
        where TStored : struct
    {
        var core = new DatePickerPropertyCore<T>(model, changeDay);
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
    public BindableReactiveProperty<T?> Value { get; } = new();

    // Synchronous UI notifications must not overtake pending background values or errors.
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

    public void Edit(T? date)
    {
        var previous = Model.Value;
        if (_updatingView)
        {
            return;
        }

        if (previous is { } current && date is { } selected)
        {
            date = _changeDay(current, selected);
        }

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
