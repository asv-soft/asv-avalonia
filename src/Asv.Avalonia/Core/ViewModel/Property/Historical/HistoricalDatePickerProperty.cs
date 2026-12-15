using R3;

namespace Asv.Avalonia;

public sealed class HistoricalDatePickerProperty
    : BindablePropertyBase<DateTimeOffset?, DateTimeOffset?>,
        IHistoricalProperty<DateTimeOffset?>
{
    private readonly DatePickerPropertyCore _core;

    public HistoricalDatePickerProperty(string id, ReactiveProperty<DateTimeOffset?> modelValue)
        : base(id)
    {
        ModelValue = modelValue;
        _core = new DatePickerPropertyCore(modelValue, Undo, "default").AddTo(ref DisposableBag);
        ViewValue.EnableValidation(ValidateUserValue);
        ModelValue.Subscribe(OnChangeByModel).AddTo(ref DisposableBag);
        ViewValue
            .Skip(1)
            .SubscribeAwait(OnChangedByUser, AwaitOperation.Drop)
            .AddTo(ref DisposableBag);
    }

    public override ReactiveProperty<DateTimeOffset?> ModelValue { get; }
    public override BindableReactiveProperty<DateTimeOffset?> ViewValue => _core.Value;

    protected override Exception? ValidateUserValue(DateTimeOffset? userValue) => null;

    protected override ValueTask OnChangedByUser(
        DateTimeOffset? userValue,
        CancellationToken cancel
    )
    {
        _core.Edit(userValue);
        return ValueTask.CompletedTask;
    }

    protected override void OnChangeByModel(DateTimeOffset? modelValue) =>
        _core.Dispatch(() => _core.UpdateView(modelValue));
}
