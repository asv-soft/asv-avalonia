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
}

/// <summary>Reflects accepted model values while the picker owns unconfirmed text.</summary>
/// <remarks>
/// Change picker settings on the UI thread. The caller owns the model and may
/// publish model values from a background thread.
/// </remarks>
public abstract class PropertyDatePickerReactive<T> : PropertyViewModel, IDatePickerEditor
    where T : struct
{
    private int _modelVersion;

    private protected PropertyDatePickerReactive(
        string id,
        Func<IUndoController, DatePickerPropertyCore<T>> create
    )
        : base(id)
    {
        Core = create(Undo).AddTo(ref DisposableBag);
        CancelCommand = new ReactiveCommand(_ => Cancel()).AddTo(ref DisposableBag);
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

    /// <summary>The latest model value delivered to the UI thread.</summary>
    public IReadOnlyBindableReactiveProperty<T?> Value => Core.Value;

    /// <summary>True when the picker has no pending text.</summary>
    public bool IsSync
    {
        get;
        internal set => SetField(ref field, value);
    } = true;

    public ReactiveCommand CancelCommand { get; }

    internal bool TryApplyFromPicker(T? value)
    {
        if (Core.Comparer.Equals(Value.Value, value))
        {
            return true;
        }

        // A queued change invalidates the edit even if a later update restores the old value.
        var version = _modelVersion;
        Core.ApplyPending();
        if (version == _modelVersion && !Core.Value.IsDisposed && !Core.Model.IsCompletedOrDisposed)
        {
            Core.Edit(value);
        }
        return Core.Comparer.Equals(Value.Value, value);
    }

    /// <summary>Discards pending text without recording a change.</summary>
    public void Cancel() => Core.Dispatch(() => IsSync = true);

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
        if (Core.Comparer.Equals(Value.Value, value))
        {
            return;
        }

        _modelVersion++;
        Core.UpdateView(value);
        IsSync = true;
        MarkUpdated();
    }

    private void OnError(Exception error) => Core.Dispatch(() => ApplyErrorFromModel(error));

    private void OnCompleted(Result result)
    {
        if (result.Exception is { } error)
        {
            OnError(error);
        }
    }
}
