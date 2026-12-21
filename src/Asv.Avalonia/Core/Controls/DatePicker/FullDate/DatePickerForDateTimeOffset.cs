using Avalonia;
using Avalonia.Data;

namespace Asv.Avalonia;

/// <summary>Edits the calendar day of a nullable <see cref="DateTimeOffset"/> while preserving its time and UTC offset.</summary>
public sealed class DatePickerForDateTimeOffset : CalendarPickerBase
{
    public static readonly DirectProperty<
        DatePickerForDateTimeOffset,
        DateTimeOffset?
    > ValueProperty = AvaloniaProperty.RegisterDirect<DatePickerForDateTimeOffset, DateTimeOffset?>(
        nameof(Value),
        picker => picker.Value,
        (picker, value) => picker.Value = value,
        defaultBindingMode: BindingMode.TwoWay
    );

    /// <summary>Gets or sets the committed value, including its UTC offset.</summary>
    /// <remarks>Equal instants can have different offsets and display different calendar days.</remarks>
    public DateTimeOffset? Value
    {
        get;
        set
        {
            if (SetTimestamp(ValueProperty, ref field, value, DatePickerComparers.DateTimeOffset))
            {
                RefreshValueText();
            }
        }
    }

    public static readonly DirectProperty<
        DatePickerForDateTimeOffset,
        DateTimeOffset?
    > DefaultValueProperty = AvaloniaProperty.RegisterDirect<
        DatePickerForDateTimeOffset,
        DateTimeOffset?
    >(
        nameof(DefaultValue),
        picker => picker.DefaultValue,
        (picker, value) => picker.DefaultValue = value
    );

    /// <summary>
    /// Supplies hidden parts, time and UTC offset when the field is empty.
    /// Without a default, the first edit uses midnight with the local offset on the chosen date.
    /// </summary>
    public DateTimeOffset? DefaultValue
    {
        get;
        set =>
            SetTimestamp(
                DefaultValueProperty,
                ref field,
                value,
                DatePickerComparers.DateTimeOffset
            );
    }

    /// <summary>
    /// Re-read the new object's value after rebinding. Two-way binding can skip
    /// equal instants with a different offset and calendar day.
    /// </summary>
    protected override void OnDataContextEndUpdate()
    {
        base.OnDataContextEndUpdate();
        BindingOperations.GetBindingExpressionBase(this, ValueProperty)?.UpdateTarget();
    }

    protected override (DateOnly? Selected, DateOnly? Default) GetCalendarDates() =>
        (ToDateOnly(Value?.DateTime), ToDateOnly(DefaultValue?.DateTime));

    protected override bool TryApplyDate(DateOnly date)
    {
        var result = DatePickerValidator.CreateDateTimeOffset(date, Value ?? DefaultValue);
        if (result is null)
        {
            return false;
        }

        Value = result;
        return true;
    }

    protected override void ClearValue() => Value = null;
}
