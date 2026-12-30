using Avalonia;

namespace Asv.Avalonia.Example;

public partial class ConfirmationStatusIndicator
{
    private const double DefaultIconSize = 16.0;

    public static readonly StyledProperty<ConfirmationStatus> ValueProperty =
        AvaloniaProperty.Register<ConfirmationStatusIndicator, ConfirmationStatus>(
            nameof(Value),
            defaultValue: ConfirmationStatus.Undefined
        );

    public ConfirmationStatus Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public static readonly StyledProperty<double> IconSizeProperty = AvaloniaProperty.Register<
        ConfirmationStatusIndicator,
        double
    >(nameof(IconSize), defaultValue: DefaultIconSize);

    public double IconSize
    {
        get => GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }
}
