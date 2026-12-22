using Avalonia;
using Material.Icons;

namespace Asv.Avalonia;

public partial class StateToggleSwitch
{
    public static readonly StyledProperty<string?> CheckedTextProperty = AvaloniaProperty.Register<
        StateToggleSwitch,
        string?
    >(nameof(CheckedText), "ON");

    public string? CheckedText
    {
        get => GetValue(CheckedTextProperty);
        set => SetValue(CheckedTextProperty, value);
    }

    public static readonly StyledProperty<string?> UncheckedTextProperty =
        AvaloniaProperty.Register<StateToggleSwitch, string?>(nameof(UncheckedText), "OFF");

    public string? UncheckedText
    {
        get => GetValue(UncheckedTextProperty);
        set => SetValue(UncheckedTextProperty, value);
    }

    public static readonly StyledProperty<MaterialIconKind?> CheckedIconProperty =
        AvaloniaProperty.Register<StateToggleSwitch, MaterialIconKind?>(
            nameof(CheckedIcon),
            MaterialIconKind.ToggleSwitch
        );

    public MaterialIconKind? CheckedIcon
    {
        get => GetValue(CheckedIconProperty);
        set => SetValue(CheckedIconProperty, value);
    }

    public static readonly StyledProperty<MaterialIconKind?> UncheckedIconProperty =
        AvaloniaProperty.Register<StateToggleSwitch, MaterialIconKind?>(
            nameof(UncheckedIcon),
            MaterialIconKind.ToggleSwitchOff
        );

    public MaterialIconKind? UncheckedIcon
    {
        get => GetValue(UncheckedIconProperty);
        set => SetValue(UncheckedIconProperty, value);
    }

    public static readonly StyledProperty<AsvColorKind> CheckedStatusProperty =
        AvaloniaProperty.Register<StateToggleSwitch, AsvColorKind>(
            nameof(CheckedStatus),
            AsvColorKind.Success
        );

    public AsvColorKind CheckedStatus
    {
        get => GetValue(CheckedStatusProperty);
        set => SetValue(CheckedStatusProperty, value);
    }

    public static readonly StyledProperty<AsvAnimationKind> CheckedAnimationProperty =
        AvaloniaProperty.Register<StateToggleSwitch, AsvAnimationKind>(nameof(CheckedAnimation));

    public AsvAnimationKind CheckedAnimation
    {
        get => GetValue(CheckedAnimationProperty);
        set => SetValue(CheckedAnimationProperty, value);
    }

    public static readonly StyledProperty<AsvSizeKind> CheckedSizeProperty =
        AvaloniaProperty.Register<StateToggleSwitch, AsvSizeKind>(nameof(CheckedSize));

    public AsvSizeKind CheckedSize
    {
        get => GetValue(CheckedSizeProperty);
        set => SetValue(CheckedSizeProperty, value);
    }

    public static readonly StyledProperty<AsvColorKind> UncheckedStatusProperty =
        AvaloniaProperty.Register<StateToggleSwitch, AsvColorKind>(
            nameof(UncheckedStatus),
            AsvColorKind.Error
        );

    public AsvColorKind UncheckedStatus
    {
        get => GetValue(UncheckedStatusProperty);
        set => SetValue(UncheckedStatusProperty, value);
    }

    public static readonly StyledProperty<AsvAnimationKind> UncheckedAnimationProperty =
        AvaloniaProperty.Register<StateToggleSwitch, AsvAnimationKind>(nameof(UncheckedAnimation));

    public AsvAnimationKind UncheckedAnimation
    {
        get => GetValue(UncheckedAnimationProperty);
        set => SetValue(UncheckedAnimationProperty, value);
    }

    public static readonly StyledProperty<AsvSizeKind> UncheckedSizeProperty =
        AvaloniaProperty.Register<StateToggleSwitch, AsvSizeKind>(nameof(UncheckedSize));

    public AsvSizeKind UncheckedSize
    {
        get => GetValue(UncheckedSizeProperty);
        set => SetValue(UncheckedSizeProperty, value);
    }

    private string? _stateText;

    public static readonly DirectProperty<StateToggleSwitch, string?> StateTextProperty =
        AvaloniaProperty.RegisterDirect<StateToggleSwitch, string?>(
            nameof(StateText),
            o => o.StateText
        );

    public string? StateText
    {
        get => _stateText;
        private set => SetAndRaise(StateTextProperty, ref _stateText, value);
    }

    private MaterialIconKind? _stateIcon;

    public static readonly DirectProperty<StateToggleSwitch, MaterialIconKind?> StateIconProperty =
        AvaloniaProperty.RegisterDirect<StateToggleSwitch, MaterialIconKind?>(
            nameof(StateIcon),
            o => o.StateIcon
        );

    public MaterialIconKind? StateIcon
    {
        get => _stateIcon;
        private set => SetAndRaise(StateIconProperty, ref _stateIcon, value);
    }

    private AsvColorKind _stateStatus;

    public static readonly DirectProperty<StateToggleSwitch, AsvColorKind> StateStatusProperty =
        AvaloniaProperty.RegisterDirect<StateToggleSwitch, AsvColorKind>(
            nameof(StateStatus),
            o => o.StateStatus
        );

    public AsvColorKind StateStatus
    {
        get => _stateStatus;
        private set => SetAndRaise(StateStatusProperty, ref _stateStatus, value);
    }

    private AsvAnimationKind _stateAnimation;

    public static readonly DirectProperty<
        StateToggleSwitch,
        AsvAnimationKind
    > StateAnimationProperty = AvaloniaProperty.RegisterDirect<StateToggleSwitch, AsvAnimationKind>(
        nameof(StateAnimation),
        o => o.StateAnimation
    );

    public AsvAnimationKind StateAnimation
    {
        get => _stateAnimation;
        private set => SetAndRaise(StateAnimationProperty, ref _stateAnimation, value);
    }

    private AsvSizeKind _stateSize;

    public static readonly DirectProperty<StateToggleSwitch, AsvSizeKind> StateSizeProperty =
        AvaloniaProperty.RegisterDirect<StateToggleSwitch, AsvSizeKind>(
            nameof(StateSize),
            o => o.StateSize
        );

    public AsvSizeKind StateSize
    {
        get => _stateSize;
        private set => SetAndRaise(StateSizeProperty, ref _stateSize, value);
    }

    private int _thumbColumn;

    public static readonly DirectProperty<StateToggleSwitch, int> ThumbColumnProperty =
        AvaloniaProperty.RegisterDirect<StateToggleSwitch, int>(
            nameof(ThumbColumn),
            o => o.ThumbColumn
        );

    public int ThumbColumn
    {
        get => _thumbColumn;
        private set => SetAndRaise(ThumbColumnProperty, ref _thumbColumn, value);
    }

    private int _contentColumn = 1;

    public static readonly DirectProperty<StateToggleSwitch, int> ContentColumnProperty =
        AvaloniaProperty.RegisterDirect<StateToggleSwitch, int>(
            nameof(ContentColumn),
            o => o.ContentColumn
        );

    public int ContentColumn
    {
        get => _contentColumn;
        private set => SetAndRaise(ContentColumnProperty, ref _contentColumn, value);
    }
}
