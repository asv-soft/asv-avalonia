using Asv.Modeling;
using R3;

namespace Asv.Avalonia;

/// <summary>Creates an undoable property for a date or a standalone numeric date part.</summary>
public static class HistoricalDatePickerProperty
{
    public static HistoricalDatePickerProperty<DateOnly> Create(
        string id,
        ReactiveProperty<DateOnly?> model
    ) => new(id, undo => DatePickerPropertyCore.Create(model, undo, "default"));

    public static HistoricalDatePickerProperty<DateTime> Create(
        string id,
        ReactiveProperty<DateTime?> model
    ) => new(id, undo => DatePickerPropertyCore.Create(model, undo, "default"));

    public static HistoricalDatePickerProperty<DateTimeOffset> Create(
        string id,
        ReactiveProperty<DateTimeOffset?> model
    ) => new(id, undo => DatePickerPropertyCore.Create(model, undo, "default"));

    public static HistoricalDatePickerProperty<int> Create(
        string id,
        ReactiveProperty<int?> model
    ) => new(id, undo => DatePickerPropertyCore.Create(model, undo, "default"));
}

/// <summary>
/// Commits accepted picker values immediately. Model updates and undo or redo
/// refresh the view on the UI thread without recording a new edit.
/// </summary>
/// <remarks>The caller owns the model. Dispose this property to release its subscriptions.</remarks>
public sealed class HistoricalDatePickerProperty<T>
    : BindablePropertyBase<T?, T?>,
        IHistoricalProperty<T?>
    where T : struct
{
    private readonly DatePickerPropertyCore<T> _core;

    internal HistoricalDatePickerProperty(
        string id,
        Func<IUndoController, DatePickerPropertyCore<T>> create
    )
        : base(id)
    {
        _core = create(Undo).AddTo(ref DisposableBag);
        ViewValue.EnableValidation(ValidateUserValue);
        ModelValue.Subscribe(OnChangeByModel).AddTo(ref DisposableBag);
        ViewValue
            .Skip(1)
            .SubscribeAwait(OnChangedByUser, AwaitOperation.Drop)
            .AddTo(ref DisposableBag);
    }

    public override ReactiveProperty<T?> ModelValue => _core.Model;
    public override BindableReactiveProperty<T?> ViewValue => _core.Value;

    internal void ApplyPending() => _core.ApplyPending();

    protected override Exception? ValidateUserValue(T? userValue) => null;

    protected override ValueTask OnChangedByUser(T? userValue, CancellationToken cancel)
    {
        _core.Edit(userValue);
        return ValueTask.CompletedTask;
    }

    /// <summary>Capture the value accepted by earlier subscribers before dispatching to the UI.</summary>
    protected override void OnChangeByModel(T? modelValue)
    {
        var current = ModelValue.Value;
        _core.Dispatch(() => _core.UpdateView(current));
    }
}
