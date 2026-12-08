using System.Collections.Specialized;
using System.Diagnostics;
using Asv.Common;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using R3;

namespace Asv.Avalonia.GeoMap;

public partial class PolygonLayer : Control
{
    private readonly Dictionary<MapItem, CachedPolygonGeometry> _geometryCache = new();
    private readonly Dictionary<MapItem, Action> _unsubscribePolygon = new();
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

        // Several containers can share a collection, but each has its own cached geometry.
        void Changed(object? sender, NotifyCollectionChangedEventArgs e) =>
            InvalidateGeometry(container);
        collection.CollectionChanged += Changed;
        _unsubscribePolygon[container] = () => collection.CollectionChanged -= Changed;
    }

    private void UntrackPolygon(MapItem container)
    {
        if (_unsubscribePolygon.Remove(container, out var unsubscribe))
        {
            unsubscribe();
        }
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

        if (
            e.Property == MapItem.IsPolygonClosedProperty
            || e.Property == MapItem.IsPolygonFillInvertedProperty
        )
        {
            InvalidateGeometry(container);
            return;
        }

        if (e.Property == MapItem.PenProperty || e.Property == MapItem.FillProperty)
        {
            _renderRequestSubject.OnNext(Unit.Default);
        }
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
            double.IsFinite(rotation) && !rotation.EqualsWithTolerance(0)
                ? Matrix.CreateTranslation(-halfWidth, -halfHeight)
                    * Matrix.CreateRotation(rotation * Math.PI / 180.0)
                    * Matrix.CreateTranslation(halfWidth, halfHeight)
                : Matrix.Identity;
        var state = new GeometryBuildState(projection, zoom, tileSize, offset);
        var clip = new Rect(clipLeft, clipTop, clipRight - clipLeft, clipBottom - clipTop);

        using (context.PushTransform(matrix))
        using (context.PushClip(clip))
        {
            foreach (var sourceItem in Source.GetRealizedContainers())
            {
                if (sourceItem is not MapItem child)
                {
                    continue;
                }

                if (child.Polygon is not { Count: > 1 })
                {
                    if (
                        child.IsPolygonClosed
                        && child.IsPolygonFillInverted
                        && child.Polygon is { Count: 0 }
                    )
                    {
                        context.DrawRectangle(child.Fill, null, clip);
                    }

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

        var path = new WorldPath(
            polygon,
            item.IsPolygonClosed,
            state.Projection,
            state.Zoom,
            state.TileSize
        );
        if (path.Count < 2)
        {
            return default;
        }

        StreamGeometry? fill = null;
        if (path.IsClosed)
        {
            fill =
                path.WrapCount == 0
                    ? BuildClosedCopies(path, state.Offset, item.IsPolygonFillInverted)
                    : BuildPolarCapFill(path, state.Offset, item.IsPolygonFillInverted);

            // Without a cut or latitude clipping, the fill boundary is also the outline.
            if (
                !item.IsPolygonFillInverted
                && path.WrapCount == 0
                && path.MinCopy == path.MaxCopy
                && !path.HasClampedVertices
                && !path.HasSeamVertices
            )
            {
                return new CachedPolygonGeometry(fill, null, null);
            }
        }

        return new CachedPolygonGeometry(null, fill, BuildStroke(path, state.Offset));
    }

    private static StreamGeometry BuildClosedCopies(WorldPath path, Point offset, bool invert)
    {
        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        if (invert)
        {
            // Even-odd fill cuts the visible copies of the contour out of the world rectangle.
            ctx.SetFillRule(FillRule.EvenOdd);
            ctx.BeginFigure(offset, true);
            ctx.LineTo(new Point(offset.X + path.WorldSize, offset.Y));
            ctx.LineTo(new Point(offset.X + path.WorldSize, offset.Y + path.WorldSize));
            ctx.LineTo(new Point(offset.X, offset.Y + path.WorldSize));
            ctx.EndFigure(true);
        }
        else if (path.MinCopy != path.MaxCopy)
        {
            ctx.SetFillRule(FillRule.NonZero);
        }

        for (var k = path.MinCopy; k <= path.MaxCopy; k++)
        {
            var dx = offset.X - (k * path.WorldSize);
            ctx.BeginFigure(new Point(path[0].X + dx, path[0].Y + offset.Y), true);
            for (var i = 1; i < path.Count; i++)
            {
                ctx.LineTo(new Point(path[i].X + dx, path[i].Y + offset.Y));
            }

            ctx.EndFigure(true);
        }

        return geometry;
    }

    private static StreamGeometry BuildPolarCapFill(WorldPath path, Point offset, bool invert)
    {
        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        ctx.SetFillRule(FillRule.NonZero);

        var westward = path.WrapCount < 0;
        var poleY = (westward != invert ? 0.0 : path.WorldSize) + offset.Y;
        var wraps = Math.Abs(path.WrapCount);
        var step = -path.WrapCount;

        for (var r = 0; r < wraps; r++)
        {
            var kStart = westward ? path.MinCopy + r : path.MaxCopy - r;
            var firstX = path[0].X + offset.X - (kStart * path.WorldSize);
            var lastX = firstX;

            ctx.BeginFigure(new Point(firstX, path[0].Y + offset.Y), true);
            for (var k = kStart; westward ? k <= path.MaxCopy : k >= path.MinCopy; k += step)
            {
                var dx = offset.X - (k * path.WorldSize);
                for (var i = 1; i < path.Count; i++)
                {
                    ctx.LineTo(new Point(path[i].X + dx, path[i].Y + offset.Y));
                }

                lastX = path[path.Count].X + dx;
                ctx.LineTo(new Point(lastX, path[0].Y + offset.Y));
            }

            ctx.LineTo(new Point(lastX, poleY));
            ctx.LineTo(new Point(firstX, poleY));
            ctx.EndFigure(true);
        }

        return geometry;
    }

    private static StreamGeometry BuildStroke(WorldPath path, Point offset)
    {
        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        Point? previous = null;
        foreach (var segment in path.Segments())
        {
            if (previous is null || !previous.Value.NearlyEquals(segment.Start))
            {
                if (previous.HasValue)
                {
                    ctx.EndFigure(false);
                }

                ctx.BeginFigure(segment.Start + offset, false);
            }

            ctx.LineTo(segment.End + offset);
            previous = segment.End;
        }

        if (previous.HasValue)
        {
            ctx.EndFigure(false);
        }

        return geometry;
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
        public GeometryBuildState(IMapProjection projection, int zoom, int tileSize, Point offset)
        {
            Projection = projection;
            Zoom = zoom;
            TileSize = tileSize;
            Offset = offset;
        }

        public IMapProjection Projection { get; }
        public int Zoom { get; }
        public int TileSize { get; }
        public Point Offset { get; }
    }
}
