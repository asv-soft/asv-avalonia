using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Input;

namespace Asv.Avalonia.Test;

internal sealed class DatePickerTestScene(CalendarPickerBase picker)
    : UiTestScene(content: picker, themes: [AvaloniaTheme])
{
    public TextBox Input => picker.GetTemplateDescendants().OfType<TextBox>().Single();

    public void Enter(string text)
    {
        Input.Focus();
        Input.SelectAll();
        Window.KeyTextInput(text);
        PressKey(Key.Enter, PhysicalKey.Enter);
    }
}
