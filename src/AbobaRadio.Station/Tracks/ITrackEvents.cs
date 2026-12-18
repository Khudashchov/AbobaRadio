using AbobaRadio.Core.Domain;

namespace AbobaRadio.Station.Tracks;

/// <summary>
/// Tells the member how a background download ended. The Telegram layer implements it;
/// <see cref="Track.AddedBy"/> is loaded.
/// </summary>
public interface ITrackEvents
{
    public Task TrackReadyAsync(Track track, CancellationToken cancellationToken);

    public Task TrackFailedAsync(Track track, CancellationToken cancellationToken);
}
