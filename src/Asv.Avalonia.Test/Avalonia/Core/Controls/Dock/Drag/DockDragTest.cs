using Asv.Modeling;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Asv.Avalonia.Test;

public class DockDragTest
{
    [AvaloniaFact]
    public void ClickAndSmallMove_DoNotCreatePreviewOrDetach()
    {
        // Arrange
        using var scene = new Scene();
        var point = scene.Press();

        // Act & Assert
        scene.Window.MouseMove(point + new Point(3, 2), RawInputModifiers.LeftMouseButton);
        Assert.Empty(scene.PreviewWindows);
        scene.Window.MouseUp(point, MouseButton.Left);
        Assert.Empty(scene.DetachedWindows);
        Assert.Equal(1, scene.Header.Opacity);
    }

    [AvaloniaFact]
    public void Drag_ShowsNonActivatingPreviewAndTracksPointer()
    {
        // Arrange
        using var scene = new Scene();
        var point = scene.Press();

        // Act & Assert
        scene.Window.MouseMove(point + new Point(40, 40), RawInputModifiers.LeftMouseButton);
        var preview = Assert.Single(scene.PreviewWindows);
        Assert.False(preview.ShowActivated);
        Assert.False(preview.ShowInTaskbar);
        Assert.InRange(scene.Header.Opacity, 0.1, 0.9);
        var old = preview.Position;
        scene.Window.MouseMove(point + new Point(80, 60), RawInputModifiers.LeftMouseButton);
        Assert.NotEqual(old, preview.Position);
        Assert.Empty(scene.DetachedWindows);
    }

    [AvaloniaFact]
    public void Escape_CancelsPreviewAndKeepsPageAndSelection()
    {
        // Arrange
        using var scene = new Scene();
        var point = scene.Press();
        scene.Window.MouseMove(point + new Point(40, 40), RawInputModifiers.LeftMouseButton);
        Assert.Single(scene.PreviewWindows);

        // Act
        scene.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        scene.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        scene.Window.MouseUp(new Point(680, 40), MouseButton.Left);

        // Assert
        Assert.Empty(scene.DetachedWindows);
        Assert.Same(scene.Page, scene.Dock.SelectedItem);
        Assert.Equal(1, scene.Header.Opacity);
    }

    [AvaloniaFact]
    public void ReleaseInsideOffsetHost_UsesWindowClientCoordinates()
    {
        // Arrange
        using var scene = new Scene(new Thickness(60, 60, 80, 80));
        var point = scene.Press();

        // Act
        scene.Window.MouseMove(new Point(570, 350), RawInputModifiers.LeftMouseButton);
        scene.Window.MouseUp(new Point(570, 350), MouseButton.Left);

        // Assert
        Assert.Empty(scene.DetachedWindows);
        Assert.Same(scene.Page, scene.Dock.SelectedItem);
        Assert.Equal(1, scene.Header.Opacity);
    }

    [AvaloniaFact]
    public void ReleaseOutside_OpensPageNearDropAndClosingWindowReattachesIt()
    {
        // Arrange
        using var scene = new Scene();
        scene.Press();

        // Act & Assert
        scene.Window.MouseMove(new Point(680, 80), RawInputModifiers.LeftMouseButton);
        scene.Window.MouseUp(new Point(680, 80), MouseButton.Left);
        var detached = Assert.Single(scene.DetachedWindows);
        Assert.Same(scene.Page, detached.Page);
        Assert.True(detached.Position.X > scene.Window.Position.X);
        detached.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.Same(scene.Page, scene.Dock.SelectedItem);
        Assert.Single(scene.Dock.GetVisualDescendants().OfType<DockTabStripItem>());
    }

    [AvaloniaFact]
    public void RemovingDraggedPage_ClosesPreviewAndClearsCapture()
    {
        // Arrange
        using var scene = new Scene();
        var point = scene.Press();
        scene.Window.MouseMove(point + new Point(40, 40), RawInputModifiers.LeftMouseButton);

        // Act & Assert
        scene.Dock.Items.Remove(scene.Page);
        Assert.Empty(scene.PreviewWindows);
        scene.Window.MouseUp(new Point(680, 40), MouseButton.Left);
        Assert.Empty(scene.DetachedWindows);
    }

    [AvaloniaFact]
    public void CaptureLoss_CancelsPreviewWithoutStealingNewCapture()
    {
        // Arrange
        using var scene = new Scene();
        var point = scene.Press();
        scene.Window.MouseMove(point + new Point(40, 40), RawInputModifiers.LeftMouseButton);

        // Act & Assert
        scene.Pointer!.Capture(scene.Dock);
        Assert.Empty(scene.PreviewWindows);
        Assert.Same(scene.Dock, scene.Pointer.Captured);
        Assert.Equal(1, scene.Header.Opacity);
        scene.Window.MouseUp(new Point(680, 40), MouseButton.Left);
        Assert.Empty(scene.DetachedWindows);
        scene.Pointer.Capture(null);
    }

    [AvaloniaFact]
    public void ReopeningDetachedPage_RestoresAndActivatesExistingWindow()
    {
        // Arrange
        using var scene = new Scene();
        scene.Press();
        scene.Window.MouseMove(new Point(680, 80), RawInputModifiers.LeftMouseButton);
        scene.Window.MouseUp(new Point(680, 80), MouseButton.Left);
        var detached = Assert.Single(scene.DetachedWindows);
        detached.WindowState = WindowState.Minimized;
        scene.Window.Activate();

        // Act
        scene.Dock.SelectedItem = null;
        scene.Dock.SelectedItem = scene.Page;
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Equal(WindowState.Normal, detached.WindowState);
        Assert.True(detached.IsActive);
        Assert.Same(detached, Assert.Single(scene.DetachedWindows));
        Assert.Same(scene.Page, detached.Page);
    }

    private sealed class Scene : UiTestScene
    {
        public IPointer? Pointer { get; private set; }
        public DockControl Dock { get; }
        public TestPage Page { get; }
        public DockTabStripItem Header =>
            Dock.GetVisualDescendants().OfType<DockTabStripItem>().Single();
        public IEnumerable<Window> PreviewWindows =>
            VisibleOpenedWindows.Where(window => window.Classes.Contains("dock-drag-preview"));
        public IEnumerable<DockWindow> DetachedWindows => VisibleOpenedWindows.OfType<DockWindow>();

        public Scene(Thickness margin = default)
            : base(width: 600, height: 400, themes: [AvaloniaTheme], show: false)
        {
            Page = Track(new TestPage());
            Dock = new DockControl { Margin = margin };
            Window.Content = Dock;
            Window.AddHandler(
                InputElement.PointerPressedEvent,
                (_, e) => Pointer = e.Pointer,
                global::Avalonia.Interactivity.RoutingStrategies.Tunnel,
                handledEventsToo: true
            );
            Window.Show();
            Dock.Items.Add(Page);
            Dock.SelectedItem = Page;
            Dispatcher.UIThread.RunJobs();
        }

        public Point Press()
        {
            var point = Header.TranslatePoint(new Point(20, 12), Window)!.Value;
            Window.MouseDown(point, MouseButton.Left);
            return point;
        }
    }

    private sealed class TestPage : PageViewModel<IPage>
    {
        public TestPage()
            : base(
                "dock-test",
                NullPageContext.Instance,
                NullLoggerFactory.Instance,
                NullDialogService.Instance,
                NullExtensionService.Instance
            )
        {
            Header = "Test page";
        }

        protected override void AfterLoadExtensions() { }
    }
}
