using Asv.Avalonia.GeoMap;
using Asv.Common;
using Avalonia;
using Xunit;

namespace Asv.Avalonia.Test;

public class WorldPathTest
{
    private const int Zoom = 2;
    private const int TileSize = 256;
    private const double WorldSize = TileSize * (1 << Zoom);

    [Theory]
    [InlineData(-177, 3, -180)]
    [InlineData(3, -177, -180)]
    [InlineData(-177, 2.999999, 179.999999)]
    [InlineData(-177, 3.000001, -179.999999)]
    public void Create_NearHalfWorld_OnlyBreaksTiesWestward(
        double from,
        double to,
        double expectedDegrees
    )
    {
        // Arrange
        GeoPoint[] line = [new(0, from, 0), new(0, to, 0)];

        // Act
        var path = Project(line, false);

        // Assert
        var delta = path[1].X - path[0].X;
        Assert.Equal(expectedDegrees, (delta * 360) / WorldSize, precision: 9);
        Assert.Equal(delta, path.Segments().Sum(s => s.End.X - s.Start.X), precision: 9);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Create_HalfWorldTriangle_KeepsWestwardEdgeFromAnyStart(int start)
    {
        // Arrange
        GeoPoint[] triangle = [new(50, 170, 0), new(10, -165, 0), new(10, 15, 0)];

        // Act
        var path = Project(Rotate(triangle, start));
        var horizontal = path.Segments().Where(s => s.Start.Y == s.End.Y).ToArray();

        // Assert
        Assert.Equal(0, path.WrapCount);
        Assert.Equal(path[0], path[path.Count]);
        Assert.Equal(2, horizontal.Length);
        Assert.Equal(-WorldSize / 2, horizontal.Sum(s => s.End.X - s.Start.X), precision: 9);
    }

    [Theory]
    [InlineData(170, -180, WorldSize)]
    [InlineData(-170, 180, 0)]
    [InlineData(170, 180, WorldSize)]
    [InlineData(-170, -180, 0)]
    public void Segments_RectangleAlongAntimeridian_KeepsEdgeAndStemsOnInteriorSide(
        double longitude,
        double seam,
        double expectedX
    )
    {
        // Arrange
        GeoPoint[] rectangle =
        [
            new(30, longitude, 50),
            new(30, seam, 50),
            new(10, seam, 50),
            new(10, longitude, 50),
        ];

        // Act
        var path = Project(rectangle);

        // Assert
        var edge = Assert.Single(path.Segments(), s => IsSeam(s.Start) && IsSeam(s.End));
        Assert.Equal(expectedX, edge.Start.X);
        Assert.Equal(expectedX, edge.End.X);
        Assert.Equal(
            [expectedX, expectedX],
            path.VisibleVertices().Where(s => IsSeam(s.Point)).Select(s => s.Point.X)
        );
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Segments_PolarRingAlongSeam_ShowsBothSidesFromAnyStart(int start)
    {
        // Arrange
        GeoPoint[] ring = [new(70, 180, 50), new(60, 180, 50), new(60, 60, 50), new(70, -60, 50)];

        // Act
        var path = Project(Rotate(ring, start));

        // Assert
        Assert.Equal(-1, path.WrapCount);
        var seam = path.Segments().Where(s => IsSeam(s.Start) && IsSeam(s.End));
        Assert.Equal([0d, WorldSize], seam.Select(s => s.Start.X).Order());
        Assert.Equal(
            [0d, 0d, WorldSize, WorldSize],
            path.VisibleVertices().Where(s => IsSeam(s.Point)).Select(s => s.Point.X).Order()
        );
    }

    [Fact]
    public void Create_NearlyRepeatedClosingPoint_DoesNotIntroduceAnExtraCopy()
    {
        // Arrange
        GeoPoint[] points =
        [
            new(30, -180, 50),
            new(10, -180, 50),
            new(10, 170, 50),
            new(30, 170, 50),
            new(30, -179.9999999999, 50),
        ];

        // Act
        var path = Project(points);

        // Assert
        Assert.Equal(4, path.Count);
        Assert.Equal(path.MinCopy, path.MaxCopy);
        Assert.Equal(4, path.Segments().Count());
        Assert.All(path.VisibleVertices(), s => Assert.True(s.Point.X > WorldSize / 2));
    }

    [Fact]
    public void Segments_InvalidPosition_PreservesSourceIndicesAndSplitFractions()
    {
        // Arrange
        GeoPoint[] line = [new(30, 170, -10), new(double.NaN, 0, 0), new(10, -170, 20)];

        // Act
        var path = Project(line, false);
        var edges = path.Segments().ToArray();

        // Assert
        Assert.Equal(2, path.VisibleVertices().Count());
        Assert.Equal(2, edges.Length);
        Assert.Equal(WorldSize, edges[0].End.X);
        Assert.Equal(0, edges[1].Start.X);
        Assert.Equal(edges[0].End.Y, edges[1].Start.Y);
        Assert.All(
            edges,
            edge =>
            {
                Assert.Equal(0, edge.StartIndex);
                Assert.Equal(2, edge.EndIndex);
            }
        );
        Assert.Equal(0, edges[0].StartFraction);
        Assert.Equal(0.5, edges[0].EndFraction, precision: 9);
        Assert.Equal(edges[0].EndFraction, edges[1].StartFraction);
        Assert.Equal(1, edges[1].EndFraction);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(90)]
    [InlineData(double.NaN)]
    public void Segments_ExplicitClosure_KeepsIncomingAndOutgoingSourceIndices(double altitude)
    {
        // Arrange
        GeoPoint[] ring =
        [
            new(0, 170, 10),
            new(10, 160, 20),
            new(0, -170, 30),
            new(0, 170, altitude),
        ];

        // Act
        var path = Project(ring);
        var closing = path.Segments().Where(s => s.StartIndex == 2).ToArray();
        var first = path.VisibleVertices().First();

        // Assert
        Assert.Equal(3, path.Count);
        Assert.True(path.IsClosed);
        Assert.Equal(0, path.WrapCount);
        Assert.Equal(3, first.IncomingIndex);
        Assert.Equal(0, first.OutgoingIndex);
        Assert.Equal(2, closing.Length);
        Assert.All(closing, s => Assert.Equal(3, s.EndIndex));
        Assert.Equal(0.5, closing[0].EndFraction, precision: 9);
        Assert.Equal(closing[0].EndFraction, closing[1].StartFraction);
    }

    [Theory]
    [InlineData(1, 170, -179.99999999999994)]
    [InlineData(1, -170, 179.99999999999994)]
    [InlineData(19, 170, -179.99999999999994)]
    [InlineData(19, -170, 179.99999999999994)]
    public void Segments_WithinProjectionRoundoff_SnapsEndpointAndVertexToSameEdge(
        int zoom,
        double start,
        double end
    )
    {
        // Arrange
        GeoPoint[] line = [new(10, start, 50), new(10, end, 50)];
        var expectedX = start > 0 ? TileSize * (1 << zoom) : 0;

        // Act
        var path = new WorldPath(line, false, WebMercatorProjection.Instance, zoom, TileSize);

        // Assert
        Assert.True(path.HasSeamVertices);
        Assert.Equal(expectedX, Assert.Single(path.Segments()).End.X);
        Assert.Equal(expectedX, path.VisibleVertices().Last().Point.X);
        Assert.Equal(expectedX, path[1].X);
    }

    [Fact]
    public void Segments_JustBeforeAntimeridian_PreservesShortPartAndOriginalStem()
    {
        // Arrange
        GeoPoint[] line = [new(10, 179.99999995, 50), new(10, -10, 50)];

        // Act
        var path = Project(line, false);

        // Assert
        Assert.Equal(2, path.Segments().Count());
        Assert.Equal(path[0], path.VisibleVertices().First().Point);
        Assert.True(path[0].X < WorldSize);
    }

    [Fact]
    public void Segments_BeyondLatitudeLimit_OmitsOnlyEdgesOutsideTheSameBound()
    {
        // Arrange
        GeoPoint[] line = [new(80, 10, 10), new(87, 30, 20), new(89, 40, 30)];

        // Act
        var path = Project(line, false);

        // Assert
        Assert.Equal(path[0], Assert.Single(path.VisibleVertices()).Point);
        Assert.Equal(path[1], Assert.Single(path.Segments()).End);
    }

    [Theory]
    [InlineData(82, 1000, -1)]
    [InlineData(-82, 1000, 1)]
    [InlineData(55, 11500, -1)]
    [InlineData(0, 600, 0)]
    public void Create_PreloadRing_ClosesOnceAndPreservesWinding(
        double latitude,
        double radiusKm,
        int wraps
    )
    {
        // Arrange
        var points = MapPreloadTilePlanner.CreateBoundary(
            new GeoPoint(latitude, 179, 50),
            radiusKm
        );

        // Act
        var forward = Project(points.ToArray());
        var reverse = Project(points.Reverse().ToArray());

        // Assert
        Assert.Equal(points.Count - 1, forward.Count);
        Assert.Equal(forward.Count, reverse.Count);
        Assert.Equal(wraps, forward.WrapCount);
        Assert.Equal(-wraps, reverse.WrapCount);
    }

    [Fact]
    public void Segments_OpenRouteAlongAntimeridian_ContinuesOnBothMapEdges()
    {
        // Arrange
        GeoPoint[] line =
        [
            new(30, 170, 50),
            new(30, -180, 50),
            new(10, 180, 50),
            new(10, -170, 50),
        ];

        // Act
        var path = Project(line, false);
        var segments = path.Segments().ToArray();

        // Assert
        Assert.False(path.IsClosed);
        Assert.Equal(4, segments.Length);
        Assert.Equal(
            [0d, WorldSize],
            segments.Where(s => IsSeam(s.Start) && IsSeam(s.End)).Select(s => s.Start.X).Order()
        );
        Assert.Equal(6, path.VisibleVertices().Count());
    }

    private static bool IsSeam(Point point) => point.X is 0 or WorldSize;

    private static GeoPoint[] Rotate(GeoPoint[] points, int start) =>
        [.. points.Skip(start), .. points.Take(start)];

    private static WorldPath Project(GeoPoint[] points, bool closed = true) =>
        new(points, closed, WebMercatorProjection.Instance, Zoom, TileSize);
}
