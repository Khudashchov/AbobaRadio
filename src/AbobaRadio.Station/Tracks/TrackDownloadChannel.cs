using System.Threading.Channels;

namespace AbobaRadio.Station.Tracks;

/// <summary>Ids of link tracks waiting for yt-dlp, processed one at a time by <see cref="TrackDownloadWorker"/>.</summary>
public sealed class TrackDownloadChannel
{
    private readonly Channel<int> _channel = Channel.CreateUnbounded<int>(new UnboundedChannelOptions { SingleReader = true });

    public ValueTask EnqueueAsync(int trackId, CancellationToken cancellationToken) =>
        _channel.Writer.WriteAsync(trackId, cancellationToken);

    public IAsyncEnumerable<int> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
