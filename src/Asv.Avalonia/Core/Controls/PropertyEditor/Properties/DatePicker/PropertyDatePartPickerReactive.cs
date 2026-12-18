using R3;

namespace Asv.Avalonia;

/// <summary>Edits a standalone day, month or year without constructing a calendar date.</summary>
public sealed class PropertyDatePartPickerReactive : PropertyDatePickerReactive<int>
{
    public PropertyDatePartPickerReactive()
        : this(
            DesignTime.Id.TypeId,
            new ReactiveProperty<int?>(DateTime.Today.Year),
            enableUndo: false
        )
    {
        DesignTime.ThrowIfNotDesignMode();
        Core.Model.AddTo(ref DisposableBag);
        Header = "Departure year";
        ShortHeader = "Year";
        Part = DatePart.Year;
    }

    public PropertyDatePartPickerReactive(
        string id,
        ReactiveProperty<int?> model,
        bool enableUndo = true
    )
        : base(id, undo => DatePickerPropertyCore.Create(model, enableUndo ? undo : null, "Value"))
    { }

    private protected override bool IsAllowed(int value) =>
        DatePickerValidator.IsAllowed(
            value,
            DatePickerValidator.GetPartRange(Part, Minimum, Maximum)
        );

    /// <inheritdoc cref="DatePartPicker.Part"/>
    public DatePart Part
    {
        get;
        set => SetField(ref field, value);
    }

    /// <inheritdoc cref="DatePartPicker.Minimum"/>
    public int? Minimum
    {
        get;
        set => SetField(ref field, value);
    }

    /// <inheritdoc cref="DatePartPicker.Maximum"/>
    public int? Maximum
    {
        get;
        set => SetField(ref field, value);
    }
}
