using AbobaRadio.Core.Configuration;
using AbobaRadio.Core.Domain;
using AbobaRadio.Station.Intros;
using AbobaRadio.Station.Listening;
using AbobaRadio.Station.Members;
using AbobaRadio.Station.Playlist;
using AbobaRadio.Station.Skips;
using AbobaRadio.Station.Tracks;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Server.WebApp;

/// <summary>
/// JSON API of the Telegram Mini App (D-030). Every call carries the signed launch data in
/// <c>Authorization: tma &lt;initData&gt;</c>; the same station services as the bot do the work.
/// </summary>
public static class WebAppEndpoints
{
    public const string AuthScheme = "tma";
    private const int QueueLimit = 100;
    private const long Megabyte = 1024L * 1024L;
    private static readonly object MemberKey = new();

    public static IEndpointRouteBuilder MapWebAppApi(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api")
            .AddEndpointFilter(AuthenticateAsync)
            .DisableAntiforgery();

        api.MapGet("/me", GetMeAsync);
        api.MapGet("/state", GetStateAsync);
        api.MapPost("/skip", SkipAsync);
        api.MapPost("/stream-link", RotateStreamLinkAsync);
        api.MapGet("/stats", GetStatsAsync);

        api.MapGet("/tracks/mine", GetMyTracksAsync);
        api.MapPost("/tracks/file", AddFileAsync);
        api.MapPost("/tracks/link", AddLinkAsync);
        api.MapDelete("/tracks/{id:int}", RemoveTrackAsync);

        api.MapPut("/tracks/{id:int}/intro/text", SetTextIntroAsync);
        api.MapPut("/tracks/{id:int}/intro/voice", SetVoiceIntroAsync);
        api.MapPut("/tracks/{id:int}/intro/placement", SetPlacementAsync);
        api.MapDelete("/tracks/{id:int}/intro", RemoveIntroAsync);

        api.MapPost("/queue/{id:int}/move", MoveAsync);
        api.MapPost("/queue/shuffle", ShuffleAsync);

        api.MapGet("/members", GetMembersAsync);
        api.MapPut("/members/{telegramId:long}/admin", SetAdminAsync);

        return endpoints;
    }

    private static Member CurrentMember(this HttpContext context) => (Member)context.Items[MemberKey]!;

    private static IResult Error(string code, int status) => Results.Json(new ErrorDto(code), statusCode: status);

    private static async ValueTask<object?> AuthenticateAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var header = http.Request.Headers.Authorization.ToString();
        var prefix = AuthScheme + " ";
        var initData = header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? header[prefix.Length..] : null;

        var profile = http.RequestServices.GetRequiredService<InitDataValidator>().Validate(initData);
        if (profile is null)
        {
            return Error("unauthorized", StatusCodes.Status401Unauthorized);
        }

