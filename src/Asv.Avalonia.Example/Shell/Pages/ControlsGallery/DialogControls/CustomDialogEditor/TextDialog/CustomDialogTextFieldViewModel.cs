using Asv.Common;
using Asv.Modeling;
using R3;

namespace Asv.Avalonia.Example;

public sealed class CustomDialogTextFieldViewModel : ViewModel
{
    public CustomDialogTextFieldViewModel(
        IViewModel parent,
        CustomDialogTextConfig config,
        int depth = 0
    )
        : base($"custom-dialog-nested-text-{depth}")
    {
        Value = new BindableReactiveProperty<string>(config.Value ?? string.Empty).DisposeItWith(
            Disposable
        );
        IsRequired = config.IsRequired;
        SetParent(parent);
        Value
            .EnableValidationRoutable(Validate, this, isForceValidation: true)
            .DisposeItWith(Disposable);
        if (
            depth < CustomDialogTextEditorViewModel.MaxDepth
            && config.Child is { IsEnabled: true } child
        )
        {
            Child = new CustomDialogTextFieldViewModel(this, child, depth + 1).DisposeItWith(
                Disposable
            );
        }
    }

    public BindableReactiveProperty<string> Value { get; }
    public bool IsRequired { get; }
    public CustomDialogTextFieldViewModel? Child { get; }

    public override IEnumerable<IViewModel> GetChildren()
    {
        if (Child is not null)
        {
            yield return Child;
        }
    }

    private ValidationResult Validate(string value) =>
        IsRequired && string.IsNullOrWhiteSpace(value)
            ? ValidationResult.FailAsNullOrWhiteSpace
            : ValidationResult.Success;
}
