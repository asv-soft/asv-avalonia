using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using R3;

namespace Asv.Avalonia;

public partial class SearchBoxView : UserControl
{
    private readonly SerialDisposable _pendingSelection = new();

    public SearchBoxView()
    {
        InitializeComponent();
    }

    private void ClearButton_OnClick(object? sender, RoutedEventArgs e)
    {
        PART_SearchTextBox.Focus();
    }

    private void InputElement_OnGotFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            _pendingSelection.Disposable = Observable
                .TimerFrame(1)
                .Subscribe(_ =>
                {
                    _pendingSelection.Disposable = null;
                    if (textBox.IsFocused)
                    {
                        textBox.SelectAll();
                    }
                });
        }
    }

    private void InputElement_OnLostFocus(object? sender, RoutedEventArgs e)
    {
        _pendingSelection.Disposable = null;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _pendingSelection.Disposable = null;
        base.OnDetachedFromVisualTree(e);
    }
}
