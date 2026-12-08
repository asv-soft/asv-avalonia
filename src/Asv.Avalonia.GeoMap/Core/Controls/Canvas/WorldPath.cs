using Asv.Common;
using Avalonia;

namespace Asv.Avalonia.GeoMap;

/// <summary>Projects a geographic path into world pixels and resolves its antimeridian crossings.</summary>
/// <remarks>
/// The indexer follows the continuous path across world copies. <see cref="Segments"/> and
/// <see cref="VisibleVertices"/> return positions in a single world, before map rotation or translation.
/// Source indices refer to the original input even when projection skips a point. Use the same input
/// order when looking up per-vertex data such as altitude.
/// </remarks>
internal sealed class WorldPath
{
    private const int ProjectionToleranceUlps = 4;
    private const double RelativeClosureTolerance = 1e-12;

    private readonly Vertex[] _vertices;
    private readonly double _maxLatitude;
    private readonly int _edgeCount;
    private readonly int _closingSourceIndex;

    public WorldPath(
        IList<GeoPoint> points,
        bool closed,
        IMapProjection projection,
        int zoom,
        int tileSize
    )
    {
        WorldSize = tileSize * Math.Pow(2, zoom);

        // Scale the rounding allowance with the projected world, so short crossings remain visible.
        var pixelTolerance = ProjectionToleranceUlps * (Math.BitIncrement(WorldSize) - WorldSize);
        _maxLatitude = projection.MaxLatitude;
        _vertices = new Vertex[points.Count];
        for (var i = 0; i < points.Count; i++)
        {
            var point = points[i];
            var pixel = projection.Wgs84ToPixels(
                new GeoPoint(point.Latitude, point.Longitude, 0),
                zoom,
                tileSize
            );
            if (!double.IsFinite(pixel.X) || !double.IsFinite(pixel.Y))
            {
                continue;
            }

            var (x, side) = NormalizeX(pixel.X, pixelTolerance);
            _vertices[Count++] = new Vertex(new Point(x, pixel.Y), point.Latitude, i)
            {
                Sides = side,
            };
            HasClampedVertices |= Math.Abs(point.Latitude) > _maxLatitude;
            HasSeamVertices |= side != Seam.None;
        }

        var projectedCount = Count;
        while (closed && Count > 2 && SameVertex(_vertices[0], _vertices[Count - 1]))
        {
            Count--;
        }

        IsClosed = closed && Count >= 3;
        _edgeCount = IsClosed ? Count : Math.Max(0, Count - 1);
        if (Count == 0)
        {
            return;
        }

        // The last edge can end at the first position with different source data.
        _closingSourceIndex =
            IsClosed && Count < projectedCount
                ? _vertices[Count].SourceIndex
                : _vertices[0].SourceIndex;
        (WrapCount, MinCopy, MaxCopy) = Unwrap(pixelTolerance);
        if (HasSeamVertices)
        {
            ResolveSeams();
        }
    }

    private (double X, Seam Side) NormalizeX(double x, double tolerance)
    {
        if (x <= -tolerance || x >= WorldSize + tolerance)
        {
            x %= WorldSize;
            if (x < 0)
            {
                x += WorldSize;
            }
        }

        if (x.EqualsWithTolerance(0, tolerance))
        {
            return (0, Seam.Left);
        }

        return x.EqualsWithTolerance(WorldSize, tolerance)
            ? (WorldSize, Seam.Right)
            : (x, Seam.None);
    }

    private (int Wraps, int Min, int Max) Unwrap(double tolerance)
    {
        var min = _vertices[0].Pixel.X;
        var max = min;
        var copy = 0;
        var half = WorldSize / 2;
        for (var i = 1; i <= _edgeCount; i++)
        {
            // Compare original pixels so accumulated translations cannot change a westward tie.
            var x = _vertices[i % Count].Pixel.X;
            var delta = x - _vertices[i - 1].Pixel.X;
            if (delta > half || delta.EqualsWithTolerance(half, tolerance))
            {
                copy--;
            }
            else if (delta < -half && !delta.EqualsWithTolerance(-half, tolerance))
            {
                copy++;
            }

            if (i < Count)
            {
                _vertices[i].Copy = copy;
            }

            var unwrapped = x + (copy * WorldSize);
            min = Math.Min(min, unwrapped);
            max = Math.Max(max, unwrapped);
        }

        var wraps = IsClosed ? copy : 0;
        if (min >= 0 && max <= WorldSize)
        {
            return (wraps, 0, 0);
        }

        var firstCopy = (int)Math.Floor(min / WorldSize);
        return (wraps, firstCopy, Math.Max(firstCopy, (int)Math.Ceiling(max / WorldSize) - 1));
    }

