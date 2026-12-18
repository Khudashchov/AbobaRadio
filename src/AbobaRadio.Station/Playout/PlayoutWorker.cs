using AbobaRadio.Station.Tracks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Station.Playout;

/// <summary>
/// Keeps the air fed (D-031): scans the base library at start and then every
/// <see cref="PlayoutOptions.BaseScanMinutes"/>, and renders host lines for the next tracks
/// every few seconds.
/// </summary>
public sealed partial class PlayoutWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<PlayoutOptions> options,
    TimeProvider time,
    ILogger<PlayoutWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var scanEvery = TimeSpan.FromMinutes(options.Value.BaseScanMinutes);
        var nextScan = DateTimeOffset.MinValue;
        using var timer = new PeriodicTimer(Tick, time);
        do
        {
            if (time.GetUtcNow() >= nextScan)
            {
                await ScanAsync(stoppingToken);
                nextScan = time.GetUtcNow() + scanEvery;
            }

            await AnnounceAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ScanAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var changes = await scope.ServiceProvider.GetRequiredService<BaseLibrary>().SyncAsync(cancellationToken);
            if (changes.Added > 0 || changes.Removed > 0)
            {
                LogScanned(changes.Added, changes.Removed);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogScanFailed(ex);
        }
    }

    private async Task AnnounceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<HostAnnouncements>().PrepareAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogAnnounceFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Base library: {Added} added, {Removed} removed")]
    private partial void LogScanned(int added, int removed);

    [LoggerMessage(Level = LogLevel.Error, Message = "Base library scan failed")]
    private partial void LogScanFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Preparing host lines failed")]
    private partial void LogAnnounceFailed(Exception exception);
}
