using AbobaRadio.Station.Playlist;
using AbobaRadio.Station.Playout;

namespace AbobaRadio.Server;

/// <summary>
/// Liquidsoap's side of the air (D-012, D-031), inside the compose network only:
/// <c>GET /internal/playout/next</c> gives the next request as plain text (204 when there is
/// nothing to play), <c>POST /internal/playout/started?play=ID</c> reports that an item went on
/// air and answers <c>skip</c> when that play was skipped meanwhile.
/// </summary>
public static class PlayoutEndpoints
{
    public static IEndpointRouteBuilder MapPlayout(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/internal/playout");
        group.MapGet("/next", NextAsync);
        group.MapPost("/started", StartedAsync).DisableAntiforgery();
        return endpoints;
    }

    private static async Task<IResult> NextAsync(PlayoutService playout, CancellationToken cancellationToken)
    {
        var request = await playout.NextAsync(cancellationToken);
        return request is null ? Results.NoContent() : Results.Text(request, "text/plain; charset=utf-8");
    }

    private static async Task<IResult> StartedAsync(long play, PlayoutService playout, CancellationToken cancellationToken)
    {
        var result = await playout.StartedAsync(play, cancellationToken);
        return Results.Text(result == PlayStartResult.Ended ? "skip" : "ok");
    }
}
