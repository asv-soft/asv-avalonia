using Asv.Common;
using R3;

namespace Asv.Avalonia.Example;

public sealed class CustomDialogTextViewModel : ViewModel
{
    public CustomDialogTextViewModel(
        IViewModel parent,
        string message,
        CustomDialogTextConfig? config
    )
        : base("custom-dialog-text")
    {
        Value = new BindableReactiveProperty<string>(message).DisposeItWith(Disposable);
        SetParent(parent);
        if (config is { IsEnabled: true })
        {
            Nested = new CustomDialogTextFieldViewModel(this, config).DisposeItWith(Disposable);
        }
    }

    public BindableReactiveProperty<string> Value { get; }
    public CustomDialogTextFieldViewModel? Nested { get; }

    public override IEnumerable<IViewModel> GetChildren()
    {
        if (Nested is not null)
        {
            yield return Nested;
        }
    }
}
