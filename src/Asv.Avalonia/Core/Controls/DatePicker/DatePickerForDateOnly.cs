using System.Globalization;
using Avalonia;
using Avalonia.Data;

namespace Asv.Avalonia;

/// <summary>Edits a nullable calendar date using the current culture.</summary>
public sealed class DatePickerForDateOnly : DatePickerBase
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

    protected override string? FormatValue() => Value?.ToString("d", CultureInfo.CurrentCulture);

    protected override bool TryApplyText(string text)
    {
        if (
            !DateOnly.TryParseExact(
                text,
                "d",
                CultureInfo.CurrentCulture,
                DateTimeStyles.AllowWhiteSpaces,
                out var date
            )
        )
        {
            return false;
        }

        SetCurrentValue(ValueProperty, date);
        return true;
    }

    protected override void ClearValue() => SetCurrentValue(ValueProperty, null);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty)
        {
            RefreshText();
        }
    }
}
