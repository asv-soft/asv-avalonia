using Avalonia;
using Avalonia.Data;

namespace Asv.Avalonia;

/// <summary>Edits the selected components of a nullable calendar date.</summary>
public sealed class DatePickerForDateOnly : CalendarPickerBase
{
    public static readonly StyledProperty<DateOnly?> ValueProperty = AvaloniaProperty.Register<
        DatePickerForDateOnly,
        DateOnly?
    >(nameof(Value), defaultBindingMode: BindingMode.TwoWay);

    /// <summary>Gets or sets the committed date. Pending text is kept in the editor.</summary>
    public DateOnly? Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public static readonly StyledProperty<DateOnly?> DefaultValueProperty =
        AvaloniaProperty.Register<DatePickerForDateOnly, DateOnly?>(nameof(DefaultValue));

    /// <summary>Supplies hidden parts when the value is empty, without populating the field.</summary>
    public DateOnly? DefaultValue
    {
        get => GetValue(DefaultValueProperty);
        set => SetValue(DefaultValueProperty, value);
    }

    protected override (DateOnly? Selected, DateOnly? Default) GetCalendarDates() =>
        (Value, DefaultValue);

    protected override bool TryApplyDate(DateOnly date)
    {
        SetCurrentValue(ValueProperty, date);
        return true;
    }

    protected override void ClearValue() => SetCurrentValue(ValueProperty, null);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty || change.Property == DefaultValueProperty)
        {
            RefreshCalendar();
        }
        if (change.Property == ValueProperty)
        {
            RefreshValueText();
        }
    }
}
