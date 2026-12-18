using AbobaRadio.Core.Domain;
using AbobaRadio.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AbobaRadio.Station.Tracks;

/// <summary>
/// Downloads link tracks in the background (D-017). On start it picks up links left
/// pending by a restart.
/// </summary>
public sealed partial class TrackDownloadWorker(
    TrackDownloadChannel queue,
    IServiceScopeFactory scopeFactory,
    ILogger<TrackDownloadWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RequeuePendingAsync(stoppingToken);

        await foreach (var trackId in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var tracks = scope.ServiceProvider.GetRequiredService<TrackService>();
                await tracks.ProcessDownloadAsync(trackId, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogDownloadCrashed(ex, trackId);
            }
        }
    }

    private async Task RequeuePendingAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RadioDbContext>();
        var pending = await db.Tracks
            .Where(t => t.State == TrackState.Pending && t.Origin == TrackOrigin.Link)
            .Select(t => t.Id)
            .ToListAsync(cancellationToken);

        foreach (var id in pending)
        {
            await queue.EnqueueAsync(id, cancellationToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Download of track {TrackId} crashed")]
    private partial void LogDownloadCrashed(Exception exception, int trackId);
}
