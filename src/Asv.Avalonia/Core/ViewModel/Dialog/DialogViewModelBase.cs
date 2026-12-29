using Asv.Common;
using Asv.Modeling;
using R3;

namespace Asv.Avalonia;

public abstract class DialogViewModelBase : ViewModel
{
    protected const string BaseId = "dialog";

    protected DialogViewModelBase(string typeId)
        : base(typeId)
    {
        Events.Catch<UndoEvent<IViewModel>>(e => e.IsHandled = true).DisposeItWith(Disposable);
        Validation.StopPropagation();
    }

    /// <summary>
    /// Gets the combined validity of the dialog and its participating descendants.
    /// </summary>
    public ReadOnlyReactiveProperty<bool> IsValid => Validation.IsValid;

    public virtual void ApplyDialog(ContentDialog dialog)
    {
        return;
    }
}
