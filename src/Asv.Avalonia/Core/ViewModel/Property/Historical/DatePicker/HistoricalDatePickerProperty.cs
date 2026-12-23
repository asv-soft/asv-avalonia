/*
using R3;

namespace Asv.Avalonia;

/// <summary>Creates an undoable property for a date or a standalone numeric date part.</summary>
public static class HistoricalDatePickerProperty
{
    public static HistoricalDatePickerProperty<DateOnly> Create(
        string id,
        ReactiveProperty<DateOnly?> model
    ) => new(id, model);

    public static HistoricalDatePickerProperty<DateTime> Create(
        string id,
        ReactiveProperty<DateTime?> model
    ) => new(id, model);

    public static HistoricalDatePickerProperty<DateTimeOffset> Create(
        string id,
        ReactiveProperty<DateTimeOffset?> model
    ) => new(id, model);

    public static HistoricalDatePickerProperty<int> Create(
        string id,
        ReactiveProperty<int?> model
    ) => new(id, model);
}

/// <summary>
/// Commits accepted picker values immediately. Undo and redo update the model
/// through the same path as external changes.
/// </summary>
/// <remarks>
/// The caller owns the model and must publish changes on the UI thread.
/// Dispose this property to release its subscriptions.
/// </remarks>
public sealed class HistoricalDatePickerProperty<T>
    : BindablePropertyBase<T?, T?>,
        IHistoricalProperty<T?>
    where T : struct
{
    private readonly DatePickerPropertyCore<T> _core;

    internal HistoricalDatePickerProperty(string id, ReactiveProperty<T?> model)
        : base(id)
    {
        _core = DatePickerPropertyCore.Create(model, Undo, "default").AddTo(ref DisposableBag);
        ViewValue.EnableValidation(ValidateUserValue);
        ModelValue.Subscribe(OnChangeByModel).AddTo(ref DisposableBag);
        ViewValue
            .Skip(1)
            .SubscribeAwait(OnChangedByUser, AwaitOperation.Drop)
            .AddTo(ref DisposableBag);
    }

    public override ReactiveProperty<T?> ModelValue => _core.Model;
    public override BindableReactiveProperty<T?> ViewValue => _core.Value;

    protected override Exception? ValidateUserValue(T? userValue) => null;

    protected override ValueTask OnChangedByUser(T? userValue, CancellationToken cancel)
    {
        _core.Edit(userValue);
        return ValueTask.CompletedTask;
    }

    /// <summary>An earlier subscriber may already have normalized the incoming value.</summary>
    protected override void OnChangeByModel(T? modelValue) => _core.UpdateView(ModelValue.Value);
}
*/
