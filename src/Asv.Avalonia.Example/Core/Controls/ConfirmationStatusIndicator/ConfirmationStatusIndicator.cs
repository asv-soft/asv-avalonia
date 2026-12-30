using Avalonia;
using Avalonia.Controls;
using Material.Icons;
using Material.Icons.Avalonia;

namespace Asv.Avalonia.Example;

public partial class ConfirmationStatusIndicator : UserControl
{
    private readonly MaterialIcon _icon;

    public ConfirmationStatusIndicator()
    {
        _icon = new MaterialIcon { Width = DefaultIconSize, Height = DefaultIconSize };
        Content = _icon;
        UpdateIcon();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == ValueProperty)
        {
            UpdateIcon();
        }
        else if (change.Property == IconSizeProperty)
        {
            UpdateIconSize();
        }
    }

    private void UpdateIcon()
    {
        var (color, tooltip) = Value switch
        {
            ConfirmationStatus.Yes => (
                AsvColorKind.Success,
                RS.ConfirmationStatusIndicator_Yes_ToolTip
            ),
            ConfirmationStatus.No => (
                AsvColorKind.Error,
                RS.ConfirmationStatusIndicator_No_ToolTip
            ),
            ConfirmationStatus.Dismissed => (
                AsvColorKind.Warning,
                RS.ConfirmationStatusIndicator_Dismissed_ToolTip
            ),
            _ => (AsvColorKind.Unknown, RS.ConfirmationStatusIndicator_Undefined_ToolTip),
        };

        _icon.Kind = MaterialIconKind.Circle;
        AsvPalette.SetColor(_icon, color);
        ToolTip.SetTip(this, tooltip);
    }

    private void UpdateIconSize()
    {
        _icon.Width = IconSize;
        _icon.Height = IconSize;
    }
}
