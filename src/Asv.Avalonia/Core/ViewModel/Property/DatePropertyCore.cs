using Asv.Modeling;
using R3;
using DateSnapshot = System.ValueTuple<long, System.DateTimeKind>;

namespace Asv.Avalonia;

internal sealed class DatePropertyCore : IDisposable
{
    private readonly ReactiveProperty<DateTime?> _model;
    private readonly IUndoChangeSink<ValueUndoChange<DateSnapshot?>>? _sink;

    public DatePropertyCore(
        ReactiveProperty<DateTime?> model,
        IUndoController undo,
        string changeId,
        bool enableUndo = true
    )
    {
        _model = model;
        if (enableUndo)
        {
            _sink = undo.RegisterValue<DateSnapshot?>(changeId, Restore, Restore);
        }
    }

    public void Apply(DateTime? date)
    {
        var previous = _model.Value;
        if (previous == date)
        {
            return;
        }

        _model.Value = date;
        _sink?.PublishUpdate(Snapshot(previous), Snapshot(date));
    }

    // MessagePack converts local DateTime values to UTC, which can change the calendar day.
    private static DateSnapshot? Snapshot(DateTime? date) =>
        date is { } value ? (value.Ticks, value.Kind) : null;

    private void Restore(DateSnapshot? snapshot) =>
        _model.Value = snapshot is DateSnapshot(var ticks, var kind)
            ? new DateTime(ticks, kind)
            : null;

    public void Dispose() => _sink?.Dispose();
}
