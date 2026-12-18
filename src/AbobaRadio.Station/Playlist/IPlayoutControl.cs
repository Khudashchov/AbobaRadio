namespace AbobaRadio.Station.Playlist;

/// <summary>
/// Commands to the playout engine. Liquidsoap implements it in stage 5 (D-012);
/// until then <see cref="NullPlayoutControl"/> only logs.
/// </summary>
public interface IPlayoutControl
{
    /// <summary>Stops the current track on air so the next one starts.</summary>
    public Task SkipAsync(CancellationToken cancellationToken);
}
