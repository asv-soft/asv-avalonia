using System.Collections.Specialized;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using R3;

namespace Asv.Avalonia.GeoMap;

public partial class PolygonLayer : Control
{
    private const double Epsilon = 1e-9;

    private readonly Dictionary<MapItem, CachedPolygonGeometry> _geometryCache = new();
    private readonly Dictionary<MapItem, INotifyCollectionChanged> _trackedPolygons = new();
    private readonly HashSet<MapItem> _trackedContainers = new();
    private readonly Subject<Unit> _renderRequestSubject = new();
    private MapItemsControl? _attachedSource;

    static PolygonLayer()
    {
        SourceProperty
            .Changed.ToObservable()
            .Subscribe(e =>
            {
                if (e.Sender is PolygonLayer layer)
                {
                    layer.AttachSource(e.NewValue.HasValue ? e.NewValue.Value : null);
                }
            });
    }

    public PolygonLayer()
    {
        ClipToBounds = true;
        _renderRequestSubject.ThrottleLastFrame(1).Subscribe(_ => InvalidateVisual());
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        AttachSource(Source);
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        DetachSource();
        ClearGeometryCache();
        base.OnUnloaded(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == BoundsProperty)
        {
            InvalidateGeometryCache();
        }
    }

    private void AttachSource(MapItemsControl? source)
    {
        if (ReferenceEquals(_attachedSource, source))
        {
            return;
        }

        DetachSource();
        _attachedSource = source;

        if (source == null)
        {
            InvalidateGeometryCache();
            return;
        }

        source.PropertyChanged += SourcePropertyChanged;
        source.ContainerPrepared += SourceContainerPrepared;
        source.ContainerClearing += SourceContainerClearing;

        foreach (var sourceItem in source.GetRealizedContainers())
        {
            if (sourceItem is MapItem container)
            {
                TrackContainer(container);
            }
        }

        InvalidateGeometryCache();
    }

    private void DetachSource()
    {
        if (_attachedSource != null)
        {
            _attachedSource.PropertyChanged -= SourcePropertyChanged;
            _attachedSource.ContainerPrepared -= SourceContainerPrepared;
            _attachedSource.ContainerClearing -= SourceContainerClearing;
        }

        foreach (var container in _trackedContainers.ToArray())
        {
            UntrackContainer(container);
        }

        _attachedSource = null;
    }

    private void SourceContainerClearing(object? sender, ContainerClearingEventArgs e)
    {
        var container = e.Container as MapItem;
        if (container == null)
        {
            Debug.Assert(false, nameof(container) + " != null");
            return;
        }

        UntrackContainer(container);
        InvalidateGeometry(container);
    }

    private void SourceContainerPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        var container = e.Container as MapItem;
        if (container == null)
        {
            Debug.Assert(false, nameof(container) + " != null");
            return;
        }

