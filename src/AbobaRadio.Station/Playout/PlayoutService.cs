using System.Globalization;
using AbobaRadio.Core.Domain;
using AbobaRadio.Data;
using AbobaRadio.Station.Media;
using AbobaRadio.Station.Playlist;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Station.Playout;

/// <summary>
/// Answers Liquidsoap (D-012, D-031). Liquidsoap asks for the next item while the current one
/// plays and reports when an item actually starts; only then the play is on air.
/// <list type="bullet">
/// <item>Intro before the track: the intro goes first, the track is the next answer.</item>
/// <item>Intro over the start: the track carries the intro path, Liquidsoap mixes it in with the music ducked.</item>
/// <item>No intro: the host's announcement, if it is rendered, plays before the track.</item>
/// </list>
/// </summary>
public sealed partial class PlayoutService(
    RadioDbContext db,
    PlaylistService playlist,
    PlayoutState state,
    MediaStorage media,
    IOptions<PlayoutOptions> options,
    ILogger<PlayoutService> logger)
{
    private const int MaxAttempts = 5;

    /// <summary>The next Liquidsoap request, or null when there is nothing to play.</summary>
    public async Task<string?> NextAsync(CancellationToken cancellationToken)
    {
        if (state.TakePendingTrack() is { } pendingId)
        {
            var pending = await LoadPlayAsync(pendingId, cancellationToken);
            if (pending is { EndedAt: null } && ExistingFile(pending.Track.FilePath) is { } file)
            {
                return TrackRequest(pending, file, overIntro: null);
            }
        }

        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var play = await playlist.QueueNextAsync(cancellationToken);
            if (play is null)
            {
                return null;
            }

            var file = ExistingFile(play.Track.FilePath);
            if (file is null)
            {
                LogMissingFile(play.TrackId);
                await playlist.EndAsync(play.Id, PlayEndReason.Failed, cancellationToken);
                continue;
            }

            var (introFile, placement) = IntroFor(play.Track);
            if (introFile is null)
            {
                return TrackRequest(play, file, overIntro: null);
            }

            if (placement == IntroPlacement.OverTrackStart)
            {
                return TrackRequest(play, file, introFile);
            }

            state.SetPendingTrack(play.Id);
            return Request(play, introFile, LiquidsoapRequest.KindIntro, overIntro: null);
        }

        return null;
    }

    /// <summary>Liquidsoap started an item of <paramref name="playId"/>.</summary>
    public Task<PlayStartResult> StartedAsync(long playId, CancellationToken cancellationToken) =>
        playlist.StartAsync(playId, cancellationToken);

    private (string? File, IntroPlacement Placement) IntroFor(Track track)
    {
        if (track.Intro is { } intro)
        {
            // An intro whose audio is not ready yet (text not rendered) is left out this time.
            return (ExistingFile(intro.FilePath), intro.Placement);
        }

        return (ExistingFile(HostAnnouncements.PathFor(track.Id)), IntroPlacement.BeforeTrack);
    }

    private Task<Play?> LoadPlayAsync(long playId, CancellationToken cancellationToken) =>
        db.Plays
            .Include(p => p.Track)
            .SingleOrDefaultAsync(p => p.Id == playId, cancellationToken);

    /// <summary>Liquidsoap's path of <paramref name="relativePath"/>, or null when the file is missing.</summary>
    private string? ExistingFile(string? relativePath)
    {
        if (relativePath is null || !File.Exists(media.FullPath(relativePath)))
        {
            return null;
        }

        return options.Value.MediaRoot.TrimEnd('/') + "/" + relativePath;
    }

    private static string TrackRequest(Play play, string file, string? overIntro) =>
        Request(play, file, LiquidsoapRequest.KindTrack, overIntro);

    private static string Request(Play play, string file, string kind, string? overIntro) =>
        LiquidsoapRequest.Annotate(file,
        [
            new("kind", kind),
            new("play_id", play.Id.ToString(CultureInfo.InvariantCulture)),
            new("title", play.Track.Title),
            new("artist", play.Track.Artist),
            new("over_intro", overIntro),
        ]);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Audio file of track {TrackId} is missing; skipping it")]
    private partial void LogMissingFile(int trackId);
}
