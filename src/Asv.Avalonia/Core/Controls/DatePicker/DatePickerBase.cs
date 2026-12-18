using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Input;

namespace Asv.Avalonia;

/// <summary>Provides the text field and editing behavior shared by date pickers.</summary>
[TemplatePart("PART_TextBox", typeof(TextBox))]
public abstract class DatePickerBase : TemplatedControl
{
    private TextBox? _input;
    private string? _committedText;

    public static readonly DirectProperty<DatePickerBase, CultureInfo?> CultureProperty =
        AvaloniaProperty.RegisterDirect<DatePickerBase, CultureInfo?>(
            nameof(Culture),
            picker => picker.Culture,
            (picker, value) => picker.Culture = value
        );

    public static readonly StyledProperty<string?> DisplayFormatProperty =
        AvaloniaProperty.Register<DatePickerBase, string?>(nameof(DisplayFormat));

    public static readonly StyledProperty<string?> EditFormatProperty = AvaloniaProperty.Register<
        DatePickerBase,
        string?
    >(nameof(EditFormat));

    /// <summary>Overrides the current culture for both formatting and parsing.</summary>
    /// <remarks>Replace the instance to refresh formats that <see cref="CultureInfo.Equals(object)"/> ignores.</remarks>
    public CultureInfo? Culture
    {
        get;
        set
        {
            if (ReferenceEquals(field, value))
            {
                return;
            }

            var previous = field;
            field = value;
            RaisePropertyChanged(CultureProperty, previous, value);
        }
    }

    /// <summary>The .NET date format to display. By default the editable parts determine the format.</summary>
    public string? DisplayFormat
    {
        get => GetValue(DisplayFormatProperty);
        set => SetValue(DisplayFormatProperty, value);
    }

    /// <summary>
    /// The format used while editing. Falls back to <see cref="DisplayFormat"/>.
    /// The input format must include all editable components.
    /// </summary>
    public string? EditFormat
    {
        get => GetValue(EditFormatProperty);
        set => SetValue(EditFormatProperty, value);
    }

    public static readonly StyledProperty<bool> IsClearableProperty = AvaloniaProperty.Register<
        DatePickerBase,
        bool
    >(nameof(IsClearable), true);

    /// <summary>Allows the user to clear the value with the button or by deleting the text.</summary>
    public bool IsClearable
    {
        get => GetValue(IsClearableProperty);
        set => SetValue(IsClearableProperty, value);
    }

    /// <summary>Discards pending text and clears the value when clearing is enabled.</summary>
    public void Clear()
    {
        if (IsClearable)
        {
            ClearValue();
            RefreshText();
        }
    }

    /// <summary>Formats the committed value, returning null for an empty field.</summary>
    protected abstract string? FormatValue(bool editing);

    /// <summary>Explains invalid input in the current editing context.</summary>
    protected abstract string GetInputError();

    /// <summary>Applies nonempty input only if it represents a valid value.</summary>
    protected abstract bool TryApplyText(string text);

    /// <summary>Clears the typed value while retaining its binding.</summary>
    protected abstract void ClearValue();

    /// <summary>Restores the committed value after cancellation or an external update.</summary>
    protected void RefreshText()
    {
        if (_input is null)
        {
            return;
        }

        DataValidationErrors.ClearErrors(_input);
        _committedText = FormatValue(_input.IsFocused);
        _input.Text = _committedText;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (
            change.Property == DataContextProperty
            || change.Property == CultureProperty
            || change.Property == DisplayFormatProperty
            || change.Property == EditFormatProperty
        )
        {
            RefreshText();
        }
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        if (_input is not null && e.Source == _input && !DataValidationErrors.GetHasErrors(_input))
        {
            RefreshText();
        }
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _input = e.NameScope.Get<TextBox>("PART_TextBox");
        RefreshText();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Source != _input || e.Handled)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            CommitInput();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            RefreshText();
            e.Handled = true;
        }
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        if (e.Source == _input)
        {
            CommitInput();
        }
    }

    private void CommitInput()
    {
        if (_input is null)
        {
            return;
        }

        var text = _input.Text;
        if (text == _committedText)
        {
            RefreshText();
            return;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            if (IsClearable)
            {
                ClearValue();
            }
        }
        else if (!TryApplyText(text))
        {
            DataValidationErrors.SetErrors(_input, [GetInputError()]);
            return;
        }

        RefreshText();
    }
}
