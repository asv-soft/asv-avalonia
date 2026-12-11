using Microsoft.Extensions.Logging;

namespace Asv.Avalonia.GeoMap;

public abstract class ProtectedHttpTileProvider(
    IHttpClientFactory httpClientFactory,
    ILogger logger,
    TimeProvider timeProvider
) : HttpTileProvider(httpClientFactory, logger, timeProvider), IProtectedTileProvider
{
    private string? _apiKey;

    public string? ApiKey
    {
        get
        {
            using (StateLock.EnterScope())
            {
                return _apiKey;
            }
        }
        set
        {
            using (StateLock.EnterScope())
            {
                if (_apiKey == value)
                {
                    return;
                }

                _apiKey = value;
                ResetErrorState();
            }
        }
    }

    public override Task<Tile?> DownloadAsync(TileKey key, CancellationToken ct)
    {
        if (ct.IsCancellationRequested)
        {
            return Task.FromCanceled<Tile?>(ct);
        }

        using (StateLock.EnterScope())
        {
            if (string.IsNullOrWhiteSpace(_apiKey))
            {
                return TrySuspendUnauthorized("API key is not configured.", out var error)
                    ? Task.FromException<Tile?>(error)
                    : Task.FromResult<Tile?>(null);
            }
        }

        return base.DownloadAsync(key, ct);
    }
}
