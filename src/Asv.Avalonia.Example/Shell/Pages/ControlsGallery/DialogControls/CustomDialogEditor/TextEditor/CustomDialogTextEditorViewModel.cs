using Asv.Common;
using Asv.Modeling;
using R3;

namespace Asv.Avalonia.Example;

public sealed class CustomDialogTextEditorViewModel : ViewModel
{
    public const int MaxDepth = 2;
    private readonly Subject<Unit> _changed;

    public CustomDialogTextEditorViewModel()
        : this(0)
    {
        DesignTime.ThrowIfNotDesignMode();
        Restore(CustomDialogDesignData.CreateText());
    }

    public CustomDialogTextEditorViewModel(int depth)
        : base(
            "custom-dialog-text-editor",
            new NavArgs(
                ("depth", depth.ToString(System.Globalization.CultureInfo.InvariantCulture))
            )
        )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(depth, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(depth, MaxDepth);
        _changed = new Subject<Unit>().DisposeItWith(Disposable);
        IsEnabled = new BindableReactiveProperty<bool>(false).DisposeItWith(Disposable);
        Value = new BindableReactiveProperty<string>(string.Empty).DisposeItWith(Disposable);
        IsRequired = new BindableReactiveProperty<bool>(false).DisposeItWith(Disposable);
        RegisterUndo(nameof(IsEnabled), IsEnabled);
        RegisterUndo(nameof(Value), Value);
        RegisterUndo(nameof(IsRequired), IsRequired);
        IsEnabled.Skip(1).Subscribe(_ => _changed.OnNext(Unit.Default)).DisposeItWith(Disposable);
        Value.Skip(1).Subscribe(_ => _changed.OnNext(Unit.Default)).DisposeItWith(Disposable);
        IsRequired.Skip(1).Subscribe(_ => _changed.OnNext(Unit.Default)).DisposeItWith(Disposable);

        if (depth < MaxDepth)
        {
            Child = new CustomDialogTextEditorViewModel(depth + 1).DisposeItWith(Disposable);
            Child.SetParent(this);
            Child.Changed.Subscribe(_ => _changed.OnNext(Unit.Default)).DisposeItWith(Disposable);
        }
    }

    public BindableReactiveProperty<bool> IsEnabled { get; }
    public BindableReactiveProperty<string> Value { get; }
    public BindableReactiveProperty<bool> IsRequired { get; }
    public CustomDialogTextEditorViewModel? Child { get; }
    public Observable<Unit> Changed => _changed;

    public CustomDialogTextConfig Capture() =>
        new()
        {
            IsEnabled = IsEnabled.Value,
            Value = Value.Value,
            IsRequired = IsRequired.Value,
            Child = Child?.Capture(),
        };

    public void Restore(CustomDialogTextConfig? config)
    {
        using var suppression = Undo.SuppressChangePublication();
        IsEnabled.Value = config?.IsEnabled ?? false;
        Value.Value = config?.Value ?? string.Empty;
        IsRequired.Value = config?.IsRequired ?? false;
        Child?.Restore(config?.Child);
    }

    private void RegisterUndo<T>(string name, BindableReactiveProperty<T> property)
    {
        var sink = Undo.Register<ValueUndoChange<T>>(
                name,
                (change, _) =>
                {
                    property.Value = change.OldValue;
                    return ValueTask.CompletedTask;
                },
                (change, _) =>
                {
                    property.Value = change.NewValue;
                    return ValueTask.CompletedTask;
                }
            )
            .DisposeItWith(Disposable);
        property
            .Pairwise()
            .Subscribe(change => sink.PublishUpdate(change.Previous, change.Current))
            .DisposeItWith(Disposable);
    }

    public override IEnumerable<IViewModel> GetChildren()
    {
        if (Child is not null)
        {
            yield return Child;
        }
    }
}