        TrackContainer(container);
        InvalidateGeometry(container);
    }

    private void TrackContainer(MapItem container)
    {
        if (!_trackedContainers.Add(container))
        {
            return;
        }

        container.PropertyChanged += ContainerPropertyChanged;
        TrackPolygon(container);
    }

    private void UntrackContainer(MapItem container)
    {
        if (!_trackedContainers.Remove(container))
        {
            return;
        }

        container.PropertyChanged -= ContainerPropertyChanged;
        UntrackPolygon(container);
    }

    private void TrackPolygon(MapItem container)
    {
        if (container.Polygon is not INotifyCollectionChanged collection)
        {
            return;
        }

        collection.CollectionChanged += PolygonCollectionChanged;
        _trackedPolygons[container] = collection;
    }

    private void UntrackPolygon(MapItem container)
    {
        if (!_trackedPolygons.Remove(container, out var collection))
        {
            return;
        }

        collection.CollectionChanged -= PolygonCollectionChanged;
    }

    private void SourcePropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (
            e.Property == MapItemsControl.ZoomProperty
            || e.Property == MapItemsControl.CenterMapProperty
            || e.Property == MapItemsControl.ProviderProperty
            || e.Property == MapItemsControl.RotationProperty
            || e.Property == BoundsProperty
        )
        {
            InvalidateGeometryCache();
        }
    }

    private void ContainerPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (sender is not MapItem container)
        {
            return;
        }

        if (e.Property == MapItem.PolygonProperty)
        {
            UntrackPolygon(container);
            TrackPolygon(container);
            InvalidateGeometry(container);
            return;
        }

        if (e.Property == MapItem.IsPolygonClosedProperty)
        {
            InvalidateGeometry(container);
            return;
        }

        if (e.Property == MapItem.PenProperty || e.Property == MapItem.FillProperty)
        {
            _renderRequestSubject.OnNext(Unit.Default);
        }
    }

    private void PolygonCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (sender is INotifyCollectionChanged collection)
        {
            foreach (var pair in _trackedPolygons)
            {
                if (ReferenceEquals(pair.Value, collection))
                {
                    InvalidateGeometry(pair.Key);
                    return;
                }
            }
        }

        InvalidateGeometryCache();
    }

    private void InvalidateGeometry(MapItem container)
    {
        _geometryCache.Remove(container);
        _renderRequestSubject.OnNext(Unit.Default);
    }

    private void InvalidateGeometryCache()
    {
        ClearGeometryCache();
        _renderRequestSubject.OnNext(Unit.Default);
    }

    private void ClearGeometryCache()
    {
        _geometryCache.Clear();
    }

    public override void Render(DrawingContext context)
    {
        if (Source == null)
        {
            return;
        }

        var tileSize = Source.Provider.TileSize;
        var halfWidth = Source.Bounds.Width * 0.5;
        var halfHeight = Source.Bounds.Height * 0.5;
        var projection = Source.Provider.Projection;
        var zoom = Source.Zoom;
        var worldSize = tileSize * Math.Pow(2, zoom);
        if (!double.IsFinite(worldSize) || worldSize <= 0.0)
        {
            return;
        }

        var centerPixel = projection.Wgs84ToPixels(Source.CenterMap, zoom, tileSize);
        if (!double.IsFinite(centerPixel.X) || !double.IsFinite(centerPixel.Y))
        {
            return;
        }

        var offset = new Point(halfWidth - centerPixel.X, halfHeight - centerPixel.Y);
        var margin = Math.Sqrt((Bounds.Width * Bounds.Width) + (Bounds.Height * Bounds.Height));
        var clipLeft = Math.Max(offset.X, -margin);
        var clipRight = Math.Min(offset.X + worldSize, Bounds.Width + margin);
        var clipTop = Math.Max(offset.Y, -margin);
        var clipBottom = Math.Min(offset.Y + worldSize, Bounds.Height + margin);
        if (clipRight <= clipLeft || clipBottom <= clipTop)
        {
            return;
        }

        var rotation = Source.Rotation;
        var matrix =
            Math.Abs(rotation) > Epsilon
                ? Matrix.CreateTranslation(-halfWidth, -halfHeight)
                    * Matrix.CreateRotation(rotation * Math.PI / 180.0)
                    * Matrix.CreateTranslation(halfWidth, halfHeight)
                : Matrix.Identity;
        var state = new GeometryBuildState(projection, zoom, tileSize, worldSize, offset);

        using (context.PushTransform(matrix))
        using (
            context.PushClip(
                new Rect(clipLeft, clipTop, clipRight - clipLeft, clipBottom - clipTop)
            )
        )
        {
            foreach (var sourceItem in Source.GetRealizedContainers())
            {
                if (sourceItem is not MapItem child)
                {
                    continue;
                }

                if (child.Polygon is not { Count: > 1 })
                {
                    continue;
                }

                var cached = GetOrCreateGeometry(child, state);
                if (cached.Combined is not null)
                {
                    context.DrawGeometry(child.Fill, child.Pen, cached.Combined);
                    continue;
                }

                if (cached.Fill is not null && child.Fill is not null)
                {
                    context.DrawGeometry(child.Fill, null, cached.Fill);
                }

                if (cached.Stroke is not null && child.Pen is not null)
                {
                    context.DrawGeometry(null, child.Pen, cached.Stroke);
                }
            }
        }
    }

    private CachedPolygonGeometry GetOrCreateGeometry(MapItem item, GeometryBuildState state)
    {
        if (_geometryCache.TryGetValue(item, out var geometry))
        {
            return geometry;
        }

        geometry = CreateGeometry(item, state);
        _geometryCache[item] = geometry;
        return geometry;
    }

    private static CachedPolygonGeometry CreateGeometry(MapItem item, GeometryBuildState state)
    {
        var polygon = item.Polygon;
        Debug.Assert(polygon is { Count: > 1 }, "Polygon geometry requires at least two points.");

        var worldSize = state.WorldSize;
        var eps = Math.Max(Epsilon, worldSize * 1e-12);
        var maxLatitude = state.Projection.MaxLatitude;
        var hasOutOfRangeLat = false;
        var raw = new List<(Point Pixel, double Lat)>(polygon.Count);

        for (var i = 0; i < polygon.Count; i++)
        {
            var geo = polygon[i];
            var p = state.Projection.Wgs84ToPixels(geo, state.Zoom, state.TileSize);
            if (!double.IsFinite(p.X) || !double.IsFinite(p.Y))
            {
                continue;
            }

            if (Math.Abs(geo.Latitude) > maxLatitude)
            {
                hasOutOfRangeLat = true;
            }

            raw.Add((new Point(NormalizeX(p.X, worldSize), p.Y), geo.Latitude));
        }

        if (raw.Count < 2)
        {
            return default;
        }

        while (
            item.IsPolygonClosed
            && raw.Count > 2
            && SameWorldPoint(raw[0].Pixel, raw[^1].Pixel, worldSize, eps)
            && Math.Abs(raw[0].Lat - raw[^1].Lat) <= Epsilon
        )
        {
            raw.RemoveAt(raw.Count - 1);
        }

        var count = raw.Count;
        var unwrapped = new Point[count];
        unwrapped[0] = raw[0].Pixel;
        double minX = unwrapped[0].X,
            maxX = unwrapped[0].X;

        for (var i = 1; i < count; i++)
        {
            var x = UnwrapX(raw[i].Pixel.X, unwrapped[i - 1].X, worldSize);
            unwrapped[i] = new Point(x, raw[i].Pixel.Y);
            minX = Math.Min(minX, x);
            maxX = Math.Max(maxX, x);
        }

        var closingX = item.IsPolygonClosed
            ? UnwrapX(raw[0].Pixel.X, unwrapped[^1].X, worldSize)
            : unwrapped[^1].X;
        var wrapCount = item.IsPolygonClosed
            ? (int)Math.Round((closingX - unwrapped[0].X) / worldSize)
            : 0;
        minX = Math.Min(minX, closingX);
        maxX = Math.Max(maxX, closingX);

        int kMin,
            kMax;
        if (minX >= -eps && maxX <= worldSize + eps)
        {
            kMin = 0;
            kMax = 0;
        }
        else
        {
            kMin = (int)Math.Floor(minX / worldSize);
            kMax = Math.Max(kMin, (int)Math.Ceiling(maxX / worldSize) - 1);
        }

        // Fast path: closed non-polar polygon with all vertices inside projection latitude bounds.
        if (item.IsPolygonClosed && wrapCount == 0 && !hasOutOfRangeLat && count >= 3)
        {
            var combined = BuildClosedCopies(unwrapped, kMin, kMax, worldSize, state.Offset);
            return new CachedPolygonGeometry(combined, null, null);
        }

        StreamGeometry? fill = null;
        if (item.IsPolygonClosed && count >= 3)
        {
            fill =
                wrapCount == 0
                    ? BuildClosedCopies(unwrapped, kMin, kMax, worldSize, state.Offset)
                    : BuildPolarCapFill(
                        unwrapped,
                        closingX,
                        wrapCount,
                        kMin,
                        kMax,
                        worldSize,
                        state.Offset
                    );
        }

        var stroke = BuildStroke(
            unwrapped,
            raw,
            closingX,
            item.IsPolygonClosed,
            maxLatitude,
            kMin,
            kMax,
            worldSize,
            state.Offset
        );
        return new CachedPolygonGeometry(null, fill, stroke);
    }

    private static StreamGeometry BuildClosedCopies(
        Point[] unwrapped,
        int kMin,
        int kMax,
        double worldSize,
        Point offset
    )
    {
        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        if (kMin != kMax)
        {
            ctx.SetFillRule(FillRule.NonZero);
        }

        for (var k = kMin; k <= kMax; k++)
        {
            var dx = offset.X - (k * worldSize);
            ctx.BeginFigure(new Point(unwrapped[0].X + dx, unwrapped[0].Y + offset.Y), true);
            for (var i = 1; i < unwrapped.Length; i++)
            {
                ctx.LineTo(new Point(unwrapped[i].X + dx, unwrapped[i].Y + offset.Y));
            }

            ctx.EndFigure(true);
        }

        return geometry;
    }

    private static StreamGeometry BuildPolarCapFill(
        Point[] unwrapped,
        double closingX,
        int wrapCount,
        int kMin,
        int kMax,
        double worldSize,
        Point offset
    )
    {
        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        ctx.SetFillRule(FillRule.NonZero);

        var isNorthCap = wrapCount < 0;
        var poleY = (isNorthCap ? 0.0 : worldSize) + offset.Y;
        var wraps = Math.Abs(wrapCount);
        var step = -wrapCount;

        for (var r = 0; r < wraps; r++)
        {
            var kStart = isNorthCap ? kMin + r : kMax - r;
            var firstX = unwrapped[0].X + offset.X - (kStart * worldSize);
            var lastX = firstX;

            ctx.BeginFigure(new Point(firstX, unwrapped[0].Y + offset.Y), true);
            for (var k = kStart; isNorthCap ? k <= kMax : k >= kMin; k += step)
            {
                var dx = offset.X - (k * worldSize);
                for (var i = 1; i < unwrapped.Length; i++)
                {
                    ctx.LineTo(new Point(unwrapped[i].X + dx, unwrapped[i].Y + offset.Y));
                }

                lastX = closingX + dx;
                ctx.LineTo(new Point(lastX, unwrapped[0].Y + offset.Y));
            }

            ctx.LineTo(new Point(lastX, poleY));
            ctx.LineTo(new Point(firstX, poleY));
            ctx.EndFigure(true);
        }

        return geometry;
    }

    private static StreamGeometry BuildStroke(
        Point[] unwrapped,
        List<(Point Pixel, double Lat)> raw,
        double closingX,
        bool isClosed,
        double maxLatitude,
        int kMin,
        int kMax,
        double worldSize,
        Point offset
    )
    {
        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        var count = unwrapped.Length;
        var edgeCount = isClosed && count > 2 ? count : count - 1;

        for (var k = kMin; k <= kMax; k++)
        {
            var dx = offset.X - (k * worldSize);
            var drawing = false;

            for (var i = 0; i < edgeCount; i++)
            {
                var nextIdx = (i + 1) % count;
                if (BothBeyondLatitudeLimit(raw[i].Lat, raw[nextIdx].Lat, maxLatitude))
                {
                    if (drawing)
                    {
                        ctx.EndFigure(false);
                        drawing = false;
                    }

                    continue;
                }

                var a = unwrapped[i];
                var b = i + 1 < count ? unwrapped[i + 1] : new Point(closingX, unwrapped[0].Y);
                if (!drawing)
                {
                    ctx.BeginFigure(new Point(a.X + dx, a.Y + offset.Y), false);
                    drawing = true;
                }

                ctx.LineTo(new Point(b.X + dx, b.Y + offset.Y));
            }

            if (drawing)
            {
                ctx.EndFigure(false);
            }
        }

        return geometry;
    }

    private static bool BothBeyondLatitudeLimit(double latA, double latB, double maxLatitude) =>
        (latA > maxLatitude && latB > maxLatitude) || (latA < -maxLatitude && latB < -maxLatitude);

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

    private static bool SameWorldPoint(Point a, Point b, double worldSize, double eps)
    {
        if (Math.Abs(a.Y - b.Y) > eps)
        {
            return false;
        }

        var dx = Math.Abs(a.X - b.X);
        return dx <= eps || Math.Abs(dx - worldSize) <= eps;
    }

    private readonly struct CachedPolygonGeometry(
        StreamGeometry? combined,
        StreamGeometry? fill,
        StreamGeometry? stroke
    )
    {
        public StreamGeometry? Combined { get; } = combined;
        public StreamGeometry? Fill { get; } = fill;
        public StreamGeometry? Stroke { get; } = stroke;
    }

    private readonly struct GeometryBuildState
    {
        public GeometryBuildState(
            IMapProjection projection,
            int zoom,
            int tileSize,
            double worldSize,
            Point offset
        )
        {
            Projection = projection;
            Zoom = zoom;
            TileSize = tileSize;
            WorldSize = worldSize;
            Offset = offset;
        }

        public IMapProjection Projection { get; }
        public int Zoom { get; }
        public int TileSize { get; }
        public double WorldSize { get; }
        public Point Offset { get; }
    }
}
