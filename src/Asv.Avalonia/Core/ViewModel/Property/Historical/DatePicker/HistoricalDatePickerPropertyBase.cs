using Asv.Modeling;
using R3;

namespace Asv.Avalonia;

public abstract class HistoricalDatePickerPropertyBase<T>
    : BindablePropertyBase<T?, T?>,
        IHistoricalProperty<T?>
    where T : struct
{
    private readonly DatePickerPropertyCore<T> _core;

    private protected HistoricalDatePickerPropertyBase(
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

    public sealed override ReactiveProperty<T?> ModelValue => _core.Model;
    public sealed override BindableReactiveProperty<T?> ViewValue => _core.Value;

    protected sealed override Exception? ValidateUserValue(T? userValue) => null;

    protected sealed override ValueTask OnChangedByUser(T? userValue, CancellationToken cancel)
    {
        _core.Edit(userValue);
        return ValueTask.CompletedTask;
    }

    protected sealed override void OnChangeByModel(T? modelValue) =>
        _core.Dispatch(() => _core.UpdateView(modelValue));
}
