using Asv.Modeling;
using R3;

namespace Asv.Avalonia;

public abstract class PropertyDatePickerReactiveBase<T> : PropertyViewModel
    where T : struct
{
    private protected PropertyDatePickerReactiveBase(
        string id,
        bool enableUndo,
        Func<IUndoController?, DatePickerPropertyCore<T>> create
    )
        : base(id)
    {
        var core = create(enableUndo ? Undo : null).AddTo(ref DisposableBag);
        Value = core.Value;
        core.Model.Subscribe(OnDateChanged, OnError, OnCompleted).AddTo(ref DisposableBag);
        Value.Skip(1).Subscribe(core.Edit).AddTo(ref DisposableBag);
        return;

        void OnDateChanged(T? date) =>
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

    public BindableReactiveProperty<T?> Value { get; }
}
