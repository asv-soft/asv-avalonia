using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;

namespace Asv.Avalonia;

/// <summary>Shares calendar date editing across pickers with different typed values.</summary>
public abstract class CalendarPickerBase : DatePickerBase
{
    public static readonly StyledProperty<DateParts> PartsProperty = AvaloniaProperty.Register<
        CalendarPickerBase,
        DateParts
    >(nameof(Parts), DateParts.All);

    public static readonly StyledProperty<IValueConverter?> TextConverterProperty =
        AvaloniaProperty.Register<CalendarPickerBase, IValueConverter?>(nameof(TextConverter));

    /// <summary>Only these components can change, regardless of the display format.</summary>
    public DateParts Parts
    {
        get => GetValue(PartsProperty);
        set => SetValue(PartsProperty, value);
    }

    /// <summary>
    /// Overrides both formats with a two-way conversion between <see cref="DateOnly"/> and text.
    /// Return <see cref="AvaloniaProperty.UnsetValue"/> for invalid input.
    /// </summary>
    public IValueConverter? TextConverter
    {
        get => GetValue(TextConverterProperty);
        set => SetValue(TextConverterProperty, value);
    }

    /// <summary>Reads the calendar components of the typed value and its default on demand.</summary>
    protected abstract (DateOnly? Selected, DateOnly? Default) GetCalendarDates();

    /// <summary>Extracts the calendar day without converting the source to a different time zone.</summary>
    internal static DateOnly? ToDateOnly(DateTime? value) =>
        value is { } date ? DateOnly.FromDateTime(date) : null;

    /// <summary>
    /// Writes the resolved day while preserving the remaining components.
    /// Returns false if the resulting timestamp cannot be represented.
    /// </summary>
    protected abstract bool TryApplyDate(DateOnly date);

    protected override string? FormatValue(bool editing) =>
        GetCalendarDates().Selected is { } date ? FormatDate(date, editing) : null;

    protected override string GetInputError()
    {
        var source = DatePickerValidator.GetSourceDate(GetCalendarDates());
        if (
            !DatePickerValidator.IsSupported(
                source,
                (Culture ?? CultureInfo.CurrentCulture).DateTimeFormat.Calendar
            )
        )
        {
            if (Parts != DateParts.All)
            {
                return RS.DatePicker_DateUnavailable;
            }

            source = DateOnly.FromDateTime(DateTime.Today);
        }

        return string.Format(RS.DatePicker_InvalidDate, FormatDate(source, true));
    }

    protected override bool TryApplyText(string text)
    {
        var source = DatePickerValidator.GetSourceDate(GetCalendarDates());
        var culture = Culture ?? CultureInfo.CurrentCulture;
        if (
            ParseDate(text, source, culture) is not { } input
            || !DatePickerValidator.TryResolve(
                source,
                input,
                Parts,
                culture.DateTimeFormat.Calendar,
                out var date
            )
        )
        {
            return false;
        }

        return TryApplyDate(date);
    }

    private DateOnly? ParseDate(string text, DateOnly source, CultureInfo culture)
    {
        if (TextConverter is { } converter)
        {
            return converter.ConvertBack(text, typeof(DateOnly), null, culture) as DateOnly?;
        }

        return DatePickerFormatter.TryParse(
            text,
            GetFormat(true, culture),
            culture,
            Parts,
            source,
            out var input
        )
            ? input
            : null;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PartsProperty || change.Property == TextConverterProperty)
        {
            RefreshText();
        }
    }

    private string FormatDate(DateOnly date, bool editing)
    {
        var culture = Culture ?? CultureInfo.CurrentCulture;
        if (!DatePickerValidator.IsSupported(date, culture.DateTimeFormat.Calendar))
        {
            return RS.DatePicker_DateUnavailable;
        }

        return TextConverter?.Convert(date, typeof(string), null, culture) as string
            ?? date.ToString(GetFormat(editing, culture), culture);
    }

    private string GetFormat(bool editing, CultureInfo culture) =>
        (editing ? EditFormat : null)
        ?? DisplayFormat
        ?? DatePickerFormatter.GetDefaultFormat(Parts, culture);
}
