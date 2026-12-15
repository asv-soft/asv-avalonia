using R3;

namespace Asv.Avalonia;

public sealed class PropertyDatePickerReactive : PropertyViewModel
{
    public PropertyDatePickerReactive(
        string id,
        ReactiveProperty<DateTimeOffset?> model,
        bool enableUndo = true
    )
        : base(id)
    {
        var core = new DatePickerPropertyCore(model, enableUndo ? Undo : null, "Value").AddTo(
            ref DisposableBag
        );
        Value = core.Value;
        model.Subscribe(OnDateChanged, OnError, OnCompleted).AddTo(ref DisposableBag);
        Value.Skip(1).Subscribe(core.Edit).AddTo(ref DisposableBag);
        return;

        void OnDateChanged(DateTimeOffset? date) =>
            core.Dispatch(() =>
            {
                core.UpdateView(date);
                ClearModelErrors();
                MarkUpdated();
            });

        void OnError(Exception error) => core.Dispatch(() => ApplyErrorFromModel(error));

        void OnCompleted(Result result)
        {
            if (result.Exception is { } error)
            {
                OnError(error);
            }
        }
    }

    public BindableReactiveProperty<DateTimeOffset?> Value { get; }
}
