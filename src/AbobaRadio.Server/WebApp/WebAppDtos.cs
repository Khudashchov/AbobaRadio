using AbobaRadio.Core.Domain;
using AbobaRadio.Station.Listening;

namespace AbobaRadio.Server.WebApp;

// JSON shapes of the Mini App API (D-030). Enums travel as strings.

public sealed record MeDto(
    int Id,
    string Name,
    string? Language,
    bool IsAdmin,
    bool IsOwner,
    Uri StreamLink,
    int MaxIntroLength,
    int MaxUploadMegabytes,
    int MaxVoiceMegabytes,
    int TrackLifetimeDays,
    IReadOnlyList<string> AllowedLinkHosts);

public sealed record IntroDto(IntroKind Kind, IntroPlacement Placement, string? Text, bool HasAudio);

public sealed record TrackDto(
    int Id,
    string Title,
    string? Artist,
    int? DurationMs,
    TrackState State,
    TrackOrigin Origin,
    TrackSource Source,
    string? AddedBy,
    bool Mine,
    bool CanEdit,
    DateTime AddedAt,
    IntroDto? Intro)
{
    public static TrackDto From(Track track, Member viewer) => new(
        track.Id,
        track.Title,
        track.Artist,
        track.DurationMs,
        track.State,
        track.Origin,
        track.Source,
        track.AddedBy?.DisplayName,
        track.AddedById == viewer.Id,
        track.AddedById == viewer.Id || viewer.IsAdmin,
        track.AddedAt,
        track.Intro is { } intro ? new IntroDto(intro.Kind, intro.Placement, intro.Text, intro.FilePath is not null) : null);
}

public sealed record NowPlayingDto(TrackDto Track, DateTime StartedAt, bool WithIntro);

public sealed record SkipDto(int Votes, int Needed, bool Voted);

public sealed record StateDto(NowPlayingDto? Now, SkipDto? Skip, int Listeners, IReadOnlyList<TrackDto> Upcoming, int UpcomingCount);

public sealed record ListenerDto(string Name, long Seconds)
{
    public static ListenerDto From(ListenerStats stats) => new(stats.DisplayName, (long)stats.Total.TotalSeconds);
}

public sealed record StatsDto(IReadOnlyList<ListenerDto> Week, IReadOnlyList<ListenerDto> AllTime);

public sealed record MemberDto(long TelegramId, string Name, string? Username, bool IsAdmin, bool IsOwner);

public sealed record SkipResultDto(string Status, int Votes, int Needed);

public sealed record LinkRequest(string? Url);

public sealed record TextIntroRequest(string? Text, IntroPlacement? Placement);

public sealed record PlacementRequest(IntroPlacement Placement);

public sealed record MoveRequest(int Place);

public sealed record AdminRequest(bool IsAdmin);

/// <summary>Error body: a stable code the page turns into a localized message.</summary>
public sealed record ErrorDto(string Error);
