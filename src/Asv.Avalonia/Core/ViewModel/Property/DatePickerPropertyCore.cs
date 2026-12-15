using System.Collections.Concurrent;
using Asv.Modeling;
using Avalonia.Threading;
using R3;

namespace Asv.Avalonia;

internal sealed class DatePickerPropertyCore : IDisposable
{
    private readonly ReactiveProperty<DateTimeOffset?> _model;
    private readonly IUndoChangeSink<ValueUndoChange<DateTimeOffset?>>? _undo;
    private readonly ConcurrentQueue<Action> _pending = new();
    private bool _updatingView;

    public DatePickerPropertyCore(
        ReactiveProperty<DateTimeOffset?> model,
        IUndoController? undo,
        string changeId
    )
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model;
        _undo = undo?.RegisterValue<DateTimeOffset?>(changeId, SetModel, SetModel);
    }

    public BindableReactiveProperty<DateTimeOffset?> Value { get; } = new();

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

    public void UpdateView(DateTimeOffset? date)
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

    public void Edit(DateTimeOffset? date)
    {
        var previous = _model.Value;
        if (_updatingView || previous == date)
        {
            return;
        }

        SetModel(date);
        _undo?.PublishUpdate(previous, date);
    }

    private void SetModel(DateTimeOffset? date) => _model.Value = date;

    public void Dispose()
    {
        _undo?.Dispose();
        Value.Dispose();
        _pending.Clear();
    }
}
