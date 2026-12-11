using Asv.Avalonia.GeoMap;
using Asv.Common;
using Avalonia;
using Xunit;

namespace Asv.Avalonia.Test;

public class WebMercatorProjectionTest
{
    private const int TileSize = 256;
    private const int Zoom = 2;
    private const double MapSize = 1024;

    private readonly IMapProjection _projection = WebMercatorProjection.Instance;

    [Theory]
    [InlineData(0, 0, 512, 512)]
    [InlineData(0, -180, 0, 512)]
    [InlineData(0, 180, MapSize, 512)]
    public void Wgs84ToPixels_StandardCoordinates_MapsToExpectedPixels(
        double latitude,
        double longitude,
        double expectedX,
        double expectedY
    )
    {
        // Arrange
        var point = new GeoPoint(latitude, longitude, 0);

        // Act
        var pixel = _projection.Wgs84ToPixels(point, Zoom, TileSize);

        // Assert
        Assert.Equal(expectedX, pixel.X, precision: 6);
        Assert.Equal(expectedY, pixel.Y, precision: 6);
    }

    [Theory]
    [InlineData(WebMercatorProjection.LatitudeLimit, 0)]
    [InlineData(89, 0)]
    [InlineData(90, 0)]
    [InlineData(-WebMercatorProjection.LatitudeLimit, MapSize)]
    [InlineData(-89, MapSize)]
    [InlineData(-90, MapSize)]
    public void Wgs84ToPixels_LatitudeAtOrBeyondMercatorLimit_ClampsToWorldBounds(
        double latitude,
        double expectedY
    )
    {
        // Arrange
        var point = new GeoPoint(latitude, 90, 0);

        // Act
        var pixel = _projection.Wgs84ToPixels(point, Zoom, TileSize);

        // Assert
        Assert.True(double.IsFinite(pixel.X));
        Assert.True(double.IsFinite(pixel.Y));
        Assert.Equal(768, pixel.X, precision: 6);
        Assert.InRange(pixel.Y, 0, MapSize);
        Assert.Equal(expectedY, pixel.Y, precision: 6);
    }

    [Theory]
    [InlineData(double.NaN, 0)]
    [InlineData(0, double.NaN)]
    [InlineData(double.PositiveInfinity, 0)]
    [InlineData(double.NegativeInfinity, 0)]
    [InlineData(0, double.PositiveInfinity)]
    [InlineData(0, double.NegativeInfinity)]
    public void Wgs84ToPixels_NonFiniteCoordinates_ReturnsNaN(double latitude, double longitude)
    {
        // Arrange
        var point = new GeoPoint(latitude, longitude, 0);

        // Act
        var pixel = _projection.Wgs84ToPixels(point, Zoom, TileSize);

        // Assert
        Assert.True(double.IsNaN(pixel.X));
        Assert.True(double.IsNaN(pixel.Y));
    }

    [Theory]
    [InlineData(-256, WebMercatorProjection.LatitudeLimit)]
    [InlineData(-1, WebMercatorProjection.LatitudeLimit)]
    [InlineData(0, WebMercatorProjection.LatitudeLimit)]
    [InlineData(MapSize, -WebMercatorProjection.LatitudeLimit)]
    [InlineData(MapSize + 1, -WebMercatorProjection.LatitudeLimit)]
    [InlineData(MapSize + 256, -WebMercatorProjection.LatitudeLimit)]
    public void PixelsToWgs84_YAtOrBeyondWorldBounds_ClampsToMercatorLatitude(
        double pixelY,
        double expectedLatitude
    )
    {
        // Arrange
        var pixel = new Point(MapSize * 0.5, pixelY);

        // Act
        var geo = _projection.PixelsToWgs84(pixel, Zoom, TileSize);

        // Assert
        Assert.Equal(expectedLatitude, geo.Latitude, precision: 6);
        Assert.Equal(0, geo.Longitude, precision: 6);
    }

    [Theory]
    [InlineData(-256, 90)]
    [InlineData(-128, 135)]
    [InlineData(MapSize, -180)]
    [InlineData(MapSize + 256, -90)]
    public void PixelsToWgs84_XOutsideWorldBounds_WrapsLongitude(
        double pixelX,
        double expectedLongitude
    )
    {
        // Arrange
        var pixel = new Point(pixelX, MapSize * 0.5);

        // Act
        var geo = _projection.PixelsToWgs84(pixel, Zoom, TileSize);

        // Assert
        Assert.Equal(0, geo.Latitude, precision: 6);
        Assert.Equal(expectedLongitude, geo.Longitude, precision: 6);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(55.7558, 37.6173)]
    [InlineData(-33.8688, 151.2093)]
    [InlineData(75, -179.5)]
    [InlineData(-75, 179.5)]
    public void Wgs84ToPixels_AndPixelsToWgs84_RoundTripPreservesCoordinates(
        double latitude,
        double longitude
    )
    {
        // Arrange
        var original = new GeoPoint(latitude, longitude, 0);

        // Act
        var pixel = _projection.Wgs84ToPixels(original, Zoom, TileSize);
        var roundTripped = _projection.PixelsToWgs84(pixel, Zoom, TileSize);

        // Assert
        Assert.Equal(original.Latitude, roundTripped.Latitude, precision: 6);
        Assert.Equal(original.Longitude, roundTripped.Longitude, precision: 6);
    }
}