    /// <summary>Number of projected vertices, excluding repeated closing positions.</summary>
    public int Count { get; }

    /// <summary>True when closure was requested and at least three vertices remain.</summary>
    public bool IsClosed { get; }
    public bool HasClampedVertices { get; }
    public bool HasSeamVertices { get; }
    public double WorldSize { get; }

    /// <summary>Signed world turns of the closed path, positive eastward. Open paths return zero.</summary>
    public int WrapCount { get; }

    /// <summary>First world copy intersected by the unwrapped path.</summary>
    public int MinCopy { get; }

    /// <summary>Last world copy intersected by the unwrapped path, inclusive.</summary>
    public int MaxCopy { get; }

    /// <summary>Gets an unwrapped vertex. For a closed path, index <see cref="Count"/> gives the closing position.</summary>
    public Point this[int index]
    {
        get
        {
            var closing = index == Count;
            var vertex = _vertices[closing ? 0 : index];
            var copy = closing ? WrapCount : vertex.Copy;
            return new Point(vertex.Pixel.X + (copy * WorldSize), vertex.Pixel.Y);
        }
    }

    private bool SameVertex(Vertex a, Vertex b)
    {
        var pixels = Math.Max(
            ToleranceEqualExtension.CDoubleEpsilon,
            WorldSize * RelativeClosureTolerance
        );
        var dx = Math.Abs(a.Pixel.X - b.Pixel.X);
        return (dx.EqualsWithTolerance(0, pixels) || dx.EqualsWithTolerance(WorldSize, pixels))
            && a.Pixel.Y.EqualsWithTolerance(b.Pixel.Y, pixels)
            && a.Latitude.EqualsWithTolerance(b.Latitude);
    }

    private bool OnSeam(int i) => _vertices[i].Sides != Seam.None;

    private void ResolveSeams()
    {
        // Start outside a seam run so a closed contour's first and last vertices stay connected.
        var start = 0;
        if (IsClosed)
        {
            while (start < Count && OnSeam(start))
            {
                start++;
            }
        }

        var end = start + Count;
        for (var i = start; i < end; )
        {
            if (!OnSeam(i % Count))
            {
                i++;
                continue;
            }

            var first = i;
            while (i < end && OnSeam(i % Count))
            {
                i++;
            }

            var sides = Seam.None;
            if (first > start)
            {
                var incoming = (first - 1) % Count;
                sides |= this[incoming + 1].X > this[incoming].X ? Seam.Right : Seam.Left;
            }

            if (i < end || (IsClosed && start < Count))
            {
                var outgoing = (i - 1) % Count;
                sides |= this[outgoing + 1].X > this[outgoing].X ? Seam.Left : Seam.Right;
            }

            if (sides == Seam.None)
            {
                // A path entirely on the seam has no neighboring segment to choose a side.
                for (var j = 0; j < Count; j++)
                {
                    sides |= _vertices[j].Sides;
                }
            }

            for (var j = first; j < i; j++)
            {
                _vertices[j % Count].Sides = sides;
            }
        }
    }

    /// <summary>
    /// Enumerates positions within the latitude limit, once per visible side of the antimeridian.
    /// The incoming and outgoing source indices coincide except at an explicitly repeated closing position.
    /// </summary>
    public IEnumerable<(Point Point, int IncomingIndex, int OutgoingIndex)> VisibleVertices()
    {
        for (var i = 0; i < Count; i++)
        {
            var v = _vertices[i];
            if (Math.Abs(v.Latitude) > _maxLatitude)
            {
                continue;
            }

            var incoming = i == 0 ? _closingSourceIndex : v.SourceIndex;
            if (v.Sides == Seam.None)
            {
                yield return (v.Pixel, incoming, v.SourceIndex);
            }

            if ((v.Sides & Seam.Left) != 0)
            {
                yield return (new Point(0, v.Pixel.Y), incoming, v.SourceIndex);
            }

            if ((v.Sides & Seam.Right) != 0)
            {
                yield return (new Point(WorldSize, v.Pixel.Y), incoming, v.SourceIndex);
            }
        }
    }

