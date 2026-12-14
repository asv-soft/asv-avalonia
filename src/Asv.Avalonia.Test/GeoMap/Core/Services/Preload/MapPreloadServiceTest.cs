using System.Collections.Concurrent;
using System.Threading.Channels;
using Asv.Avalonia.GeoMap;
using Asv.Common;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Asv.Avalonia.Test;

public class MapPreloadServiceTest
{
    [Fact]
    public void CountTiles_WholeWorld_MatchesEnumeratedProviderLevelsWithoutProjection()
    {
        // Arrange
        var first = new PreloadTestProvider("first", 2, 5);
        var second = new PreloadTestProvider("second", 0, 2);
        var request = Request(first, new PreloadTestProvider("FIRST"), second) with
        {
            RadiusKm = 20_015.2,
            MinZoom = 1,
            MaxZoom = 3,
        };
        var service = new MapPreloadService(new FailingCache());
        var cancellation = TestContext.Current.CancellationToken;

        // Act
        var count = service.CountTiles(request, cancellation);

        // Assert
        Assert.False(first.ProjectionRequested);
        Assert.False(second.ProjectionRequested);
        Assert.Equal(100, count);
        Assert.Equal(
            MapPreloadTilePlanner.EnumerateTiles(request, cancellation).LongCount(),
            count
        );
    }

    [Fact]
    public void CountTiles_CanceledWholeWorldRequest_ObservesCancellation()
    {
        // Arrange
        var request = Request(new PreloadTestProvider("world")) with
        {
            RadiusKm = 20_015.2,
        };
        var service = new MapPreloadService(new FailingCache());
        var cancellation = new CancellationToken(canceled: true);

        // Act
        var error = Record.Exception(() => service.CountTiles(request, cancellation));

        // Assert
        Assert.IsType<OperationCanceledException>(error);
    }

    [AvaloniaFact]
    public async Task Download_TilesAlreadyCached_SkipsCachedTilesAndCountsDurableWrites()
    {
        // Arrange
        using var cache = new PreloadCacheFixture();
        var first = Provider("first");
        var second = Provider("second");
        var cachedKey = new TileKey(2, 1, 2, first);
        using (var tile = await CreateTile(cachedKey))
        {
            await cache.Cache.SaveAsync(tile, TestContext.Current.CancellationToken);
        }
        var request = Request(first, second) with { MinZoom = 2, MaxZoom = 3 };
        var service = new MapPreloadService(cache.Cache);
        var reports = new List<MapPreloadProgress>();

        // Act
        var result = await service.DownloadAsync(
            request,
            new InlineProgress(reports.Add),
            TestContext.Current.CancellationToken
        );
        var totalTiles = service.CountTiles(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(4, totalTiles);
        Assert.Equal(4, result.TotalTiles);
        Assert.Equal(4, result.ProcessedTiles);
        Assert.Equal(1, result.CachedTiles);
        Assert.Equal(3, result.DownloadedTiles);
        Assert.Equal(0, result.FailedTiles);
        Assert.Equal(3 * PreloadTestProvider.TileBytes.Length, result.DownloadedBytes);
        Assert.Equal(3, first.Requests.Count + second.Requests.Count);
        Assert.Equal(
            4,
            Directory.GetFiles(cache.Path, "*.png", SearchOption.AllDirectories).Length
        );
        Assert.Equal(result, reports[^1]);
        Assert.All(
            reports,
            report =>
                Assert.Equal(
                    report.ProcessedTiles,
                    report.CachedTiles + report.DownloadedTiles + report.FailedTiles
                )
        );
    }

    [AvaloniaFact]
    public async Task Download_CancelledAfterTileReturned_PersistsTileAndSkipsItOnResume()
    {
        // Arrange
        using var cache = new PreloadCacheFixture();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken
        );
        var provider = Provider("resume");
        provider.Download = async (key, _) =>
        {
            var tile = await CreateTile(key);
            cancel.Cancel();
            return tile;
        };
        var request = Request(provider) with { MinZoom = 3, MaxZoom = 3, Concurrency = 1 };
        var reports = new List<MapPreloadProgress>();
        var service = new MapPreloadService(cache.Cache);

        // Act
        var error = await Record.ExceptionAsync(() =>
            service.DownloadAsync(request, new InlineProgress(reports.Add), cancel.Token)
        );
        var savedTiles = await Task.WhenAll(
            Directory
                .GetFiles(cache.Path, "*.png", SearchOption.AllDirectories)
                .Select(path => File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken))
        );
        var progressAfterCancellation = reports[^1];
        await cache.Cache.DisposeAsync();
        using var reopened = cache.CreateCache();
        var resumed = await new MapPreloadService(reopened).DownloadAsync(
            request,
            cancellationToken: TestContext.Current.CancellationToken
        );

