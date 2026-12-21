using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Asv.Avalonia;

/// <summary>Edits one nullable day, month or year independently of a calendar date.</summary>
/// <remarks>
/// The field uses single-component formats such as dd, MM, MMM, MMMM and yyyy.
/// Months accept a number, a localized name or its abbreviation.
/// </remarks>
[TemplatePart("PART_GridPanel", typeof(Border))]
[TemplatePart("PART_Values", typeof(UniformGrid))]
[TemplatePart("PART_Heading", typeof(TextBlock))]
[TemplatePart("PART_PreviousButton", typeof(Button))]
[TemplatePart("PART_NextButton", typeof(Button))]
public sealed class DatePartPicker : DatePickerBase
{
    private DatePartGrid? _grid;

    public DatePartPicker()
    {
        AddHandler(Button.ClickEvent, OnButtonClick);
    }

    public static readonly StyledProperty<int?> ValueProperty = AvaloniaProperty.Register<
        DatePartPicker,
        int?
    >(nameof(Value), defaultBindingMode: BindingMode.TwoWay);

    /// <summary>The committed number. Changing the part or limits never rewrites the model.</summary>
    public int? Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public static readonly StyledProperty<DatePart> PartProperty = AvaloniaProperty.Register<
        DatePartPicker,
        DatePart
    >(nameof(Part), DatePart.Day);

    /// <summary>The component to edit. Defaults to the day of a month.</summary>
    public DatePart Part
    {
        get => GetValue(PartProperty);
        set => SetValue(PartProperty, value);
    }

    public static readonly StyledProperty<int?> MinimumProperty = AvaloniaProperty.Register<
        DatePartPicker,
        int?
    >(nameof(Minimum));

    /// <summary>Optional inclusive lower bound. Each component starts at 1.</summary>
    public int? Minimum
    {
        get => GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public static readonly StyledProperty<int?> MaximumProperty = AvaloniaProperty.Register<
        DatePartPicker,
        int?
    >(nameof(Maximum));

    /// <summary>Optional inclusive upper bound within 31 days, 12 months or 9999 years.</summary>
    public int? Maximum
    {
        get => GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    internal (int Minimum, int Maximum) Range =>
        DatePickerValidator.GetPartRange(Part, Minimum, Maximum);

    internal bool IsAllowed(int value) => DatePickerValidator.IsAllowed(value, Range);

    protected override string GetInputError()
    {
        var (minimum, maximum) = Range;
        return minimum > maximum
            ? RS.DatePicker_NoValues
            : string.Format(
                Culture ?? CultureInfo.CurrentCulture,
                RS.DatePicker_InvalidPart,
                minimum,
                maximum
            );
    }

    protected override string? FormatValue(bool editing)
    {
        if (Value is not { } value)
        {
            return null;
        }

        var culture = Culture ?? CultureInfo.CurrentCulture;
        var format = (editing ? EditFormat : null) ?? DisplayFormat;
        if (Part == DatePart.Month && value is >= 1 and <= 12)
        {
            if (format is null or "MMMM")
            {
                return culture.DateTimeFormat.GetMonthName(value);
            }
            if (format == "MMM")
            {
                return culture.DateTimeFormat.GetAbbreviatedMonthName(value);
            }
        }

        var digits = format switch
        {
            "dd" when Part == DatePart.Day => "D2",
            "MM" when Part == DatePart.Month => "D2",
            "yy" when Part == DatePart.Year => "D2",
            "yyy" when Part == DatePart.Year => "D3",
            null or "yyyy" when Part == DatePart.Year => "D4",
            _ => "D",
        };
        return value.ToString(digits, culture);
    }

    protected override bool TryApplyText(string text)
    {
        var culture = Culture ?? CultureInfo.CurrentCulture;
        if (
            !int.TryParse(text, NumberStyles.Integer, culture, out var value)
            && Part == DatePart.Month
        )
        {
            var name = text.Trim();
            for (var month = 1; month <= 12; month++)
            {
                if (
                    Matches(culture.DateTimeFormat.GetMonthName(month))
                    || Matches(culture.DateTimeFormat.GetAbbreviatedMonthName(month))
                )
                {
                    value = month;
                    break;
                }
            }

            bool Matches(string label) =>
                culture.CompareInfo.Compare(name, label, CompareOptions.IgnoreCase) == 0;
        }

        if (!IsAllowed(value))
        {
            return false;
        }
        ApplyPart(value);
        return true;
    }

    private void ApplyPart(int value)
    {
        OnResolvingDate();
        SetCurrentValue(ValueProperty, value);
    }

    protected override void ClearValue() => SetCurrentValue(ValueProperty, null);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _grid = e.NameScope.Find<UniformGrid>("PART_Values") is null
            ? null
            : new DatePartGrid(e.NameScope);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        var valueOrPartChanged =
            change.Property == ValueProperty || change.Property == PartProperty;
        if (
            _grid?.IsOpen == true
            && (
                valueOrPartChanged
                || change.Property == CultureProperty
                || change.Property == MinimumProperty
                || change.Property == MaximumProperty
            )
        )
        {
            ClosePicker();
        }
        if (change.Property == ValueProperty)
        {
            RefreshValueText();
        }
        else if (change.Property == PartProperty)
        {
            RefreshText();
        }
    }

    protected override void OnPickerOpened() => _grid?.Open(this);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && _grid is { IsOpen: true } && e.Source is Button { Tag: int value })
        {
            e.Handled = _grid.Move(this, value, e.Key);
        }
    }

    private void OnButtonClick(object? sender, RoutedEventArgs e)
    {
        if (
            _grid is not { IsOpen: true }
            || e.Source is not Button { IsEffectivelyEnabled: true } button
            || _grid.Browse(this, button)
        )
        {
            return;
        }

        if (button.Tag is int value && IsAllowed(value))
        {
            ClosePicker();
            ApplyPart(value);
        }
    }
}
