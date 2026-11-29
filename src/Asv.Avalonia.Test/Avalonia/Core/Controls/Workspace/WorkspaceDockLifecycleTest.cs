using Asv.Avalonia.IO;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Asv.Avalonia.Test;

public class WorkspaceDockLifecycleTest
{
    [AvaloniaTheory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void SwitchingTrafficInspectorToHome_PreservesWorkspace(bool leftOpen, bool rightOpen)
    {
        // Arrange
        using var capture = new PacketCaptureService(
            NullDeviceManager.Instance,
            TimeProvider.System,
            [],
            Options.Create(new PacketInspectorOptions()),
            NullLogger<PacketCaptureService>.Instance
        );
        using var inspector = new PacketInspectorPageViewModel(
            NullPageContext.Instance,
            NullLoggerFactory.Instance,
            NullDialogService.Instance,
            NullExtensionService.Instance,
            capture,
            TimeProvider.System,
            NullDeviceManager.Instance,
            NullThemeService.Instance
        );
        using var home = new HomePageViewModel(
            NullPageContext.Instance,
            NullAppInfo.Instance,
            NullLoggerFactory.Instance,
            NullDialogService.Instance,
            NullExtensionService.Instance
        );
        using var scene = new UiTestScene(
            width: 1400,
            height: 800,
            themes: [UiTestScene.AvaloniaTheme],
            show: false
        );
        var inspectorView = new PacketInspectorPageView { DataContext = inspector };
        var homeView = new HomePageView { DataContext = home };
        var dock = new DockControl { ItemsSource = new IPage[] { inspector, home } };
        dock.DataTemplates.Add(
            new FuncDataTemplate<PacketInspectorPageViewModel>((_, _) => inspectorView)
        );
        dock.DataTemplates.Add(new FuncDataTemplate<HomePageViewModel>((_, _) => homeView));
        scene.Window.Content = dock;
        scene.Window.Show();
        dock.SelectedItem = inspector;
        scene.Window.UpdateLayout();
        var panel = Assert.IsType<WorkspacePanel>(inspectorView.ItemsPanelRoot);
        var count = panel.Children.Count;
        Assert.True(count > 0);
        Assert.Contains(inspectorView, dock.GetVisualDescendants());
        inspectorView.SetCurrentValue(Workspace.IsLeftPaneOpenProperty, leftOpen);
        inspectorView.SetCurrentValue(Workspace.IsRightPaneOpenProperty, rightOpen);
        scene.Window.UpdateLayout();

        // Act & Assert
        dock.SelectedItem = home;
        scene.Window.UpdateLayout();
        Assert.Contains(homeView, dock.GetVisualDescendants());
        Assert.DoesNotContain(inspectorView, dock.GetVisualDescendants());

        dock.SelectedItem = inspector;
        scene.Window.UpdateLayout();
        Assert.Contains(inspectorView, dock.GetVisualDescendants());
        Assert.Same(panel, inspectorView.ItemsPanelRoot);
        Assert.Equal(count, panel.Children.Count);
        Assert.True(panel.HasLeftPaneContent);
        Assert.True(panel.HasRightPaneContent);
        Assert.Equal(leftOpen, inspectorView.IsLeftPaneOpen);
        Assert.Equal(rightOpen, inspectorView.IsRightPaneOpen);
        Assert.Equal(leftOpen, panel.IsLeftPaneOpen);
        Assert.Equal(rightOpen, panel.IsRightPaneOpen);
    }
}
