using AbobaRadio.Core.Configuration;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Server;

/// <summary>
/// Makes sure the database folder and the media folders exist before anything touches them.
/// </summary>
public sealed partial class StorageInitializer(
    IOptions<StorageOptions> options,
    ILogger<StorageInitializer> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var storage = options.Value;

        var databaseFolder = Path.GetDirectoryName(Path.GetFullPath(storage.DatabasePath));
        if (!string.IsNullOrEmpty(databaseFolder))
        {
            Directory.CreateDirectory(databaseFolder);
        }

        foreach (var folder in new[] { MediaLayout.BaseFolder, MediaLayout.FriendsFolder, MediaLayout.IntrosFolder })
        {
            Directory.CreateDirectory(Path.Combine(storage.MediaPath, folder));
        }

        LogReady(storage.DatabasePath, storage.MediaPath);

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "Storage ready: database {DatabasePath}, media {MediaPath}")]
    private partial void LogReady(string databasePath, string mediaPath);
}
