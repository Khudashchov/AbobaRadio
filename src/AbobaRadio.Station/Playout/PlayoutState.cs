namespace AbobaRadio.Station.Playout;

/// <summary>
/// What Liquidsoap gets next when the previous answer was an intro: the track of that play.
/// Kept in memory; after a restart the track is simply not played this round.
/// </summary>
public sealed class PlayoutState
{
    private readonly Lock _lock = new();
    private long? _pendingTrackPlayId;

    public void SetPendingTrack(long playId)
    {
        lock (_lock)
        {
            _pendingTrackPlayId = playId;
        }
    }

    public long? TakePendingTrack()
    {
        lock (_lock)
        {
            var id = _pendingTrackPlayId;
            _pendingTrackPlayId = null;
            return id;
        }
    }
}
