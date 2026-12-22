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
        StatusAnimationProperty.Changed.AddClassHandler<TelemetryProgressBar, AsvAnimationKind>(
            static (bar, args) =>
                bar.SetCurrentValue(AsvPalette.AnimationProperty, args.NewValue.GetValueOrDefault())
        );
        StatusSizeProperty.Changed.AddClassHandler<TelemetryProgressBar, AsvSizeKind>(
            static (bar, args) =>
                bar.SetCurrentValue(AsvPalette.SizeProperty, args.NewValue.GetValueOrDefault())
        );
        StatusProperty.Changed.AddClassHandler<TelemetryProgressBar, AsvColorKind?>(
            static (bar, args) =>
            {
                var oldColor = args.OldValue.GetValueOrDefault() ?? AsvColorKind.None;
                var newColor = args.NewValue.GetValueOrDefault() ?? AsvColorKind.None;
                if (oldColor == newColor)
                {
                    return;
                }

                bar.SetCurrentValue(AsvPalette.ColorProperty, newColor);
            }
        );
    }

    public AsvColorKind? Status
    {
        get => GetValue(StatusProperty);
        set => SetValue(StatusProperty, value);
    }

    public static readonly StyledProperty<AsvAnimationKind> StatusAnimationProperty =
        AvaloniaProperty.Register<TelemetryProgressBar, AsvAnimationKind>(nameof(StatusAnimation));

    public AsvAnimationKind StatusAnimation
    {
        get => GetValue(StatusAnimationProperty);
        set => SetValue(StatusAnimationProperty, value);
    }

    public static readonly StyledProperty<AsvSizeKind> StatusSizeProperty =
        AvaloniaProperty.Register<TelemetryProgressBar, AsvSizeKind>(nameof(StatusSize));

    public AsvSizeKind StatusSize
    {
        get => GetValue(StatusSizeProperty);
        set => SetValue(StatusSizeProperty, value);
    }
}
