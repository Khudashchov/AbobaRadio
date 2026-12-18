using AbobaRadio.Station.Playlist;
using Microsoft.Extensions.Logging;

namespace AbobaRadio.Station.Playout;

/// <summary>Skips through Liquidsoap's HTTP control (<c>POST /skip</c>, D-031).</summary>
public sealed partial class LiquidsoapPlayoutControl(HttpClient http, ILogger<LiquidsoapPlayoutControl> logger) : IPlayoutControl
{
    public async Task SkipAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.PostAsync(new Uri("skip", UriKind.Relative), content: null, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogSkipRefused((int)response.StatusCode);
            }
        }
        catch (HttpRequestException ex)
        {
            // The play has already ended in the database; the stream catches up on the next track.
            LogSkipFailed(ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            LogSkipFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Liquidsoap refused the skip with {StatusCode}")]
    private partial void LogSkipRefused(int statusCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Liquidsoap is unreachable; skip not sent")]
    private partial void LogSkipFailed(Exception exception);
}
