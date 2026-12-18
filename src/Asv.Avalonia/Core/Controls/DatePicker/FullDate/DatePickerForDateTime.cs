using Avalonia;
using Avalonia.Data;

namespace Asv.Avalonia;

/// <summary>Edits the calendar day of a nullable <see cref="DateTime"/> while preserving its time and kind.</summary>
public sealed class DatePickerForDateTime : CalendarPickerBase
{
    public static readonly DirectProperty<DatePickerForDateTime, DateTime?> ValueProperty =
        AvaloniaProperty.RegisterDirect<DatePickerForDateTime, DateTime?>(
            nameof(Value),
            picker => picker.Value,
            (picker, value) => picker.Value = value,
            defaultBindingMode: BindingMode.TwoWay
        );

    /// <summary>Gets or sets the committed value, including its kind.</summary>
    /// <remarks>The default DateTime comparison ignores changes to Kind.</remarks>
    public DateTime? Value
    {
        get;
        set
        {
            if (DatePickerComparers.DateTime.Equals(field, value))
            {
                return;
            }

            var previous = field;
            field = value;
            RaisePropertyChanged(ValueProperty, previous, value);
            RefreshText();
        }
    }

    public static readonly StyledProperty<DateTime?> DefaultValueProperty =
        AvaloniaProperty.Register<DatePickerForDateTime, DateTime?>(nameof(DefaultValue));

    /// <summary>
    /// Supplies hidden parts, time and kind when the field is empty.
    /// Without a default, the first edit uses midnight with <see cref="DateTimeKind.Unspecified"/>.
    /// </summary>
    public DateTime? DefaultValue
    {
        get => GetValue(DefaultValueProperty);
        set => SetValue(DefaultValueProperty, value);
    }

    /// <summary>
    /// Re-read the new object's value after rebinding. Two-way binding can skip
    /// equal ticks with a different kind.
    /// </summary>
    protected override void OnDataContextEndUpdate()
    {
        base.OnDataContextEndUpdate();
        BindingOperations.GetBindingExpressionBase(this, ValueProperty)?.UpdateTarget();
    }

    protected override (DateOnly? Selected, DateOnly? Default) GetCalendarDates() =>
        (ToDateOnly(Value), ToDateOnly(DefaultValue));

    protected override bool TryApplyDate(DateOnly date)
    {
        var source = (Value ?? DefaultValue).GetValueOrDefault();
        Value = date.ToDateTime(TimeOnly.FromDateTime(source), source.Kind);
        return true;
    }

    protected override void ClearValue() => Value = null;
}
