using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AbobaRadio.Station.Tracks;

/// <summary>Archives expired friends' tracks every hour (D-014).</summary>
public sealed partial class ArchiveWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider time,
    ILogger<ArchiveWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var archived = await scope.ServiceProvider.GetRequiredService<TrackService>().ArchiveExpiredAsync(stoppingToken);
                if (archived > 0)
                {
                    LogArchived(archived);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogArchiveFailed(ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Archived {Count} friends' track(s)")]
    private partial void LogArchived(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Archiving failed")]
    private partial void LogArchiveFailed(Exception exception);
}
