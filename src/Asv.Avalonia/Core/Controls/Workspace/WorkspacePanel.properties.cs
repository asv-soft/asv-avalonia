using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;

namespace Asv.Avalonia;

public partial class WorkspacePanel
{
    public static readonly StyledProperty<bool> IsLeftPaneOpenProperty = AvaloniaProperty.Register<
        WorkspacePanel,
        bool
    >(nameof(IsLeftPaneOpen), defaultValue: true, defaultBindingMode: BindingMode.TwoWay);

    /// <summary>
    /// Gets or sets whether the left group of widgets is open.
    /// </summary>
    public bool IsLeftPaneOpen
    {
        get => GetValue(IsLeftPaneOpenProperty);
        set => SetValue(IsLeftPaneOpenProperty, value);
    }

    public static readonly StyledProperty<bool> IsRightPaneOpenProperty = AvaloniaProperty.Register<
        WorkspacePanel,
        bool
    >(nameof(IsRightPaneOpen), defaultValue: true, defaultBindingMode: BindingMode.TwoWay);

    /// <summary>
    /// Gets or sets whether the right group of widgets is open.
    /// </summary>
    public bool IsRightPaneOpen
    {
        get => GetValue(IsRightPaneOpenProperty);
        set => SetValue(IsRightPaneOpenProperty, value);
    }

    public static readonly DirectProperty<WorkspacePanel, bool> HasLeftPaneContentProperty =
        AvaloniaProperty.RegisterDirect<WorkspacePanel, bool>(
            nameof(HasLeftPaneContent),
            panel => panel.HasLeftPaneContent
        );

    /// <summary>
    /// Gets whether the left side contains at least one visible widget.
    /// </summary>
    public bool HasLeftPaneContent
    {
        get;
        private set => SetAndRaise(HasLeftPaneContentProperty, ref field, value);
    }

    public static readonly DirectProperty<WorkspacePanel, bool> HasRightPaneContentProperty =
        AvaloniaProperty.RegisterDirect<WorkspacePanel, bool>(
            nameof(HasRightPaneContent),
            panel => panel.HasRightPaneContent
        );

    /// <summary>
    /// Gets whether the right side contains at least one visible widget.
    /// </summary>
    public bool HasRightPaneContent
    {
        get;
        private set => SetAndRaise(HasRightPaneContentProperty, ref field, value);
    }

    public static readonly AttachedProperty<WorkspaceDock> DockProperty =
        AvaloniaProperty.RegisterAttached<WorkspacePanel, Control, WorkspaceDock>("Dock");

    public static void SetDock(Control obj, WorkspaceDock value) =>
        obj.SetValue(DockProperty, value);

    public static WorkspaceDock GetDock(Control obj) => obj.GetValue(DockProperty);

    public static readonly StyledProperty<GridLength> LeftWidthProperty = AvaloniaProperty.Register<
        WorkspacePanel,
        GridLength
    >(
        nameof(LeftWidth),
        new GridLength(250, GridUnitType.Pixel),
        defaultBindingMode: BindingMode.TwoWay
    );

    public GridLength LeftWidth
    {
        get => GetValue(LeftWidthProperty);
        set => SetValue(LeftWidthProperty, value);
    }

    public static readonly StyledProperty<GridLength> CentralWidthProperty =
        AvaloniaProperty.Register<WorkspacePanel, GridLength>(
            nameof(CentralWidth),
            new GridLength(1, GridUnitType.Star),
            defaultBindingMode: BindingMode.TwoWay
        );
    public GridLength CentralWidth
    {
        get => GetValue(CentralWidthProperty);
        set => SetValue(CentralWidthProperty, value);
    }

    public static readonly StyledProperty<GridLength> RightWidthProperty =
        AvaloniaProperty.Register<WorkspacePanel, GridLength>(
            nameof(RightWidth),
            new GridLength(250, GridUnitType.Pixel),
            defaultBindingMode: BindingMode.TwoWay
        );
    public GridLength RightWidth
    {
        get => GetValue(RightWidthProperty);
        set => SetValue(RightWidthProperty, value);
    }