    /// <summary>
    /// Enumerates visible edge pieces in traversal order. Crossing the antimeridian splits one
    /// source edge into two pieces. A segment along the seam follows the adjacent edges.
    /// </summary>
    public IEnumerable<Segment> Segments()
    {
        for (var i = 0; i < _edgeCount; i++)
        {
            var a = _vertices[i];
            var b = _vertices[(i + 1) % Count];
            if (
                (a.Latitude > _maxLatitude && b.Latitude > _maxLatitude)
                || (a.Latitude < -_maxLatitude && b.Latitude < -_maxLatitude)
            )
            {
                continue;
            }

            var closing = i + 1 == Count;
            var endIndex = closing ? _closingSourceIndex : b.SourceIndex;
            if (a.Sides != Seam.None && b.Sides != Seam.None)
            {
                if ((a.Sides & Seam.Left) != 0)
                {
                    yield return new Segment(
                        new Point(0, a.Pixel.Y),
                        new Point(0, b.Pixel.Y),
                        a.SourceIndex,
                        endIndex
                    );
                }

                if ((a.Sides & Seam.Right) != 0)
                {
                    yield return new Segment(
                        new Point(WorldSize, a.Pixel.Y),
                        new Point(WorldSize, b.Pixel.Y),
                        a.SourceIndex,
                        endIndex
                    );
                }

                continue;
            }

            var endCopy = closing ? WrapCount : b.Copy;
            var shift = endCopy - a.Copy;
            if (shift == 0)
            {
                yield return new Segment(a.Pixel, b.Pixel, a.SourceIndex, endIndex);
                continue;
            }

            var edge = shift > 0 ? WorldSize : 0;
            var opposite = WorldSize - edge;
            var bx = b.Pixel.X + (shift * WorldSize);
            if (a.Sides != Seam.None)
            {
                yield return new Segment(
                    new Point(opposite, a.Pixel.Y),
                    b.Pixel,
                    a.SourceIndex,
                    endIndex
                );
                continue;
            }

            if (b.Sides != Seam.None)
            {
                yield return new Segment(
                    a.Pixel,
                    new Point(edge, b.Pixel.Y),
                    a.SourceIndex,
                    endIndex
                );
                continue;
            }

            var t = (edge - a.Pixel.X) / (bx - a.Pixel.X);
            var y = a.Pixel.Y + ((b.Pixel.Y - a.Pixel.Y) * t);
            yield return new Segment(
                a.Pixel,
                new Point(edge, y),
                a.SourceIndex,
                endIndex,
                endFraction: t
            );
            yield return new Segment(
                new Point(opposite, y),
                b.Pixel,
                a.SourceIndex,
                endIndex,
                startFraction: t
            );
        }
    }

    /// <summary>
    /// A piece of a projected edge. Both indices identify the original endpoints. Fractions
    /// measure progress along that edge from 0 to 1, including across world copies.
    /// </summary>
    internal readonly struct Segment(
        Point start,
        Point end,
        int startIndex,
        int endIndex,
        double startFraction = 0,
        double endFraction = 1
    )
    {
        public Point Start { get; } = start;
        public Point End { get; } = end;
        public int StartIndex { get; } = startIndex;
        public int EndIndex { get; } = endIndex;
        public double StartFraction { get; } = startFraction;
        public double EndFraction { get; } = endFraction;
    }

    private struct Vertex(Point pixel, double latitude, int sourceIndex)
    {
        public readonly Point Pixel = pixel;
        public readonly double Latitude = latitude;
        public readonly int SourceIndex = sourceIndex;
        public int Copy;
        public Seam Sides;
    }

    [Flags]
    private enum Seam : byte
    {
        None = 0,
        Left = 1,
        Right = 2,
    }
}