        var members = http.RequestServices.GetRequiredService<MemberService>();
        http.Items[MemberKey] = await members.EnsureAsync(profile, http.RequestAborted);
        return await next(context);
    }

    private static async Task<MeDto> GetMeAsync(
        HttpContext http,
        MemberService members,
        ListeningService listening,
        IntroService intros,
        IOptions<WebAppOptions> webApp,
        IOptions<RadioOptions> radio,
        IOptions<DownloaderOptions> downloader,
        CancellationToken cancellationToken)
    {
        var member = http.CurrentMember();
        var token = await listening.GetOrCreateTokenAsync(member, cancellationToken);
        return new MeDto(
            member.Id,
            member.DisplayName,
            member.LanguageCode,
            member.IsAdmin,
            members.IsOwner(member),
            listening.StreamLink(token),
            intros.MaxTextLength,
            webApp.Value.MaxUploadMegabytes,
            webApp.Value.MaxVoiceMegabytes,
            radio.Value.FriendTrackLifetimeDays,
            downloader.Value.AllowedHosts);
    }

    private static async Task<StateDto> GetStateAsync(
        HttpContext http,
        PlaylistService playlist,
        SkipVoteService skips,
        ListeningService listening,
        CancellationToken cancellationToken)
    {
        var member = http.CurrentMember();
        var play = await playlist.GetCurrentPlayAsync(cancellationToken);
        var upcoming = await playlist.GetUpcomingAsync(QueueLimit, cancellationToken);
        var count = await playlist.CountUpcomingAsync(cancellationToken);
        var listeners = await listening.CountListenersAsync(cancellationToken);

        NowPlayingDto? now = null;
        SkipDto? skip = null;
        if (play is not null)
        {
            now = new NowPlayingDto(TrackDto.From(play.Track, member), play.StartedAt, play.WithIntro);
            var tally = await skips.GetTallyAsync(member, play.Id, cancellationToken);
            skip = new SkipDto(tally.Votes, tally.Needed, tally.Voted);
        }

        return new StateDto(now, skip, listeners, upcoming.Select(t => TrackDto.From(t, member)).ToList(), count);
    }

    private static async Task<IResult> SkipAsync(HttpContext http, SkipVoteService skips, CancellationToken cancellationToken)
    {
        var outcome = await skips.RequestAsync(http.CurrentMember(), cancellationToken);
        var status = outcome.Status switch
        {
            SkipStatus.NothingPlaying => "nothingPlaying",
            SkipStatus.Counted => "counted",
            SkipStatus.AlreadyVoted => "alreadyVoted",
            SkipStatus.SkippedByVote => "skippedByVote",
            _ => "skippedByAdmin",
        };
        return Results.Ok(new SkipResultDto(status, outcome.Votes, outcome.Needed));
    }

    private static async Task<IResult> RotateStreamLinkAsync(HttpContext http, ListeningService listening, CancellationToken cancellationToken)
    {
        var token = await listening.RotateTokenAsync(http.CurrentMember(), cancellationToken);
        return Results.Ok(new { streamLink = listening.StreamLink(token) });
    }

    private static async Task<StatsDto> GetStatsAsync(ListeningService listening, TimeProvider time, CancellationToken cancellationToken)
    {
        var week = await listening.GetStatsAsync(time.GetUtcNow().UtcDateTime.AddDays(-7), cancellationToken);
        var all = await listening.GetStatsAsync(null, cancellationToken);
        return new StatsDto(week.Select(ListenerDto.From).ToList(), all.Select(ListenerDto.From).ToList());
    }

    private static async Task<IReadOnlyList<TrackDto>> GetMyTracksAsync(HttpContext http, TrackService tracks, CancellationToken cancellationToken)
    {
        var member = http.CurrentMember();
        var mine = await tracks.GetActiveByMemberAsync(member, cancellationToken);
        var result = new List<TrackDto>(mine.Count);
        foreach (var track in mine)
        {
            // GetAsync loads the intro and the author for the card.
            if (await tracks.GetAsync(track.Id, cancellationToken) is { } full)
            {
                result.Add(TrackDto.From(full, member));
            }
        }

        return result;
    }

    private static async Task<IResult> AddFileAsync(
        HttpContext http,
        TrackService tracks,
        IOptions<WebAppOptions> webApp,
        CancellationToken cancellationToken)
    {
        var limit = webApp.Value.MaxUploadMegabytes * Megabyte;
        var file = await ReadFileAsync(http, limit + Megabyte, cancellationToken);
        if (file is null)
        {
            return Error("noFile", StatusCodes.Status400BadRequest);
        }

        var (upload, form) = file.Value;
        if (upload.Length > limit)
        {
            return Error("fileTooBig", StatusCodes.Status413PayloadTooLarge);
        }

        var extension = Path.GetExtension(upload.FileName);
        if (!TrackService.AudioExtensions.Contains(extension))
        {
            return Error("notAudio", StatusCodes.Status400BadRequest);
        }

        var (guessedArtist, guessedTitle) = TrackNames.FromFileName(upload.FileName);
        var title = TrackNames.Clean(form["title"]) ?? guessedTitle;
        var artist = TrackNames.Clean(form["artist"]) ?? (TrackNames.Clean(form["title"]) is null ? guessedArtist : null);

        var track = await tracks.AddFileAsync(
            http.CurrentMember(),
            new AudioFileInfo(title, artist, null, null, extension),
            async (target, ct) =>
            {
                await using var source = upload.OpenReadStream();
                await source.CopyToAsync(target, ct);
            },
            cancellationToken);

        return Results.Ok(await TrackResultAsync(tracks, track.Id, http.CurrentMember(), cancellationToken));
    }

    private static async Task<IResult> AddLinkAsync(HttpContext http, LinkRequest request, TrackService tracks, CancellationToken cancellationToken)
    {
        var link = LinkPolicy.FindLink(request.Url);
        var (result, track) = await tracks.AddLinkAsync(http.CurrentMember(), link, cancellationToken);
        return result switch
        {
            AddLinkResult.NotALink => Error("notALink", StatusCodes.Status400BadRequest),
            AddLinkResult.HostNotAllowed => Error("hostNotAllowed", StatusCodes.Status400BadRequest),
            _ => Results.Ok(await TrackResultAsync(tracks, track!.Id, http.CurrentMember(), cancellationToken)),
        };
    }

    private static async Task<IResult> RemoveTrackAsync(int id, HttpContext http, TrackService tracks, CancellationToken cancellationToken)
    {
        var (result, _) = await tracks.RemoveAsync(http.CurrentMember(), id, cancellationToken);
        return result switch
        {
            RemoveTrackResult.NotFound => Error("trackNotFound", StatusCodes.Status404NotFound),
            RemoveTrackResult.NotAllowed => Error("notAllowed", StatusCodes.Status403Forbidden),
            _ => Results.NoContent(),
        };
    }

    private static async Task<IResult> SetTextIntroAsync(
        int id,
        HttpContext http,
        TextIntroRequest request,
        IntroService intros,
        TrackService tracks,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
        {
            return Error("emptyText", StatusCodes.Status400BadRequest);
        }

        var member = http.CurrentMember();
        var result = await intros.SetTextAsync(member, id, request.Text, cancellationToken);
        if ((result is IntroResult.Saved or IntroResult.SavedWithoutSpeech) && request.Placement is { } placement)
        {
            await intros.SetPlacementAsync(member, id, placement, cancellationToken);
        }

        return await IntroResultAsync(result, tracks, id, member, cancellationToken);
    }

    private static async Task<IResult> SetVoiceIntroAsync(
        int id,
        HttpContext http,
        IntroService intros,
        TrackService tracks,
        IOptions<WebAppOptions> webApp,
        CancellationToken cancellationToken)
    {
        var limit = webApp.Value.MaxVoiceMegabytes * Megabyte;
        var file = await ReadFileAsync(http, limit + Megabyte, cancellationToken);
        if (file is null)
        {
            return Error("noFile", StatusCodes.Status400BadRequest);
        }

        var (upload, form) = file.Value;
        if (upload.Length > limit)
        {
            return Error("fileTooBig", StatusCodes.Status413PayloadTooLarge);
        }

        var extension = VoiceExtension(upload);
        if (extension is null)
        {
            return Error("notAudio", StatusCodes.Status400BadRequest);
        }

        var member = http.CurrentMember();
        var result = await intros.SetVoiceFileAsync(
            member,
            id,
            extension,
            async (target, ct) =>
            {
                await using var source = upload.OpenReadStream();
                await source.CopyToAsync(target, ct);
            },
            cancellationToken);

        if (result == IntroResult.Saved && Enum.TryParse<IntroPlacement>(form["placement"], out var placement))
        {
            await intros.SetPlacementAsync(member, id, placement, cancellationToken);
        }

        return await IntroResultAsync(result, tracks, id, member, cancellationToken);
    }

    private static async Task<IResult> SetPlacementAsync(
        int id,
        HttpContext http,
        PlacementRequest request,
        IntroService intros,
        TrackService tracks,
        CancellationToken cancellationToken)
    {
        var member = http.CurrentMember();
        var result = await intros.SetPlacementAsync(member, id, request.Placement, cancellationToken);
        return await IntroResultAsync(result, tracks, id, member, cancellationToken);
    }

    private static async Task<IResult> RemoveIntroAsync(int id, HttpContext http, IntroService intros, TrackService tracks, CancellationToken cancellationToken)
    {
        var member = http.CurrentMember();
        var result = await intros.RemoveAsync(member, id, cancellationToken);
        return await IntroResultAsync(result, tracks, id, member, cancellationToken);
    }

    private static async Task<IResult> MoveAsync(int id, HttpContext http, MoveRequest request, PlaylistService playlist, CancellationToken cancellationToken)
    {
        var result = await playlist.MoveAsync(http.CurrentMember(), id, request.Place, cancellationToken);
        return result switch
        {
            MoveResult.NotAdmin => Error("notAdmin", StatusCodes.Status403Forbidden),
            MoveResult.NotInQueue => Error("notInQueue", StatusCodes.Status404NotFound),
            _ => Results.NoContent(),
        };
    }

    private static async Task<IResult> ShuffleAsync(HttpContext http, PlaylistService playlist, CancellationToken cancellationToken)
    {
        if (!http.CurrentMember().IsAdmin)
        {
            return Error("notAdmin", StatusCodes.Status403Forbidden);
        }

        await playlist.ShuffleAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> GetMembersAsync(HttpContext http, MemberService members, CancellationToken cancellationToken)
    {
        if (!members.IsOwner(http.CurrentMember()))
        {
            return Error("notOwner", StatusCodes.Status403Forbidden);
        }

        var list = await members.ListAsync(cancellationToken);
        return Results.Ok(list.Select(m => new MemberDto(m.TelegramUserId, m.DisplayName, m.Username, m.IsAdmin, members.IsOwner(m))).ToList());
    }

    private static async Task<IResult> SetAdminAsync(long telegramId, HttpContext http, AdminRequest request, MemberService members, CancellationToken cancellationToken)
    {
        var (result, _) = await members.SetAdminAsync(
            http.CurrentMember(),
            telegramId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            request.IsAdmin,
            cancellationToken);
        return result switch
        {
            AdminChangeResult.NotOwner => Error("notOwner", StatusCodes.Status403Forbidden),
            AdminChangeResult.MemberNotFound => Error("memberNotFound", StatusCodes.Status404NotFound),
            AdminChangeResult.CannotChangeOwner => Error("cannotChangeOwner", StatusCodes.Status400BadRequest),
            _ => Results.NoContent(),
        };
    }

    private static async Task<IResult> IntroResultAsync(IntroResult result, TrackService tracks, int trackId, Member member, CancellationToken cancellationToken) =>
        result switch
        {
            IntroResult.TrackNotFound => Error("trackNotFound", StatusCodes.Status404NotFound),
            IntroResult.NotAllowed => Error("notAllowed", StatusCodes.Status403Forbidden),
            IntroResult.TextTooLong => Error("textTooLong", StatusCodes.Status400BadRequest),
            _ => Results.Ok(await TrackResultAsync(tracks, trackId, member, cancellationToken)),
        };

    private static async Task<TrackDto> TrackResultAsync(TrackService tracks, int trackId, Member member, CancellationToken cancellationToken)
    {
        var track = await tracks.GetAsync(trackId, cancellationToken)
            ?? throw new InvalidOperationException($"Track {trackId} vanished.");
        return TrackDto.From(track, member);
    }

    /// <summary>Reads the multipart form with its single <c>file</c> part; null when there is none.</summary>
    private static async Task<(IFormFile File, IFormCollection Form)?> ReadFileAsync(HttpContext http, long maxBytes, CancellationToken cancellationToken)
    {
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
        {
            size.MaxRequestBodySize = maxBytes;
        }

        if (!http.Request.HasFormContentType)
        {
            return null;
        }

        IFormCollection form;
        try
        {
            form = await http.Request.ReadFormAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is BadHttpRequestException or InvalidDataException)
        {
            return null;
        }

        return form.Files.GetFile("file") is { Length: > 0 } file ? (file, form) : null;
    }

    /// <summary>Extension for a voice intro from the file name, or from the content type of a browser recording.</summary>
    private static string? VoiceExtension(IFormFile file)
    {
        var extension = Path.GetExtension(file.FileName);
        if (IntroService.VoiceExtensions.Contains(extension))
        {
            return extension;
        }

        var type = file.ContentType.Split(';')[0].Trim().ToLowerInvariant();
        return type switch
        {
            "audio/webm" or "video/webm" => ".webm",
            "audio/mp4" or "video/mp4" => ".mp4",
            "audio/ogg" => ".ogg",
            "audio/mpeg" => ".mp3",
            "audio/wav" or "audio/x-wav" => ".wav",
            _ => null,
        };
    }
}
