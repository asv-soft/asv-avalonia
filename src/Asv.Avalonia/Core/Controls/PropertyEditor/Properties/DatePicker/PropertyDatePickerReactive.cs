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
/// The caller owns the model. Change picker settings and publish model updates on the UI thread.
/// </remarks>
public abstract class PropertyDatePickerReactive<T> : PropertyViewModel, IDatePickerEditor
    where T : struct
{
    private protected PropertyDatePickerReactive(
        string id,
        Func<IUndoController, DatePickerPropertyCore<T>> create
    )
        : base(id)
    {
        Core = create(Undo).AddTo(ref DisposableBag);
        CancelCommand = new ReactiveCommand(_ => Cancel()).AddTo(ref DisposableBag);
        Core.Model.Subscribe(_ => OnModelChanged(), ApplyErrorFromModel, OnCompleted)
            .AddTo(ref DisposableBag);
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

    /// <summary>The latest accepted model value.</summary>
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

        if (!Core.Value.IsDisposed && !Core.Model.IsCompletedOrDisposed)
        {
            Core.Edit(value);
        }
        return Core.Comparer.Equals(Value.Value, value);
    }

    /// <summary>Discards pending text without recording a change.</summary>
    public void Cancel() => IsSync = true;

    /// <summary>An earlier subscriber may already have normalized the incoming value.</summary>
    private void OnModelChanged()
    {
        var value = Core.Model.Value;
        ClearModelErrors();
        if (Core.Comparer.Equals(Value.Value, value))
        {
            return;
        }

        Core.UpdateView(value);
        MarkUpdated();
    }

    private void OnCompleted(Result result)
    {
        if (result.Exception is { } error)
        {
            ApplyErrorFromModel(error);
        }
    }
}
