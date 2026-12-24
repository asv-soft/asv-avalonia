using Asv.Modeling;
using R3;

namespace Asv.Avalonia;

public sealed class HistoricalDateProperty
    : BindablePropertyBase<DateTime?, DateTime?>,
        IHistoricalProperty<DateTime?>
{
    private readonly DatePropertyCore _core;

    public HistoricalDateProperty(string id, ReactiveProperty<DateTime?> modelValue)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(modelValue);
        ModelValue = modelValue;
        ViewValue = new BindableReactiveProperty<DateTime?>().AddTo(ref DisposableBag);
        _core = new DatePropertyCore(modelValue, Undo, "default").AddTo(ref DisposableBag);
        ModelValue.Subscribe(OnChangeByModel).AddTo(ref DisposableBag);
        ViewValue
            .Skip(1)
            .SubscribeAwait(OnChangedByUser, AwaitOperation.Drop)
            .AddTo(ref DisposableBag);
    }

    public override ReactiveProperty<DateTime?> ModelValue { get; }
    public override BindableReactiveProperty<DateTime?> ViewValue { get; }

    public override IEnumerable<IViewModel> GetChildren() => [];

    protected override Exception? ValidateUserValue(DateTime? userValue) => null;

    protected override void OnChangeByModel(DateTime? modelValue) => ViewValue.Value = modelValue;

    protected override ValueTask OnChangedByUser(DateTime? userValue, CancellationToken cancel)
    {
        _core.Apply(userValue);
        return ValueTask.CompletedTask;
    }
}
