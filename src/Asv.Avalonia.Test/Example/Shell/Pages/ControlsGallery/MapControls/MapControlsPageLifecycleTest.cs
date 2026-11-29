using Asv.Avalonia.Example;
using Asv.Avalonia.GeoMap;
using Asv.Common;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace Asv.Avalonia.Test;

public class MapControlsPageLifecycleTest
{
    [AvaloniaFact]
    public void RulerChangesAfterDetachAndReattachDoNotUseDisposedSubject()
    {
        // Arrange
        var view = new MapControlsPageView();
        var ruler = view.FindControl<MapRuler>("PART_Ruler")!;
        using var scene = new UiTestScene(width: 800, height: 450);

        // Act
        for (var cycle = 0; cycle < 2; cycle++)
        {
            scene.Window.Content = view;
            ruler.StartPoint = new GeoPoint(55, 60 + cycle, 0);
            ruler.StopPoint = new GeoPoint(56, 61 + cycle, 0);
            scene.Window.Content = null;
            // Binding teardown can raise changes after visual detachment.
            ruler.StartPoint = null;
            ruler.StopPoint = null;
        }

        scene.Window.Content = view;
        ruler.StartPoint = new GeoPoint(55, 60, 0);
        ruler.StopPoint = new GeoPoint(56, 61, 0);
        scene.Window.Close();
        ruler.StartPoint = null;
        ruler.StopPoint = null;
    }
}
