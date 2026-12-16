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
    protected abstract string? FormatValue();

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
        _input.Text = FormatValue();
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
        if (string.IsNullOrWhiteSpace(text))
        {
            if (IsClearable)
            {
                ClearValue();
            }
        }
        else if (text != FormatValue() && !TryApplyText(text))
        {
            DataValidationErrors.SetErrors(
                _input,
                [string.Format(RS.DatePicker_InvalidDate, DateTime.Today)]
            );
            return;
        }

        RefreshText();
    }
}
