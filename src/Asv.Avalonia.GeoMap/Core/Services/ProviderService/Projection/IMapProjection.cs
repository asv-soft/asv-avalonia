using Asv.Common;
using Avalonia;

namespace Asv.Avalonia.GeoMap;

public interface IMapProjection
{
    double MaxLatitude => 90.0;
    Common.GeoPoint PixelsToWgs84(Point pixel, int zoom, int tileSize);
    Point Wgs84ToPixels(Common.GeoPoint wgs, int zoom, int tileSize);
}

public abstract class BaseMapProjection : IMapProjection
{
    public virtual double MaxLatitude => 90.0;
    public abstract Common.GeoPoint PixelsToWgs84(Point pixel, int zoom, int tileSize);
    public abstract Point Wgs84ToPixels(Common.GeoPoint wgs, int zoom, int tileSize);
}

public class WebMercatorProjection : BaseMapProjection
{
    public const double LatitudeLimit = 85.05112877980659;

    public static IMapProjection Instance { get; } = new WebMercatorProjection();

    private WebMercatorProjection() { }

    public override double MaxLatitude => LatitudeLimit;

    public override Common.GeoPoint PixelsToWgs84(Point pixel, int zoom, int tileSize)
    {
        var globalPx = pixel.X;
        var globalPy = pixel.Y;
        var mapSize = (double)tileSize * (1 << zoom); // 256 * 2^Zoom

        if (globalPx < 0)
        {
            globalPx += mapSize;
        }

        if (globalPx >= mapSize)
        {
            globalPx -= mapSize;
        }

        globalPy = Math.Clamp(globalPy, 0.0, mapSize);

        var lon = (globalPx / mapSize * 360.0) - 180.0;
        var latRad = Math.PI * (1 - (2 * globalPy / mapSize));
        var lat = Math.Atan(Math.Sinh(latRad)) * 180.0 / Math.PI;

        return new Common.GeoPoint(lat, lon, 0);
    }

    public override Point Wgs84ToPixels(Common.GeoPoint wgs, int zoom, int tileSize)
    {
        if (!double.IsFinite(wgs.Latitude) || !double.IsFinite(wgs.Longitude))
        {
            return new Point(double.NaN, double.NaN);
        }

        var mapSize = tileSize * Math.Pow(2, zoom);

        var clampedLat = Math.Clamp(wgs.Latitude, -LatitudeLimit, LatitudeLimit);
        var x = (wgs.Longitude + 180.0) / 360.0 * mapSize;
        var sinLat = Math.Sin(clampedLat * Math.PI / 180.0);
        var y = (0.5 - (Math.Log((1 + sinLat) / (1 - sinLat)) / (4 * Math.PI))) * mapSize;

        return new Point(x, Math.Clamp(y, 0.0, mapSize));
    }
}
