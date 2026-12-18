using AbobaRadio.Station.Listening;
using Microsoft.AspNetCore.WebUtilities;

namespace AbobaRadio.Server;

/// <summary>
/// Icecast listener authentication (URL auth): Icecast posts <c>listener_add</c> and
/// <c>listener_remove</c> here (D-015, D-021). The Icecast side is configured in stage 5.
/// </summary>
public static class IcecastEndpoints
{
    /// <summary>Header Icecast reads to let a listener in.</summary>
    public const string AuthHeader = "icecast-auth-user";

    public static IEndpointRouteBuilder MapIcecastAuth(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/internal/icecast/auth", HandleAsync).DisableAntiforgery();
        return endpoints;
    }

    private static async Task<IResult> HandleAsync(HttpRequest request, ListeningService listening, CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
        {
            return Results.BadRequest();
        }

        var form = await request.ReadFormAsync(cancellationToken);
        var client = form["client"].ToString();
        switch (form["action"].ToString())
        {
            case "listener_add":
                var token = TokenFrom(form["mount"].ToString()) ?? form["pass"].ToString();
                if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(client)
                    || !await listening.ConnectAsync(token, client, cancellationToken))
                {
                    return Results.Text("forbidden", statusCode: StatusCodes.Status403Forbidden);
                }

                request.HttpContext.Response.Headers[AuthHeader] = "1";
                return Results.Ok();

            case "listener_remove":
                if (!string.IsNullOrEmpty(client))
                {
                    await listening.DisconnectAsync(client, cancellationToken);
                }

                return Results.Ok();

            default:
                return Results.Ok();
        }
    }

    /// <summary>Reads <c>token</c> from the query part of the mount, e.g. <c>/stream?token=abc</c>.</summary>
    internal static string? TokenFrom(string mount)
    {
        var query = mount.IndexOf('?', StringComparison.Ordinal);
        if (query < 0)
        {
            return null;
        }

        var values = QueryHelpers.ParseQuery(mount[query..]);
        return values.TryGetValue("token", out var token) && !string.IsNullOrEmpty(token) ? token.ToString() : null;
    }
}
