using System;
using Asv.Modeling;
using Avalonia;
using Avalonia.Controls;
using R3;

namespace Asv.Avalonia.Example;

public class DialogControlsPageViewConfig
{
    public Vector ScrollOffset { get; set; }
}

public partial class DialogControlsPageView : UserControl
{
    private IDisposable? _layout;
    private Subject<Unit>? _layoutChanged;
    private bool _isRestoringLayout;

    public DialogControlsPageView()
    {
        InitializeComponent();
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = base.ArrangeOverride(finalSize);
        if (!Design.IsDesignMode && _layout is null && MainScrollViewer.Extent.Height > 0)
        {
            _layoutChanged = new Subject<Unit>();
            _layout = this.RegisterLayout<DialogControlsPageViewConfig, Unit>(
                nameof(DialogControlsPageView),
                LoadLayout,
                SaveLayout,
                _layoutChanged.Where(_ => !_isRestoringLayout)
            );
        }

        return size;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _layout?.Dispose();
        _layout = null;
        _layoutChanged?.Dispose();
        _layoutChanged = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void LoadLayout(DialogControlsPageViewConfig config)
    {
        _isRestoringLayout = true;
        try
        {
            MainScrollViewer.Offset = config.ScrollOffset;
        }
        finally
        {
            _isRestoringLayout = false;
        }
    }

    private DialogControlsPageViewConfig? SaveLayout()
    {
        if (
            !double.IsFinite(MainScrollViewer.Offset.X)
            || !double.IsFinite(MainScrollViewer.Offset.Y)
        )
        {
            return null;
        }

        return new DialogControlsPageViewConfig { ScrollOffset = MainScrollViewer.Offset };
    }

    private void MainScrollViewer_OnScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (e.OffsetDelta != default)
        {
            _layoutChanged?.OnNext(Unit.Default);
        }
    }
}
