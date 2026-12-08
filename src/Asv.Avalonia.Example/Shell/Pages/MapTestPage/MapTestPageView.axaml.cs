using Asv.Avalonia.GeoMap;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Asv.Avalonia.Example;

public partial class MapTestPageView : UserControl
{
    public MapTestPageView()
    {
        InitializeComponent();
    }

    private void OnMapTapped(object? sender, TappedEventArgs e)
    {
        if (
            DataContext is not MapTestPageViewModel model
            || !model.PolarRingCase.IsEnabled.Value
            || PART_Map.GetVisualDescendants().OfType<PolygonLayer>().FirstOrDefault()
                is not { } layer
        )
        {
            return;
        }

        // Inspect the layer's actual geometry only on tap. Other cases can be active at the same time.
        var drawing = new DrawingGroup();
        using (var context = drawing.Open())
        {
            layer.Render(context);
        }

        var inside = ContainsFill(drawing, model.PolarRingFill, e.GetPosition(layer));
        model.PolarRingResult.Value = inside ? "FillContains = true" : "FillContains = false";
    }

    private static bool ContainsFill(DrawingGroup group, IBrush fill, Point point)
    {
        if (group.Transform is { } transform)
        {
            point = point.Transform(transform.Value.Invert());
        }

        if (group.ClipGeometry?.FillContains(point) == false)
        {
            return false;
        }

        return group.Children.Any(child =>
            child switch
            {
                DrawingGroup nested => ContainsFill(nested, fill, point),
                GeometryDrawing geometry => ReferenceEquals(geometry.Brush, fill)
                    && geometry.Geometry?.FillContains(point) == true,
                _ => false,
            }
        );
    }
}
