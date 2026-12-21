using System.Globalization;
using Asv.Modeling;
using R3;

namespace Asv.Avalonia;

internal interface IDatePickerEditor : IPropertyViewModel, ISupportCancel
{
    DateInputMode InputMode { get; }
    string? DisplayFormat { get; }
    string? EditFormat { get; }
    bool IsClearable { get; }
    bool IsSync { get; }
    void ApplyFromUser();
}

/// <summary>
/// Keeps a typed draft until confirmation. A distinct model value supersedes the draft,
/// including changes to the timestamp's kind or offset.
/// </summary>
/// <remarks>The caller owns the model. Edit the draft on the UI thread.</remarks>
public abstract class PropertyDatePickerReactive<T> : PropertyViewModel, IDatePickerEditor
    where T : struct
{
    private T? _committed;

    private protected PropertyDatePickerReactive(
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

    /// <inheritdoc cref="DatePickerBase.InputMode"/>
    public DateInputMode InputMode
    {
        get;
        set => SetField(ref field, value);
    }

    /// <inheritdoc cref="DatePickerBase.Culture"/>
    public CultureInfo? Culture
    {
        get;
        set => SetField(ref field, value, ReferenceEqualityComparer.Instance);
    }

    /// <inheritdoc cref="DatePickerBase.DisplayFormat"/>
    public string? DisplayFormat
    {
        get;
        set => SetField(ref field, value);
    }

    /// <inheritdoc cref="DatePickerBase.EditFormat"/>
    public string? EditFormat
    {
        get;
        set => SetField(ref field, value);
    }

    /// <inheritdoc cref="DatePickerBase.IsClearable"/>
    public bool IsClearable
    {
        get;
        set => SetField(ref field, value);
    } = true;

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

    /// <summary>Requests the field's localized validation feedback when limits changed during editing.</summary>
    internal event Action? DraftRejected;

    private protected abstract bool IsAllowed(T value);

    internal void ApplyFromPicker(T? value)
    {
        if (Core.Comparer.Equals(Value.Value, value))
        {
            return;
        }

        Value.Value = value;

        // Direct timestamp properties notify before the picker refreshes its text.
        HasPendingText = false;
        ApplyFromUser();
    }

    /// <summary>Processes earlier model notifications before committing a distinct, valid draft once.</summary>
    public void ApplyFromUser() =>
        Core.Dispatch(() =>
        {
            if (IsSync || HasPendingText || Core.Model.IsCompletedOrDisposed)
            {
                return;
            }

            var draft = Value.Value;
            if (draft is { } value ? !IsAllowed(value) : !IsClearable)
            {
                DraftRejected?.Invoke();
                return;
            }

            Core.Edit(draft);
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
