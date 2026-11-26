using Asv.Common;
using Avalonia.Controls;
using R3;

namespace Asv.Avalonia.Example;

public sealed class CustomDialogTextContentViewModel : DialogViewModelBase
{
    public const string ViewModelId = $"{BaseId}-custom-text";
    private readonly SerialDisposable _applyDialog = new();

    public CustomDialogTextContentViewModel()
        : this("Main text is display-only.", CustomDialogDesignData.CreateText())
    {
        DesignTime.ThrowIfNotDesignMode();
    }

    public CustomDialogTextContentViewModel(string message, CustomDialogTextConfig? config = null)
        : base(ViewModelId)
    {
        _applyDialog.DisposeItWith(Disposable);
        Text = new CustomDialogTextViewModel(this, message, config).DisposeItWith(Disposable);
    }

    public CustomDialogTextViewModel Text { get; }

    public override void ApplyDialog(ContentDialog dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        var enabled = dialog.IsPrimaryButtonEnabled;
        _applyDialog.Disposable = IsValid.Subscribe(valid =>
            dialog.IsPrimaryButtonEnabled = enabled && valid
        );
    }

    public override IEnumerable<IViewModel> GetChildren()
    {
        yield return Text;
    }
}
