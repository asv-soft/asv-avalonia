using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Asv.Avalonia;

public partial class DashboardView : UserControl
{
    private const double DefaultDragThreshold = 4;
    private const double DropTolerance = 12;
    private const double BringIntoViewStripHeight = 25;
    private const string DropAvailableClass = "drop-available";
    private const string DragOverClass = "drag-over";
    private const string GhostBorderBrushKey = "ButtonBackground";
    private const string GhostBackgroundBrushKey = "SystemControlBackgroundChromeMediumBrush";

    private IPointer? _pointer;
    private ITileViewModel? _tile;
    private Control? _visual;
    private Panel? _target;
    private Control? _ghost;
    private TranslateTransform? _ghostTransform;
    private TopLevel? _topLevel;
    private ScrollViewer? _scrollViewer;
    private Vector? _savedScrollOffset;
    private Point? _scrollAnchor;
    private Point _start;
    private Point _offset;
    private bool _allowDrop;

    public DashboardView()
    {
        InitializeComponent();
        AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel, true);
        AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel, true);
        AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel, true);
        AddHandler(PointerCaptureLostEvent, OnCaptureLost, RoutingStrategies.Direct, true);
        AddHandler(DoubleTappedEvent, OnDoubleTapped, RoutingStrategies.Bubble, true);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        CancelDrag();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CancelDrag();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_pointer is not null && !ReferenceEquals(e.Pointer, _pointer))
        {
            return;
        }

        var props = e.GetCurrentPoint(this).Properties;
        if (
            !props.IsLeftButtonPressed
            || props.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed
            || !TryFindTile(e.Source, out var tile, out var visual)
        )
        {
            CancelDrag();
            return;
        }

        CancelDrag();
        _pointer = e.Pointer;
        _tile = tile;
        _visual = visual;
        _start = e.GetPosition(null);
        _offset = e.GetPosition(visual);
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Handled && _target is null)
        {
            CancelDrag();
        }
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (_tile is null || !ReferenceEquals(e.Pointer, _pointer))
        {
            return;
        }

        if (
            !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed
            || (DataContext is IDashboard d && !d.Tiles.Contains(_tile))
        )
        {
            CancelDrag();
            return;
        }

        if (_target is null)
        {
            var pos = e.GetPosition(null);
            var tap = Application.Current?.PlatformSettings?.GetTapSize(e.Pointer.Type);
            if (
                Math.Abs(pos.X - _start.X) < Math.Max(DefaultDragThreshold, tap?.Width ?? 0)
                && Math.Abs(pos.Y - _start.Y) < Math.Max(DefaultDragThreshold, tap?.Height ?? 0)
            )
            {
                return;
            }

            if (!BeginDrag(e))
            {
                CancelDrag();
                return;
            }
        }

        MoveGhost(e);
        _target?.Classes.Set(DragOverClass, IsOverTarget(e));
        e.Handled = true;
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_tile is null || !ReferenceEquals(e.Pointer, _pointer))
        {
            return;
        }

        if (_target is null || e.InitialPressMouseButton != MouseButton.Left)
        {
            CancelDrag();
            return;
        }

        var tile = _tile;
        var targetDensity = _target == RegularSection ? TileDensity.Regular : TileDensity.Inline;
        var shouldDrop =
            IsOverTarget(e) && (DataContext is not IDashboard d || d.Tiles.Contains(tile));
        CancelDrag(restoreScroll: !shouldDrop);

        if (shouldDrop)
        {
            tile.Density = targetDensity;
        }

        e.Handled = true;
    }

    private bool BeginDrag(PointerEventArgs e)
    {
        e.PreventGestureRecognition();
        e.Pointer.Capture(this);
        if (!ReferenceEquals(e.Pointer.Captured, this) || _tile is null || _visual is null)
        {
            return false;
        }

        _target = _tile.Density == TileDensity.Inline ? RegularSection : InlineSection;
        _target.Classes.Add(DropAvailableClass);
        UpdateLayout();

        BringTargetIntoView(e);
        CreateGhost();

        _topLevel = TopLevel.GetTopLevel(this);
        _topLevel?.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel, true);
        if (_topLevel is Window window)
        {
            window.Deactivated += OnWindowDeactivated;
        }

        return true;
    }

    private void BringTargetIntoView(PointerEventArgs e)
    {
        if (_target is null || _target.Bounds.Height <= 0)
        {
            return;
        }

        var sv = this.FindAncestorOfType<ScrollViewer>();
        var oldOffset = sv?.Offset;

        var stripHeight = Math.Min(BringIntoViewStripHeight, _target.Bounds.Height);
        var stripY = _target == InlineSection ? 0 : _target.Bounds.Height - stripHeight;
        _target.BringIntoView(new Rect(0, stripY, _target.Bounds.Width, stripHeight));

        if (
            sv is not null
            && oldOffset is { } previous
            && (
                Math.Abs(sv.Offset.X - previous.X) > 0.5 || Math.Abs(sv.Offset.Y - previous.Y) > 0.5
            )
        )
        {
            _scrollViewer = sv;
            _savedScrollOffset = previous;
            _scrollAnchor = e.GetPosition(null);
            UpdateLayout();
        }
    }

    private bool IsOverTarget(PointerEventArgs e)
    {
        if (_target is null)
        {
            return false;
        }

        if (!_allowDrop && _scrollAnchor is { } anchor)
        {
            var pos = e.GetPosition(null);
            if (
                Math.Abs(pos.X - anchor.X) < DefaultDragThreshold
                && Math.Abs(pos.Y - anchor.Y) < DefaultDragThreshold
            )
            {
                return false;
            }

            _allowDrop = true;
        }

        var point = e.GetPosition(_target);
        var hitRect = new Rect(_target.Bounds.Size).Inflate(
            new Thickness(
                DropTolerance,
                _target == RegularSection ? DropTolerance : 0,
                DropTolerance,
                _target == InlineSection ? DropTolerance : 0
            )
        );
        if (!hitRect.Contains(point))
        {
            _allowDrop = true;
            return false;
        }

        _allowDrop |= _target == InlineSection || e.GetPosition(null).Y <= _start.Y - 2;
        if (!_allowDrop)
        {
            return false;
        }

        return this.FindAncestorOfType<ScrollViewer>() is not { } sv
            || new Rect(sv.Viewport).Contains(e.GetPosition(sv));
    }

    private void CreateGhost()
    {
        if (
            _visual is null
            || _visual.Bounds.Width <= 0
            || _visual.Bounds.Height <= 0
            || OverlayLayer.GetOverlayLayer(this) is not { } overlay
        )
        {
            return;
        }

        var width =
            Bounds.Width > 0 ? Math.Min(_visual.Bounds.Width, Bounds.Width) : _visual.Bounds.Width;
        var isInline = _tile?.Density == TileDensity.Inline;
        this.TryFindResource(GhostBackgroundBrushKey, ActualThemeVariant, out var surfaceBrush);
        object? borderBrush = null;
        if (isInline)
        {
            this.TryFindResource(GhostBorderBrushKey, ActualThemeVariant, out borderBrush);
        }

        _ghostTransform = new TranslateTransform();
        _ghost = new Panel
        {
            Width = width,
            Height = _visual.Bounds.Height,
            Opacity = 0.88,
            IsHitTestVisible = false,
            RenderTransform = _ghostTransform,
            Children =
            {
                new Border
                {
                    Margin = new Thickness(2),
                    CornerRadius = new CornerRadius(4),
                    BorderThickness = new Thickness(isInline ? 1 : 0),
                    BorderBrush = borderBrush as IBrush,
                    Background = surfaceBrush as IBrush,
                },
                new Border
                {
                    ClipToBounds = true,
                    Background = new VisualBrush(_visual)
                    {
                        Stretch = Stretch.None,
                        AlignmentX = AlignmentX.Left,
                        AlignmentY = AlignmentY.Top,
                    },
                },
            },
        };
        overlay.Children.Add(_ghost);
    }

    private void MoveGhost(PointerEventArgs e)
    {
        if (_ghost?.Parent is OverlayLayer overlay && _ghostTransform is not null)
        {
            var point = e.GetPosition(overlay);
            _ghostTransform.X = point.X - _offset.X;
            _ghostTransform.Y = point.Y - _offset.Y;
        }
    }

    private bool TryFindTile(
        object? source,
        [NotNullWhen(true)] out ITileViewModel? tile,
        [NotNullWhen(true)] out Control? visual
    )
    {
        for (
            var cur = source as Visual;
            cur is not null && !ReferenceEquals(cur, this);
            cur = cur.GetVisualParent()
        )
        {
            if (cur is Button or TextBox)
            {
                break;
            }

            if (cur is not ContentPresenter presenter)
            {
                continue;
            }

            var owner = ItemsControl.ItemsControlFromItemContainer(presenter);
            if (
                (
                    ReferenceEquals(owner, RegularItemsControl)
                    || ReferenceEquals(owner, InlineItemsControl)
                ) && owner.ItemFromContainer(presenter) is ITileViewModel found
            )
            {
                tile = found;
                visual = presenter.Child ?? presenter;
                return true;
            }
        }

        tile = null;
        visual = null;
        return false;
    }

    private void OnCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (ReferenceEquals(e.Pointer, _pointer))
        {
            CancelDrag();
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _target is not null)
        {
            CancelDrag();
            e.Handled = true;
        }
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        CancelDrag();
    }

    private void CancelDrag(bool restoreScroll = true)
    {
        var pointer = _pointer;
        var target = _target;
        var ghost = _ghost;
        var topLevel = _topLevel;
        var scrollViewer = _scrollViewer;
        var savedScrollOffset = _savedScrollOffset;

        _pointer = null;
        _tile = null;
        _visual = null;
        _target = null;
        _ghost = null;
        _ghostTransform = null;
        _topLevel = null;
        _scrollViewer = null;
        _savedScrollOffset = null;
        _scrollAnchor = null;
        _allowDrop = false;

        if (ghost?.Parent is OverlayLayer overlay)
        {
            overlay.Children.Remove(ghost);
        }

        if (target is not null)
        {
            target.Classes.Remove(DropAvailableClass);
            target.Classes.Remove(DragOverClass);
        }

        if (restoreScroll && scrollViewer is not null && savedScrollOffset is { } offset)
        {
            scrollViewer.Offset = offset;
        }

        if (topLevel is not null)
        {
            topLevel.RemoveHandler(KeyDownEvent, OnKeyDown);
            if (topLevel is Window window)
            {
                window.Deactivated -= OnWindowDeactivated;
            }
        }

        if (pointer is not null && ReferenceEquals(pointer.Captured, this))
        {
            pointer.Capture(null);
        }
    }
}
