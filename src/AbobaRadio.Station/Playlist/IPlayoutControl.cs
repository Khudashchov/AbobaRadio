namespace AbobaRadio.Station.Playlist;

/// <summary>
/// Commands to the playout engine: <c>LiquidsoapPlayoutControl</c> (D-012, D-031).
/// </summary>
public interface IPlayoutControl
{
    /// <summary>Stops the current track on air so the next one starts.</summary>
    public Task SkipAsync(CancellationToken cancellationToken);
}
