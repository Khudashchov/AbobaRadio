using Microsoft.Extensions.Logging;

namespace AbobaRadio.Station.Playlist;

/// <summary>Placeholder until the bot talks to Liquidsoap (stage 5).</summary>
public sealed partial class NullPlayoutControl(ILogger<NullPlayoutControl> logger) : IPlayoutControl
{
    public Task SkipAsync(CancellationToken cancellationToken)
    {
        LogSkip();
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Skip requested; playout control arrives in stage 5")]
    private partial void LogSkip();
}
