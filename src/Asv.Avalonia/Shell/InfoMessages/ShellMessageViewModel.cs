using System.Windows.Input;
using Asv.Common;
using Asv.Modeling;
using Material.Icons;
using R3;

namespace Asv.Avalonia;

public class ShellMessageViewModel : ViewModel
{
    private readonly ShellMessage _message;

    public ShellMessageViewModel(
        string typeId,
        ReactiveCommand<ShellMessageViewModel> closeCommand,
        ShellMessage message
    )
        : base(typeId)
    {
        _message = message;
        CloseCommand = closeCommand;
        if (message.Duration != null)
        {
            Observable
                .Timer(message.Duration.Value)
                .Subscribe(x => CloseCommand.Execute(this))
                .DisposeItWith(Disposable);
        }
    }

    public ReactiveCommand<ShellMessageViewModel> CloseCommand { get; }
    public MaterialIconKind? Icon => _message.Icon;
    public string Title => _message.Title;
    public string Message => _message.Message;
    public ShellErrorState Severity => _message.Severity;
    public AsvColorKind SeverityColor =>
        Severity switch
        {
            ShellErrorState.Error => AsvColorKind.Error,
            ShellErrorState.Warning => AsvColorKind.Warning,
            ShellErrorState.Success => AsvColorKind.Success,
            _ => AsvColorKind.None,
        };
    public string? CommandTitle => _message.CommandTitle;
    public ICommand? Command => _message.Command;
    public object? CommandParam => _message.CommandParam;
    public string? Description => _message.Description;

    public override IEnumerable<IViewModel> GetChildren()
    {
        return [];
    }
}
