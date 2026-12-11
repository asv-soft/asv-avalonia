using System.Collections.Specialized;
using Asv.Common;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Asv.Avalonia.GeoMap;

/// <summary>Draws screen-vertical altitude stems independently of map rotation.</summary>
public sealed class AltitudeLayer : Control
{
    public static readonly StyledProperty<MapItemsControl?> SourceProperty =
        AvaloniaProperty.Register<AltitudeLayer, MapItemsControl?>(nameof(Source));
    public static readonly StyledProperty<bool> ShowPolygonAltitudesProperty =
        AvaloniaProperty.Register<AltitudeLayer, bool>(nameof(ShowPolygonAltitudes), true);
    public static readonly StyledProperty<double> PixelsPerMeterProperty =
        AvaloniaProperty.Register<AltitudeLayer, double>(
            nameof(PixelsPerMeter),
            1,
            validate: value => double.IsFinite(value) && value > 0
        );
    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<
        AltitudeLayer,
        IBrush?
    >(nameof(Stroke));

    private const double Epsilon = 1e-9;
    private const byte LeftSeam = 1;
    private const byte RightSeam = 2;

    private MapItemsControl? _attached;
    private readonly HashSet<MapItem> _items = [];
    private readonly HashSet<INotifyCollectionChanged> _polygons = [];
    public MapItemsControl? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }
    public bool ShowPolygonAltitudes
    {
        get => GetValue(ShowPolygonAltitudesProperty);
        set => SetValue(ShowPolygonAltitudesProperty, value);
    }
    public double PixelsPerMeter
    {
        get => GetValue(PixelsPerMeterProperty);
        set => SetValue(PixelsPerMeterProperty, value);
    }
    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public AltitudeLayer()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Reconnect();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Disconnect();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (
            change.Property == SourceProperty
            || change.Property == IsVisibleProperty
            || change.Property == ShowPolygonAltitudesProperty
        )
        {
            Reconnect();
        }

        if (IsVisible)
        {
            InvalidateVisual();
        }
    }

    private void Disconnect()
    {
        if (_attached is not null)
        {
            _attached.PropertyChanged -= MapChanged;
            _attached.ContainerPrepared -= Prepared;
            _attached.ContainerClearing -= Clearing;
            _attached.LayoutUpdated -= LayoutChanged;
        }
        foreach (var item in _items)
        {
            item.PropertyChanged -= ItemChanged;
        }

        foreach (var polygon in _polygons)
        {
            polygon.CollectionChanged -= PolygonChanged;
        }

        _items.Clear();
        _polygons.Clear();
        _attached = null;
    }

    private void Reconnect()
    {
        Disconnect();
        if (!IsVisible || !this.IsAttachedToVisualTree() || Source is null)
        {
            return;
        }

        _attached = Source;
        _attached.PropertyChanged += MapChanged;
        _attached.ContainerPrepared += Prepared;
        _attached.ContainerClearing += Clearing;
        _attached.LayoutUpdated += LayoutChanged;
        TrackItems();
        InvalidateVisual();
    }

    private void TrackItems()
    {
        foreach (var item in _items)
        {
            item.PropertyChanged -= ItemChanged;
        }

        foreach (var polygon in _polygons)
        {
            polygon.CollectionChanged -= PolygonChanged;
        }

        _items.Clear();
        _polygons.Clear();
        if (_attached is null)
        {
            return;
        }

        foreach (var item in _attached.GetRealizedContainers().OfType<MapItem>())
        {
            _items.Add(item);
            item.PropertyChanged += ItemChanged;
            if (
                ShowPolygonAltitudes
                && item.Polygon is INotifyCollectionChanged polygon
                && _polygons.Add(polygon)
            )
            {
                polygon.CollectionChanged += PolygonChanged;
            }
        }
    }

    private void MapChanged(object? sender, AvaloniaPropertyChangedEventArgs e) =>
        InvalidateVisual();

    private void LayoutChanged(object? sender, EventArgs e) => InvalidateVisual();

    private void Prepared(object? sender, ContainerPreparedEventArgs e)
    {
        TrackItems();
        InvalidateVisual();
    }

    private void Clearing(object? sender, ContainerClearingEventArgs e)
    {
        if (e.Container is MapItem item && _items.Remove(item))
        {
            item.PropertyChanged -= ItemChanged;
        }

        // Retain subscriptions only for polygons belonging to remaining containers.
        foreach (var polygon in _polygons)
        {
            polygon.CollectionChanged -= PolygonChanged;
        }

        _polygons.Clear();
        foreach (var remaining in _items)
            if (
                ShowPolygonAltitudes
                && remaining.Polygon is INotifyCollectionChanged polygon
                && _polygons.Add(polygon)
            )
            {
                polygon.CollectionChanged += PolygonChanged;
            }

        InvalidateVisual();
    }

    private void ItemChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == MapItem.PolygonProperty)
        {
            TrackItems();
        }

        InvalidateVisual();
    }

    private void PolygonChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        InvalidateVisual();

    public override void Render(DrawingContext context)
    {
        if (!IsVisible || _attached is null || Stroke is null)
        {
            return;
        }

        var source = _attached;
        var projection = source.Provider.Projection;
        var worldSize = source.Provider.TileSize * Math.Pow(2, source.Zoom);
        if (!double.IsFinite(worldSize) || worldSize <= 0.0)
        {
            return;
        }

        var centerPixel = projection.Wgs84ToPixels(
            source.CenterMap,
            source.Zoom,
            source.Provider.TileSize
        );
        if (!double.IsFinite(centerPixel.X) || !double.IsFinite(centerPixel.Y))
        {
            return;
        }

        var maxLatitude = projection.MaxLatitude;
        var eps = Math.Max(Epsilon, worldSize * 1e-12);

        foreach (var item in _items)
        {
            if (
                !item.IsVisible
                || !ShowPolygonAltitudes
                || item.Polygon is not { Count: > 0 } polygon
            )
            {
                continue;
            }

            var pen = item.Pen ?? new Pen(Stroke, 1.5);
            var vertices = BuildVertices(
                polygon,
                projection,
                source.Zoom,
                source.Provider.TileSize,
                worldSize
            );
            var vertexCount = vertices.Length;
            while (
                item.IsPolygonClosed
                && vertexCount > 2
                && IsSameVertex(vertices[0], vertices[vertexCount - 1], worldSize, eps)
            )
            {
                vertexCount--;
            }

            var stemMask = new byte[vertexCount];
            var edges = BuildEdges(
                vertices,
                vertexCount,
                item.IsPolygonClosed,
                worldSize,
                maxLatitude,
                eps,
                stemMask
            );

            DrawSideFaces(context, edges, pen.Brush);
            DrawStemsAndTopEdges(
                context,
                vertices,
                vertexCount,
                stemMask,
                edges,
                pen,
                worldSize,
                maxLatitude
            );
        }
    }

    private AltitudeVertex[] BuildVertices(
        IList<GeoPoint> polygon,
        IMapProjection projection,
        int zoom,
        int tileSize,
        double worldSize
    )
    {
        var vertices = new AltitudeVertex[polygon.Count];
        for (var i = 0; i < polygon.Count; i++)
        {
            var vertex = polygon[i];
            var rawWorld = projection.Wgs84ToPixels(vertex, zoom, tileSize);
            var height = Math.Abs(vertex.Altitude) * PixelsPerMeter;
            var valid =
                double.IsFinite(rawWorld.X)
                && double.IsFinite(rawWorld.Y)
                && double.IsFinite(height);
            var world = valid ? new Point(NormalizeX(rawWorld.X, worldSize), rawWorld.Y) : default;
            var bottom = valid ? Project(world) : default;
            vertices[i] = new AltitudeVertex(
                world,
                vertex.Latitude,
                bottom,
                bottom - new Point(0, height),
                height,
                valid
            );
        }

        return vertices;
    }

    private List<AltitudeEdge> BuildEdges(
        AltitudeVertex[] vertices,
        int vertexCount,
        bool isClosed,
        double worldSize,
        double maxLatitude,
        double eps,
        byte[] stemMask
    )
    {
        var edgeCount = isClosed && vertexCount > 2 ? vertexCount : vertexCount - 1;
        var edges = new List<AltitudeEdge>(Math.Max(0, edgeCount));

        for (var i = 0; i < edgeCount; i++)
        {
            var nextIdx = (i + 1) % vertexCount;
            var a = vertices[i];
            var b = vertices[nextIdx];
            if (!a.Valid || !b.Valid || BothBeyondLatitudeLimit(a.Lat, b.Lat, maxLatitude))
            {
                continue;
            }

            var ax = a.World.X;
            var bx = UnwrapX(b.World.X, ax, worldSize);
            if (bx >= 0.0 && bx <= worldSize)
            {
                MarkSeamStem(stemMask, i, ax, worldSize, eps);
                MarkSeamStem(stemMask, nextIdx, bx, worldSize, eps);
                edges.Add(CreateEdge(a.World, new Point(bx, b.World.Y), a.Height, b.Height));
                continue;
            }

            var crossedLeft = bx < 0.0;
            var edgeX = crossedLeft ? 0.0 : worldSize;
            var oppositeX = crossedLeft ? worldSize : 0.0;
            var wrappedBX = crossedLeft ? bx + worldSize : bx - worldSize;
            var t = Math.Clamp((edgeX - ax) / (bx - ax), 0.0, 1.0);
            var yCross = a.World.Y + ((b.World.Y - a.World.Y) * t);
            var hCross = a.Height + ((b.Height - a.Height) * t);

            var hasFirstPart = t > Epsilon;
            var hasSecondPart = t < 1.0 - Epsilon;

            MarkSeamStem(stemMask, i, hasFirstPart ? ax : oppositeX, worldSize, eps);
            MarkSeamStem(stemMask, nextIdx, hasSecondPart ? wrappedBX : edgeX, worldSize, eps);

            if (hasFirstPart)
            {
                edges.Add(CreateEdge(a.World, new Point(edgeX, yCross), a.Height, hCross));
            }

            if (hasSecondPart)
            {
                edges.Add(
                    CreateEdge(
                        new Point(oppositeX, yCross),
                        new Point(wrappedBX, b.World.Y),
                        hCross,
                        b.Height
                    )
                );
            }
        }

        return edges;
    }

    private static void DrawSideFaces(
        DrawingContext context,
        List<AltitudeEdge> edges,
        IBrush? brush
    )
    {
        // Fill all side faces before drawing outlines to retain clear edges.
        using (context.PushOpacity(0.15))
        {
            foreach (var edge in edges)
            {
                var face = new StreamGeometry();
                using (var geometry = face.Open())
                {
                    geometry.BeginFigure(edge.StartBottom, true);
                    geometry.LineTo(edge.StartTop);
                    geometry.LineTo(edge.EndTop);
                    geometry.LineTo(edge.EndBottom);
                    geometry.EndFigure(true);
                }

                context.DrawGeometry(brush, null, face);
            }
        }
    }

    private void DrawStemsAndTopEdges(
        DrawingContext context,
        AltitudeVertex[] vertices,
        int vertexCount,
        byte[] stemMask,
        List<AltitudeEdge> edges,
        IPen pen,
        double worldSize,
        double maxLatitude
    )
    {
        using (context.PushOpacity(0.5))
        {
            for (var i = 0; i < vertexCount; i++)
            {
                var vertex = vertices[i];
                if (!vertex.Valid || Math.Abs(vertex.Lat) > maxLatitude)
                {
                    continue;
                }

                var mask = stemMask[i];
                if (mask == 0)
                {
                    context.DrawLine(pen, vertex.Bottom, vertex.Top);
                    continue;
                }

                if ((mask & LeftSeam) != 0)
                {
                    var bottom = Project(new Point(0.0, vertex.World.Y));
                    context.DrawLine(pen, bottom, bottom - new Point(0, vertex.Height));
                }

                if ((mask & RightSeam) != 0)
                {
                    var bottom = Project(new Point(worldSize, vertex.World.Y));
                    context.DrawLine(pen, bottom, bottom - new Point(0, vertex.Height));
                }
            }

            foreach (var edge in edges)
            {
                context.DrawLine(pen, edge.StartTop, edge.EndTop);
            }
        }
    }

    private AltitudeEdge CreateEdge(Point start, Point end, double startHeight, double endHeight)
    {
        var startBottom = Project(start);
        var endBottom = Project(end);
        return new AltitudeEdge(
            startBottom,
            startBottom - new Point(0, startHeight),
            endBottom,
            endBottom - new Point(0, endHeight)
        );
    }

    private Point Project(Point worldPoint)
    {
        var source = _attached!;
        var half = new Point(source.Bounds.Width / 2, source.Bounds.Height / 2);
        var projection = source.Provider.Projection;
        var offset =
            worldPoint
            - projection.Wgs84ToPixels(source.CenterMap, source.Zoom, source.Provider.TileSize);
        var angle = source.Rotation * Math.PI / 180;
        var point =
            half
            + new Point(
                (offset.X * Math.Cos(angle)) - (offset.Y * Math.Sin(angle)),
                (offset.X * Math.Sin(angle)) + (offset.Y * Math.Cos(angle))
            );
        return source.TranslatePoint(point, this) ?? point;
    }

    private static bool IsSameVertex(
        AltitudeVertex a,
        AltitudeVertex b,
        double worldSize,
        double eps
    )
    {
        if (!a.Valid || !b.Valid)
        {
            return false;
        }

        if (
            Math.Abs(a.World.Y - b.World.Y) > eps
            || Math.Abs(a.Height - b.Height) > eps
            || Math.Abs(a.Lat - b.Lat) > Epsilon
        )
        {
            return false;
        }

        var dx = Math.Abs(a.World.X - b.World.X);
        return dx <= eps || Math.Abs(dx - worldSize) <= eps;
    }

    private static bool BothBeyondLatitudeLimit(double latA, double latB, double maxLatitude) =>
        (latA > maxLatitude && latB > maxLatitude) || (latA < -maxLatitude && latB < -maxLatitude);

    private static void MarkSeamStem(
        byte[] stemMask,
        int index,
        double worldX,
        double worldSize,
        double eps
    )
    {
        if (worldX <= eps)
        {
            stemMask[index] |= LeftSeam;
        }
        else if (worldX >= worldSize - eps)
        {
            stemMask[index] |= RightSeam;
        }
    }

    private static double NormalizeX(double x, double worldSize)
    {
        if (x >= 0.0 && x <= worldSize)
        {
            return x;
        }

        var wrapped = x % worldSize;
        return wrapped < 0.0 ? wrapped + worldSize : wrapped;
    }

    private static double UnwrapX(double x, double referenceX, double worldSize) =>
        x - (Math.Floor(((x - referenceX) / worldSize) + 0.5) * worldSize);

    private readonly struct AltitudeVertex(
        Point world,
        double lat,
        Point bottom,
        Point top,
        double height,
        bool valid
    )
    {
        public Point World { get; } = world;
        public double Lat { get; } = lat;
        public Point Bottom { get; } = bottom;
        public Point Top { get; } = top;
        public double Height { get; } = height;
        public bool Valid { get; } = valid;
    }

    private readonly struct AltitudeEdge(
        Point startBottom,
        Point startTop,
        Point endBottom,
        Point endTop
    )
    {
        public Point StartBottom { get; } = startBottom;
        public Point StartTop { get; } = startTop;
        public Point EndBottom { get; } = endBottom;
        public Point EndTop { get; } = endTop;
    }
}