        // Assert
        Assert.IsAssignableFrom<OperationCanceledException>(error);
        Assert.Equal(PreloadTestProvider.TileBytes, Assert.Single(savedTiles));
        Assert.Equal(1, progressAfterCancellation.DownloadedTiles);
        Assert.Equal(
            PreloadTestProvider.TileBytes.Length,
            progressAfterCancellation.DownloadedBytes
        );
        Assert.Equal(1, resumed.CachedTiles);
        Assert.Equal(0, resumed.DownloadedTiles);
        Assert.Single(provider.Requests);
    }

    [Fact]
    public async Task Download_ProviderReturnsNullOrThrows_CountsFailedTiles()
    {
        // Arrange
        using var cache = new PreloadCacheFixture();
        var provider = Provider("failure");
        provider.Download = (key, _) =>
            key.Zoom == 2
                ? Task.FromResult<Tile?>(null)
                : Task.FromException<Tile?>(new IOException("Download failed."));

        var service = new MapPreloadService(cache.Cache);
        var request = Request(provider) with { MinZoom = 2, MaxZoom = 3 };

        // Act
        var result = await service.DownloadAsync(
            request,
            cancellationToken: TestContext.Current.CancellationToken
        );

        // Assert
        Assert.Equal(2, result.ProcessedTiles);
        Assert.Equal(2, result.FailedTiles);
        Assert.Equal(0, result.DownloadedTiles);
        Assert.Equal(0, result.DownloadedBytes);
        Assert.Empty(Directory.GetFiles(cache.Path, "*.png", SearchOption.AllDirectories));
    }

    [AvaloniaFact]
    public async Task Download_PersistenceFails_DoesNotCountTileAsDownloaded()
    {
        // Arrange
        var provider = Provider("disk-failure");
        var service = new MapPreloadService(new FailingCache());
        var request = Request(provider);

        // Act
        var result = await service.DownloadAsync(
            request,
            cancellationToken: TestContext.Current.CancellationToken
        );

        // Assert
        Assert.Equal(1, result.FailedTiles);
        Assert.Equal(0, result.DownloadedTiles);
        Assert.Equal(0, result.DownloadedBytes);
    }

    [AvaloniaFact]
    public async Task Download_MultipleProviders_SharesConcurrencyLimitAcrossProviders()
    {
        // Arrange
        using var cache = new PreloadCacheFixture();
        var first = Provider("one");
        var second = Provider("two");
        var active = 0;
        var maximum = 0;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<Tile?> Download(TileKey key, CancellationToken ct)
        {
            var current = Interlocked.Increment(ref active);
            int observed;
            do
            {
                observed = Volatile.Read(ref maximum);
            } while (
                current > observed
                && Interlocked.CompareExchange(ref maximum, current, observed) != observed
            );
            try
            {
                if (current == 2)
                {
                    entered.TrySetResult();
                }
                await release.Task.WaitAsync(ct);
                return await CreateTile(key);
            }
            finally
            {
                Interlocked.Decrement(ref active);
            }
        }
        first.Download = Download;
        second.Download = Download;

        var service = new MapPreloadService(cache.Cache);
        var request = Request(first, second) with { MinZoom = 1, MaxZoom = 3, Concurrency = 2 };

        // Act
        var download = service.DownloadAsync(
            request,
            cancellationToken: TestContext.Current.CancellationToken
        );
        int activeBeforeRelease;
        MapPreloadProgress result;
        try
        {
            await Task.WhenAny(entered.Task, download)
                .WaitAsync(TestContext.Current.CancellationToken);
            activeBeforeRelease = Volatile.Read(ref active);
        }
        finally
        {
            release.TrySetResult();
            result = await download;
        }

        // Assert
        Assert.Equal(2, activeBeforeRelease);
        Assert.Equal(6, result.DownloadedTiles);
        Assert.Equal(2, maximum);
        Assert.Equal(0, active);
    }

    [AvaloniaFact]
    public async Task Download_MultipleWorkers_SharesRequestDelayForEachProvider()
    {
        // Arrange
        using var cache = new PreloadCacheFixture();
        var provider = Provider("paced");
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken
        );
        var time = new TimerTrackingTimeProvider();
        var starts = Channel.CreateUnbounded<long>();
        var requestCount = 0;
        provider.Download = async (key, _) =>
        {
            Interlocked.Increment(ref requestCount);
            starts.Writer.TryWrite(time.GetTimestamp());
            return await CreateTile(key);
        };

        var service = new MapPreloadService(cache.Cache, time);
        var request = Request(provider) with
        {
            MinZoom = 1,
            MaxZoom = 5,
            Concurrency = 3,
            RequestDelay = TimeSpan.FromMilliseconds(45),
        };
        var times = new List<long>();
        var countsBeforeDeadline = new List<int>();
        var timerDelays = new List<TimeSpan>();

        // Act
        var download = service.DownloadAsync(request, cancellationToken: cancel.Token);
        MapPreloadProgress? result = null;
        try
        {
            times.Add(await ReadSignal(starts.Reader));
            for (var i = 1; i < 5; i++)
            {
                timerDelays.Add(await ReadSignal(time.TimerCreated.Reader));
                if (timerDelays[^1] != request.RequestDelay)
                {
                    break;
                }
                time.Advance(TimeSpan.FromMilliseconds(44));
                countsBeforeDeadline.Add(Volatile.Read(ref requestCount));
                time.Advance(TimeSpan.FromMilliseconds(1));
                times.Add(await ReadSignal(starts.Reader));
            }
            if (times.Count == 5)
            {
                result = await download;
            }
        }
        finally
        {
            cancel.Cancel();
            try
            {
                await download;
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        }

        // Assert
        Assert.All(timerDelays, delay => Assert.Equal(request.RequestDelay, delay));
        Assert.NotNull(result);
        Assert.Equal(5, result.DownloadedTiles);
        Assert.Equal(5, requestCount);
        Assert.Equal(new[] { 1, 2, 3, 4 }, countsBeforeDeadline);
        Assert.Equal(4, timerDelays.Count);
        for (var i = 1; i < times.Count; i++)
        {
            Assert.Equal(request.RequestDelay, time.GetElapsedTime(times[i - 1], times[i]));
        }
        async Task<T> ReadSignal<T>(ChannelReader<T> reader)
        {
            var available = reader.WaitToReadAsync(cancel.Token).AsTask();
            await Task.WhenAny(available, download);
            // Inspect the channel even if its asynchronous notification has not completed yet.
            if (reader.TryRead(out var signal))
            {
                return signal;
            }
            await download;
            throw new InvalidOperationException("Download completed before the expected signal.");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Constructor_OptionalTimeProvider_ResolvesFromServices(bool registerTimeProvider)
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddSingleton<IPersistentTileCache>(new FailingCache());
        services.AddSingleton<IMapPreloadService, MapPreloadService>();
        if (registerTimeProvider)
        {
            services.AddSingleton<TimeProvider>(new FakeTimeProvider());
        }
        using var provider = services.BuildServiceProvider();

        // Act
        var service = provider.GetRequiredService<IMapPreloadService>();

        // Assert
        Assert.IsType<MapPreloadService>(service);
    }

    [AvaloniaFact]
    public async Task Download_CancelledDuringProviderDelay_StartsNoFurtherRequests()
    {
        // Arrange
        using var cache = new PreloadCacheFixture();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken
        );
        var provider = Provider("cancel-delay");
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        provider.Download = async (key, _) =>
        {
            started.TrySetResult();
            return await CreateTile(key);
        };
        var service = new MapPreloadService(cache.Cache);
        var request = Request(provider) with
        {
            MinZoom = 1,
            MaxZoom = 5,
            RequestDelay = TimeSpan.FromSeconds(30),
            Concurrency = 3,
        };
        OperationCanceledException? cancellation = null;

        // Act
        var download = service.DownloadAsync(request, cancellationToken: cancel.Token);
        try
        {
            await Task.WhenAny(started.Task, download)
                .WaitAsync(TestContext.Current.CancellationToken);
        }
        finally
        {
            cancel.Cancel();
            try
            {
                // Observe the download before disposing the cache, even after test cancellation.
                await download;
            }
            catch (OperationCanceledException error) when (cancel.IsCancellationRequested)
            {
                cancellation = error;
            }
        }

        // Assert
        Assert.NotNull(cancellation);
        Assert.Single(provider.Requests);
        Assert.Single(Directory.GetFiles(cache.Path, "*.png", SearchOption.AllDirectories));
    }

    private PreloadTestProvider Provider(string id)
    {
        var provider = new PreloadTestProvider(id);
        provider.Download = async (key, _) => await CreateTile(key);
        return provider;
    }

    private static Task<Tile> CreateTile(TileKey key) =>
        Dispatcher.UIThread.InvokeAsync(() => PreloadTestProvider.CreateTile(key)).GetTask();

    private static MapPreloadRequest Request(params ITileProvider[] providers) =>
        new()
        {
            Center = new GeoPoint(10, 10, 0),
            RadiusKm = 0.001,
            MinZoom = 3,
            MaxZoom = 3,
            Providers = providers,
            RequestDelay = TimeSpan.Zero,
            Concurrency = 2,
        };

    private sealed class InlineProgress(Action<MapPreloadProgress> report)
        : IProgress<MapPreloadProgress>
    {
        public void Report(MapPreloadProgress value) => report(value);
    }

    private sealed class FailingCache : IPersistentTileCache
    {
        public bool Contains(TileKey key) => false;

        public ValueTask SaveAsync(Tile tile, CancellationToken cancellationToken = default) =>
            ValueTask.FromException(new IOException("Disk is full."));
    }

    private sealed class TimerTrackingTimeProvider : FakeTimeProvider
    {
        public Channel<TimeSpan> TimerCreated { get; } = Channel.CreateUnbounded<TimeSpan>();

        public override ITimer CreateTimer(
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period
        )
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            TimerCreated.Writer.TryWrite(dueTime);
            return timer;
        }
    }
}

internal sealed class PreloadTestProvider(string id, int minZoom = 0, int maxZoom = 19)
    : ITileProvider
{
    public static readonly byte[] TileBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="
    );
    public TileProviderInfo Info { get; } =
        new()
        {
            Id = id,
            NameCallback = () => id,
            Group = TileProviderGroup.Other,
            MinZoom = minZoom,
            MaxZoom = maxZoom,
        };
    public bool ProjectionRequested { get; private set; }
    public IMapProjection Projection
    {
        get
        {
            ProjectionRequested = true;
            return WebMercatorProjection.Instance;
        }
    }

    public int TileSize => 256;
    public ConcurrentQueue<TileKey> Requests { get; } = new();
    public Func<TileKey, CancellationToken, Task<Tile?>> Download { get; set; } =
        (_, _) => Task.FromResult<Tile?>(null);

    public Task<Tile?> DownloadAsync(TileKey key, CancellationToken ct)
    {
        Requests.Enqueue(key);
        return Download(key, ct);
    }

    public static Tile CreateTile(TileKey key) =>
        Tile.Create(key, new MemoryStream(TileBytes), TileBytes.Length);
}
