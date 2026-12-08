using System.Collections.ObjectModel;
using Asv.Avalonia.GeoMap;
using Asv.Common;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Xunit;

namespace Asv.Avalonia.Test;

public class PolygonLayerTest
{
    [AvaloniaFact]
    public void Render_InvertingClosedPath_ChangesFillWithoutChangingOutline()
    {
        // Arrange
        var map = CreateMap();
        var item = new MapItem
        {
            Polygon = MapPreloadTilePlanner.CreateBoundary(new GeoPoint(0, -90, 0), 5000).ToArray(),
            IsPolygonClosed = true,
            Fill = Brushes.Blue,
        };
        map.Items.Add(item);
        var layer = new PolygonLayer { Source = map };
        using var scene = new UiTestScene(content: new Panel { Children = { map, layer } });
        var original = GetBounds(Assert.Single(Render(layer)));

        // Act
        item.IsPolygonFillInverted = true;
        var drawings = Render(layer).ToArray();

        // Assert
        var fill = Assert.Single(drawings, d => d.Brush != null);
        var stroke = Assert.Single(drawings, d => d.Pen != null);
        var worldSize = map.Provider.TileSize << map.Zoom;
        var bounds = GetBounds(fill);
        Assert.Equal(worldSize, bounds.Width, 6);
        Assert.Equal(worldSize, bounds.Height, 6);
        Assert.Equal(original, GetBounds(stroke));
        Assert.Null(fill.Pen);
    }

    [AvaloniaTheory]
    [InlineData(55, 11500, true)]
    [InlineData(-55, 11500, false)]
    [InlineData(82, 1500, true)]
    [InlineData(-82, 1500, false)]
    public void Render_PreloadCoversOnePole_FillsTowardSelectedPole(
        double latitude,
        double radius,
        bool north
    )
    {
        // Arrange
        var map = CreateMap();
        var preview = MapPreloadTilePlanner.CreatePreview(
            new GeoPoint(latitude, 179, 0),
            radius,
            map.Provider.Projection.MaxLatitude
        );
        map.Items.Add(
            new MapItem
            {
                Polygon = preview.Boundary,
                IsPolygonFillInverted = preview.InvertFill,
                IsPolygonClosed = true,
                Fill = Brushes.Blue,
            }
        );
        var layer = new PolygonLayer { Source = map };
        using var scene = new UiTestScene(content: new Panel { Children = { map, layer } });

        // Act
        var bounds = GetBounds(Assert.Single(Render(layer), d => d.Brush != null));

        // Assert
        var worldSize = map.Provider.TileSize << map.Zoom;
        var top = (map.Bounds.Height - worldSize) / 2;
        Assert.Equal(north ? top : top + worldSize, north ? bounds.Top : bounds.Bottom, 6);
        Assert.True(bounds.Height < worldSize);
    }

    [AvaloniaFact]
    public void Render_FullWorldPreview_FillsMapWithoutBorder()
    {
        // Arrange
        var map = CreateMap();
        var preview = MapPreloadTilePlanner.CreatePreview(
            GeoPoint.Zero,
            20_015.2,
            map.Provider.Projection.MaxLatitude
        );
        map.Items.Add(
            new MapItem
            {
                Polygon = preview.Boundary,
                IsPolygonFillInverted = preview.InvertFill,
                IsPolygonClosed = true,
                Fill = Brushes.Blue,
            }
        );
        var layer = new PolygonLayer { Source = map };
        using var scene = new UiTestScene(content: new Panel { Children = { map, layer } });

        // Act
        var drawing = Assert.Single(Render(layer));

        // Assert
        var worldSize = map.Provider.TileSize << map.Zoom;
        Assert.NotNull(drawing.Brush);
        Assert.Null(drawing.Pen);
        var bounds = GetBounds(drawing);
        Assert.Equal(worldSize, bounds.Width, 6);
        Assert.Equal(worldSize, bounds.Height, 6);
    }

    [AvaloniaFact]
    public void Render_CrossingWithInvalidPosition_InterpolatesScaledAbsoluteHeights()
    {
        // Arrange
        var map = CreateMap();
        map.Items.Add(
            new MapItem
            {
                Polygon =
                [
                    new GeoPoint(0, 170, -10),
                    new GeoPoint(double.NaN, 0, 100),
                    new GeoPoint(0, -170, 20),
                ],
            }
        );
        var altitude = new AltitudeLayer
        {
            Source = map,
            Stroke = Brushes.Blue,
            PixelsPerMeter = 2,
        };
        using var scene = new UiTestScene(content: new Panel { Children = { map, altitude } });

        // Act
        var faces = Render(altitude)
            .Where(d => d.Brush != null)
            .Select(GetBounds)
            .OrderBy(b => b.Left)
            .ToArray();

        // Assert
        Assert.Equal(2, faces.Length);
        Assert.Equal(40, faces[0].Height, precision: 6);
        Assert.Equal(30, faces[1].Height, precision: 6);
    }

    [AvaloniaFact]
    public void Render_MissingNeighborHeights_OnlyDrawsStemOnOutlineSide()
    {
        // Arrange
        var map = CreateMap();
        map.Items.Add(
            new MapItem
            {
                Polygon =
                [
                    new GeoPoint(30, 170, double.NaN),
                    new GeoPoint(30, -180, 50),
                    new GeoPoint(10, 170, double.NaN),
                ],
            }
        );
        var altitude = new AltitudeLayer { Source = map, Stroke = Brushes.Blue };
        using var scene = new UiTestScene(content: new Panel { Children = { map, altitude } });

        // Act
        var parts = Render(altitude);

        // Assert
        var stem = GetBounds(Assert.Single(parts));
        Assert.Equal(50, stem.Height, precision: 6);
        Assert.True(stem.Left > map.Bounds.Width / 2);
    }