    public static readonly StyledProperty<GridLength> BottomHeightProperty =
        AvaloniaProperty.Register<WorkspacePanel, GridLength>(
            nameof(BottomHeight),
            new GridLength(0, GridUnitType.Auto),
            defaultBindingMode: BindingMode.TwoWay
        );
    public GridLength BottomHeight
    {
        get => GetValue(BottomHeightProperty);
        set => SetValue(BottomHeightProperty, value);
    }

    public static readonly StyledProperty<GridLength> CentralHeightProperty =
        AvaloniaProperty.Register<WorkspacePanel, GridLength>(
            nameof(CentralHeight),
            new GridLength(1, GridUnitType.Star),
            defaultBindingMode: BindingMode.TwoWay
        );

    public GridLength CentralHeight
    {
        get => GetValue(CentralHeightProperty);
        set => SetValue(CentralHeightProperty, value);
    }

    public static readonly StyledProperty<double> MinLeftWidthProperty = AvaloniaProperty.Register<
        WorkspacePanel,
        double
    >(nameof(MinLeftWidth), defaultBindingMode: BindingMode.TwoWay);

    public double MinLeftWidth
    {
        get => GetValue(MinLeftWidthProperty);
        set => SetValue(MinLeftWidthProperty, value);
    }
    public static readonly StyledProperty<double> MinRightWidthProperty = AvaloniaProperty.Register<
        WorkspacePanel,
        double
    >(nameof(MinRightWidth));

    public double MinRightWidth
    {
        get => GetValue(MinRightWidthProperty);
        set => SetValue(MinRightWidthProperty, value);
    }

    public static readonly StyledProperty<double> MinBottomHeightProperty =
        AvaloniaProperty.Register<WorkspacePanel, double>(nameof(MinBottomHeight));

    public double MinBottomHeight
    {
        get => GetValue(MinBottomHeightProperty);
        set => SetValue(MinBottomHeightProperty, value);
    }

    public static readonly StyledProperty<double> MinCentralHeightProperty =
        AvaloniaProperty.Register<WorkspacePanel, double>(nameof(MinCentralHeight));
    public double MinCentralHeight
    {
        get => GetValue(MinCentralHeightProperty);
        set => SetValue(MinCentralHeightProperty, value);
    }

    public static readonly StyledProperty<double> MinCentralWidthProperty =
        AvaloniaProperty.Register<WorkspacePanel, double>(nameof(MinCentralWidth));
    public double MinCentralWidth
    {
        get => GetValue(MinCentralWidthProperty);
        set => SetValue(MinCentralWidthProperty, value);
    }

    public static readonly StyledProperty<double> WidgetSpacingProperty = AvaloniaProperty.Register<
        WorkspacePanel,
        double
    >(
        nameof(WidgetSpacing),
        defaultValue: 4,
        inherits: true,
        validate: value => double.IsFinite(value) && value >= 0
    );

    /// <summary>
    /// Gets or sets the spacing between widgets and the size of the resize areas.
    /// </summary>
    public double WidgetSpacing
    {
        get => GetValue(WidgetSpacingProperty);
        set => SetValue(WidgetSpacingProperty, value);
    }

    public static readonly StyledProperty<Control?> CenterOverlayProperty =
        AvaloniaProperty.Register<WorkspacePanel, Control?>(nameof(CenterOverlay));

    /// <summary>
    /// Gets or sets optional overlay content placed over the center workspace region.
    /// </summary>
    public Control? CenterOverlay
    {
        get => GetValue(CenterOverlayProperty);
        set => SetValue(CenterOverlayProperty, value);
    }

    public static readonly RoutedEvent<WorkspaceEventArgs> WorkspaceChangedEvent =
        RoutedEvent.Register<WorkspacePanel, WorkspaceEventArgs>(
            nameof(WorkspaceChanged),
            RoutingStrategies.Bubble
        );

    public event EventHandler<WorkspaceEventArgs>? WorkspaceChanged
    {
        add => AddHandler(WorkspaceChangedEvent, value);
        remove => RemoveHandler(WorkspaceChangedEvent, value);
    }
}

public class WorkspaceEventArgs : RoutedEventArgs
{
    public double LeftColumnActualWidth { get; set; }
    public double CenterColumnActualWidth { get; set; }
    public double RightColumnActualWidth { get; set; }
    public double CenterRowActualHeight { get; set; }
    public double BottomRowActualHeight { get; set; }
}
