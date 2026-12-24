using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Asv.Avalonia;

public partial class PropertyDatePickerView : UserControl
{
    private TextBox? _editor;
    private string _committedText = string.Empty;

    public PropertyDatePickerView()
    {
        InitializeComponent();
        PART_Picker.TemplateApplied += Picker_OnTemplateApplied;
        PART_Picker.AddHandler(TextBox.TextChangedEvent, Editor_OnTextChanged);
        PART_Picker.SelectedDateChanged += Picker_OnSelectedDateChanged;
        PART_Picker.DateValidationError += Picker_OnDateValidationError;
    }

    private void Picker_OnTemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        _editor = e.NameScope.Find<TextBox>("PART_TextBox");
        _committedText = _editor?.Text ?? string.Empty;
    }

    private void Picker_OnSelectedDateChanged(object? sender, SelectionChangedEventArgs e)
    {
        _committedText = _editor?.Text ?? string.Empty;
        PART_ApplyButton.IsVisible = false;
    }

    private void Picker_OnDateValidationError(
        object? sender,
        CalendarDatePickerDateValidationErrorEventArgs e
    )
    {
        // The picker restores an existing selection but leaves invalid text for a null date.
        if (PART_Picker.SelectedDate is null && _editor is not null)
        {
            _editor.Text = string.Empty;
        }
    }

    private void Editor_OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (e.Source is TextBox editor && editor == _editor)
        {
            PART_ApplyButton.IsVisible = (editor.Text ?? string.Empty) != _committedText;
        }
    }

    private void ApplyButton_OnClick(object? sender, RoutedEventArgs e)
    {
        // Let the picker commit its inner text box through the same focus path as Tab.
        PART_Picker.Focus();
    }

    private void Picker_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (
            e.Key == Key.Escape
            && !PART_Picker.IsDropDownOpen
            && PART_ApplyButton.IsVisible
            && _editor is not null
        )
        {
            _editor.Text = _committedText;
            e.Handled = true;
        }
    }

    private void ClearButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (_editor is not null)
        {
            // Clear the draft before a focus change can commit it.
            _editor.Text = string.Empty;
            PART_Picker.Clear();
            _editor.Focus();
        }
    }
}
