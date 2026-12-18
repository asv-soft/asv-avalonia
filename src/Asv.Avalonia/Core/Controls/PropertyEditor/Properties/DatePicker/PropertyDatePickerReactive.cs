using Asv.Modeling;
using R3;

namespace Asv.Avalonia;

/// <summary>Creates a Property Editor draft for a nullable date or a numeric date part.</summary>
public static class PropertyDatePickerReactive
{
    public static PropertyDatePickerReactive<DateOnly> Create(
        string id,
        ReactiveProperty<DateOnly?> model,
        bool enableUndo = true
    ) => new(id, undo => DatePickerPropertyCore.Create(model, enableUndo ? undo : null, "Value"));

    public static PropertyDatePickerReactive<DateTime> Create(
        string id,
        ReactiveProperty<DateTime?> model,
        bool enableUndo = true
    ) => new(id, undo => DatePickerPropertyCore.Create(model, enableUndo ? undo : null, "Value"));

    public static PropertyDatePickerReactive<DateTimeOffset> Create(
        string id,
        ReactiveProperty<DateTimeOffset?> model,
        bool enableUndo = true
    ) => new(id, undo => DatePickerPropertyCore.Create(model, enableUndo ? undo : null, "Value"));

    public static PropertyDatePickerReactive<int> Create(
        string id,
        ReactiveProperty<int?> model,
        bool enableUndo = true
    ) => new(id, undo => DatePickerPropertyCore.Create(model, enableUndo ? undo : null, "Value"));
}

/// <summary>
/// Keeps a typed draft until confirmation. A distinct model value supersedes the draft,
/// including changes to the timestamp's kind or offset.
/// </summary>
/// <remarks>The caller owns the model. Edit the draft on the UI thread.</remarks>
public class PropertyDatePickerReactive<T> : PropertyViewModel, ISupportCancel
    where T : struct
{
    private T? _committed;

    internal PropertyDatePickerReactive(
        string id,
        Func<IUndoController, DatePickerPropertyCore<T>> create
    )
        : base(id)
    {
        Core = create(Undo).AddTo(ref DisposableBag);
        ApplyFromUserCommand = new ReactiveCommand(_ => ApplyFromUser()).AddTo(ref DisposableBag);
        CancelCommand = new ReactiveCommand(_ => Cancel()).AddTo(ref DisposableBag);
        Value.Skip(1).Subscribe(_ => UpdateSync()).AddTo(ref DisposableBag);
        Core.Model.Subscribe(_ => OnModelChanged(), OnError, OnCompleted).AddTo(ref DisposableBag);
    }

    private protected DatePickerPropertyCore<T> Core { get; }

    /// <summary>The last valid selection or parsed input. A pending clear is represented by null.</summary>
    public BindableReactiveProperty<T?> Value => Core.Value;

    /// <summary>True when the editor has no pending text and its value matches the model.</summary>
    public bool IsSync
    {
        get;
        private set => SetField(ref field, value);
    } = true;

    /// <summary>Unparsed text belongs to the picker and prevents committing an earlier selection.</summary>
    internal bool HasPendingText
    {
        get;
        set
        {
            field = value;
            UpdateSync();
        }
    }

    public ReactiveCommand ApplyFromUserCommand { get; }
    public ReactiveCommand CancelCommand { get; }

    /// <summary>Processes earlier model notifications before committing a distinct, valid draft once.</summary>
    public void ApplyFromUser() =>
        Core.Dispatch(() =>
        {
            if (!IsSync && !HasPendingText && !Core.Model.IsCompletedOrDisposed)
            {
                Core.Edit(Value.Value);
            }
        });

    /// <summary>Restores the latest model value without recording a change.</summary>
    public void Cancel() => Core.Dispatch(RestoreDraft);

    /// <summary>
    /// An earlier subscriber may already have normalized the incoming value.
    /// Capture the current value before dispatch to preserve the order of queued updates.
    /// </summary>
    private void OnModelChanged()
    {
        var current = Core.Model.Value;
        Core.Dispatch(() => ApplyFromModel(current));
    }

    private void ApplyFromModel(T? value)
    {
        ClearModelErrors();
        if (Core.Comparer.Equals(_committed, value))
        {
            return;
        }

        _committed = value;
        RestoreDraft();
        MarkUpdated();
    }

    private void RestoreDraft()
    {
        Core.UpdateView(_committed);
        HasPendingText = false;
    }

    private void UpdateSync() =>
        IsSync = !HasPendingText && Core.Comparer.Equals(_committed, Value.Value);

    private void OnError(Exception error) => Core.Dispatch(() => ApplyErrorFromModel(error));

    private void OnCompleted(Result result)
    {
        if (result.Exception is { } error)
        {
            OnError(error);
        }
    }
}