    [AvaloniaTheory]
    [InlineData(90, 3, 90)]
    [InlineData(double.NaN, 2, 20)]
    public void Render_ExplicitClosingAltitude_OnlyChangesIncomingFace(
        double closingAltitude,
        int faceCount,
        double maxHeight
    )
    {
        // Arrange
        var map = CreateMap();
        map.Items.Add(
            new MapItem
            {
                IsPolygonClosed = true,
                Polygon =
                [
                    new GeoPoint(0, 10, 10),
                    new GeoPoint(0, 30, 20),
                    new GeoPoint(0, 50, 15),
                    new GeoPoint(0, 10, closingAltitude),
                ],
            }
        );
        var altitude = new AltitudeLayer { Source = map, Stroke = Brushes.Blue };
        using var scene = new UiTestScene(content: new Panel { Children = { map, altitude } });

        // Act
        var parts = Render(altitude).ToArray();
        var faces = parts.Where(d => d.Brush != null).Select(GetBounds).ToArray();

        // Assert
        Assert.Equal(faceCount, faces.Length);
        Assert.Equal(20, faces[0].Height, precision: 6);
        Assert.Equal(maxHeight, faces.Max(b => b.Height), precision: 6);
        Assert.Equal(3, parts.Count(d => GetBounds(d).Width == 0));
    }

    [AvaloniaTheory]
    [InlineData(50)]
    [InlineData(51)]
    [InlineData(double.NaN)]
    public void Render_RepeatedEndpointAcrossHalfWorld_NeverFillsTwoPointPath(double altitude)
    {
        // Arrange
        var map = CreateMap();
        map.Items.Add(
            new MapItem
            {
                IsPolygonClosed = true,
                Fill = Brushes.Blue,
                Polygon =
                [
                    new GeoPoint(10, -90, 50),
                    new GeoPoint(10, 90, 50),
                    new GeoPoint(10, -90, altitude),
                ],
            }
        );
        var layer = new PolygonLayer { Source = map };
        using var scene = new UiTestScene(content: new Panel { Children = { map, layer } });

        // Act
        var drawings = Render(layer);

        // Assert
        Assert.Null(Assert.Single(drawings).Brush);
    }

    [AvaloniaTheory]
    [InlineData(170, -180)]
    [InlineData(-170, 180)]
    public void Render_AltitudeRectangleOnSeam_MatchesOutlineAndKeepsStemsOnOneSide(
        double longitude,
        double seam
    )
    {
        // Arrange
        var map = CreateMap();
        map.Items.Add(
            new MapItem
            {
                IsPolygonClosed = true,
                Polygon =
                [
                    new GeoPoint(30, longitude, 50),
                    new GeoPoint(30, seam, 50),
                    new GeoPoint(10, seam, 50),
                    new GeoPoint(10, longitude, 50),
                ],
            }
        );
        var layer = new PolygonLayer { Source = map };
        var altitude = new AltitudeLayer { Source = map, Stroke = Brushes.Blue };
        using var scene = new UiTestScene(
            content: new Panel { Children = { map, layer, altitude } }
        );

        // Act
        var outline = GetBounds(Assert.Single(Render(layer)));
        var parts = Render(altitude).Select(GetBounds).ToArray();

        // Assert
        Assert.Equal(12, parts.Length);
        Assert.Equal(outline.Left, parts.Min(p => p.Left), precision: 6);
        Assert.Equal(outline.Right, parts.Max(p => p.Right), precision: 6);
        Assert.Equal(outline.Bottom, parts.Max(p => p.Bottom), precision: 6);
        Assert.Equal(outline.Top - 50, parts.Min(p => p.Top), precision: 6);
    }

    [AvaloniaFact]
    public void Render_SharedVerticesBecomeUnprojectable_InvalidatesEveryOutline()
    {
        // Arrange
        var points = new ObservableCollection<GeoPoint> { new(10, 170, 50), new(10, -170, 50) };
        var map = CreateMap();
        map.Items.Add(new MapItem { Polygon = points });
        map.Items.Add(new MapItem { Polygon = points });
        var layer = new PolygonLayer { Source = map };
        using var scene = new UiTestScene(content: new Panel { Children = { map, layer } });
        Assert.Equal(2, Render(layer).Count());

        // Act
        points[1] = new GeoPoint(double.NaN, 0, 50);
        var drawings = Render(layer);

        // Assert
        Assert.Empty(drawings);
    }

    private static MapItemsControl CreateMap() =>
        new()
        {
            CenterMap = GeoPoint.Zero,
            Zoom = 1,
            Template = new FuncControlTemplate<MapItemsControl>(
                (_, scope) =>
                {
                    var presenter = new ItemsPresenter
                    {
                        Name = "PART_ItemsPresenter",
                        ItemsPanel = new FuncTemplate<Panel?>(() => new Canvas()),
                    };
                    scope.Register(presenter.Name, presenter);
                    return presenter;
                }
            ),
        };

    private static Rect GetBounds(GeometryDrawing drawing)
    {
        Assert.NotNull(drawing.Geometry);
        return drawing.Geometry.Bounds;
    }

    private static IEnumerable<GeometryDrawing> Render(Visual layer)
    {
        var group = new DrawingGroup();
        using (var context = group.Open())
        {
            layer.Render(context);
        }

        return Geometries(group);
    }

    private static IEnumerable<GeometryDrawing> Geometries(DrawingGroup group)
    {
        foreach (var drawing in group.Children)
        {
            if (drawing is GeometryDrawing geometry)
            {
                yield return geometry;
            }
            else if (drawing is DrawingGroup nested)
            {
                foreach (var child in Geometries(nested))
                {
                    yield return child;
                }
            }
        }
    }
}
