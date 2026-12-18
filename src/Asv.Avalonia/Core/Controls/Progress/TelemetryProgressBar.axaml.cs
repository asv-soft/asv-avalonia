using Avalonia;
using Avalonia.Controls;

namespace Asv.Avalonia;

public class TelemetryProgressBar : ProgressBar
{
    private const string TelemetryProgressBarClass = "telemetry-progress-bar";

    public TelemetryProgressBar()
    {
        Classes.Add(TelemetryProgressBarClass);
    }

    protected override Type StyleKeyOverride => typeof(ProgressBar);

    public static readonly StyledProperty<AsvColorKind?> StatusProperty = AvaloniaProperty.Register<
        TelemetryProgressBar,
        AsvColorKind?
    >(nameof(Status));

    static TelemetryProgressBar()
    {
        StatusProperty.Changed.AddClassHandler<TelemetryProgressBar, AsvColorKind?>(
            static (bar, args) =>
                bar.SetCurrentValue(
                    AsvPalette.ColorProperty,
                    args.NewValue.GetValueOrDefault() ?? AsvColorKind.None
                )
        );
    }

    public AsvColorKind? Status
    {
        get => GetValue(StatusProperty);
        set => SetValue(StatusProperty, value);
    }
}
