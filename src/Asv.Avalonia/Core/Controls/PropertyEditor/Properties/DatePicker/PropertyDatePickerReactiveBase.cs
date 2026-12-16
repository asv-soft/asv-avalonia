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
        Core = create(enableUndo ? Undo : null).AddTo(ref DisposableBag);
        Core.Model.Subscribe(OnDateChanged, OnError, OnCompleted).AddTo(ref DisposableBag);
        Value.Skip(1).Subscribe(Core.Edit).AddTo(ref DisposableBag);
        return;

        void OnDateChanged(T? date) =>
            Core.Dispatch(() =>
            {
                Core.UpdateView(date);
                ClearModelErrors();
                MarkUpdated();
            });

        void OnError(Exception error) => Core.Dispatch(() => ApplyErrorFromModel(error));

        void OnCompleted(Result result)
        {
            if (result.Exception is { } error)
            {
                OnError(error);
            }
        }
    }

    private protected DatePickerPropertyCore<T> Core { get; }

    /// <summary>Gets the committed date. Programmatic writes apply immediately.</summary>
    public BindableReactiveProperty<T?> Value => Core.Value;
}
