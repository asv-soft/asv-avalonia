/*
using Asv.Modeling;
using R3;

namespace Asv.Avalonia;

/// <summary>Records complete values after the picker has resolved all hidden components.</summary>
internal static class DatePickerPropertyCore
{
    public static DatePickerPropertyCore<T> Create<T>(
        ReactiveProperty<T?> model,
        IUndoController? undo,
        string changeId,
        Action<T?>? applyHistory = null
    )
        where T : struct
    {
        var core = new DatePickerPropertyCore<T>(model);
        if (undo is null)
        {
            return core;
        }

        applyHistory ??= core.ApplyModelValue;
        if (
            core is DatePickerPropertyCore<DateTime> time
            && applyHistory is Action<DateTime?> applyTime
        )
        {
            // Store ticks and kind separately so MessagePack's UTC conversion cannot change the day.
            time.RegisterHistory<(long Ticks, DateTimeKind Kind)>(
                undo,
                changeId,
                applyTime,
                static value => (value.Ticks, value.Kind),
                static value => new DateTime(value.Ticks, value.Kind)
            );
        }
        else
        {
            core.RegisterHistory<T>(
                undo,
                changeId,
                applyHistory,
                static value => value,
                static value => value
            );
        }
        return core;
    }
}

internal sealed class DatePickerPropertyCore<T> : IDisposable
    where T : struct
{
    private IDisposable? _undo;
    private Action<T?, T?>? _publish;
    private bool _updatingView;

    internal DatePickerPropertyCore(ReactiveProperty<T?> model)
    {
        ArgumentNullException.ThrowIfNull(model);
        Model = model;
        Value = new BindableReactiveProperty<T?>(null, Comparer);
    }

    public ReactiveProperty<T?> Model { get; }
    public BindableReactiveProperty<T?> Value { get; }

    public IEqualityComparer<T?> Comparer { get; } =
        DatePickerComparers.DateTime as IEqualityComparer<T?>
        ?? DatePickerComparers.DateTimeOffset as IEqualityComparer<T?>
        ?? EqualityComparer<T?>.Default;

    internal void RegisterHistory<TStored>(
        IUndoController undo,
        string changeId,
        Action<T?> apply,
        Func<T, TStored> save,
        Func<TStored, T> load
    )
        where TStored : struct
    {
        var sink = undo.RegisterValue<TStored?>(changeId, Restore, Restore);
        _undo = sink;

        // PublishUpdate would compare the values again and discard offset-only edits.
        _publish = (previous, next) =>
            sink.Publish(
                new ValueUndoChange<TStored?>
                {
                    Operation = ChangeOperation.Update,
                    OldValue = Store(previous),
                    NewValue = Store(next),
                }
            );

        void Restore(TStored? value) => apply(value is { } date ? load(date) : null);
        TStored? Store(T? value) => value is { } date ? save(date) : null;
    }

    public void ApplyModelValue(T? value)
    {
        if (!Comparer.Equals(Model.Value, value))
        {
            Model.OnNext(value);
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
    }
}
*/
