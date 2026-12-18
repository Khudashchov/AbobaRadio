using AbobaRadio.Core.Configuration;
using AbobaRadio.Core.Domain;
using AbobaRadio.Data;
using AbobaRadio.Station.Media;
using AbobaRadio.Station.Playlist;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Station.Tracks;

/// <summary>What is known about an audio file sent to the bot or uploaded in the web app (no Telegram file id there).</summary>
public sealed record AudioFileInfo(string Title, string? Artist, int? DurationSeconds, string? TelegramFileId, string Extension);

public enum AddLinkResult
{
    Queued,
    NotALink,
    HostNotAllowed,
}

public enum RemoveTrackResult
{
    Removed,
    NotFound,
    NotAllowed,
}

/// <summary>Adding, removing and archiving members' tracks (D-014, D-017, D-018).</summary>
public sealed partial class TrackService(
    RadioDbContext db,
    MediaStorage media,
    PlaylistService playlist,
    TrackDownloadChannel downloads,
    IAudioDownloader downloader,
    IAudioProbe probe,
    ITrackEvents events,
    IOptions<DownloaderOptions> downloaderOptions,
    IOptions<RadioOptions> radioOptions,
    TimeProvider time,
    ILogger<TrackService> logger)
{
    /// <summary>Extensions accepted for audio files (Liquidsoap decodes them with ffmpeg).</summary>
    public static readonly IReadOnlySet<string> AudioExtensions =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mp3", ".m4a", ".aac", ".ogg", ".oga", ".opus", ".flac", ".wav" };

    public Task<Track?> GetAsync(int trackId, CancellationToken cancellationToken) =>
        db.Tracks
            .Include(t => t.AddedBy)
            .Include(t => t.Intro)
            .SingleOrDefaultAsync(t => t.Id == trackId, cancellationToken);

    /// <summary>
    /// Adds an audio file: saves it under <c>friends/</c> with <paramref name="writeContent"/>
    /// and puts the track into rotation.
    /// </summary>
    public async Task<Track> AddFileAsync(
        Member member,
        AudioFileInfo file,
        Func<Stream, CancellationToken, Task> writeContent,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(writeContent);

        var track = new Track
        {
            Source = TrackSource.Friend,
            Origin = TrackOrigin.File,
            State = TrackState.Pending,
            Title = Truncate(file.Title, 512),
            Artist = file.Artist is null ? null : Truncate(file.Artist, 512),
            DurationMs = file.DurationSeconds * 1000,
            TelegramFileId = file.TelegramFileId,
            AddedById = member.Id,
            AddedAt = time.GetUtcNow().UtcDateTime,
        };
        db.Tracks.Add(track);
        await db.SaveChangesAsync(cancellationToken);

        var name = $"{track.Id}{file.Extension.ToLowerInvariant()}";
        var relative = MediaStorage.RelativePath(MediaLayout.FriendsFolder, name);
        try
        {
            media.EnsureFolder(MediaLayout.FriendsFolder);
            await using (var stream = File.Create(media.FullPath(relative)))
            {
                await writeContent(stream, cancellationToken);
            }
        }
        catch
        {
            media.Delete(relative);
            track.State = TrackState.Failed;
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }

        // Web uploads come without a duration; the Mini App needs it for the progress bar.
        track.DurationMs ??= (await probe.ProbeAsync(media.FullPath(relative), cancellationToken)).DurationMs;
        track.FilePath = relative;
        track.State = TrackState.Ready;
        await db.SaveChangesAsync(cancellationToken);
        await playlist.InsertAsync(track, cancellationToken);
        return track;
    }

    /// <summary>Accepts a link and queues the download; the member hears back through <see cref="ITrackEvents"/>.</summary>
    public async Task<(AddLinkResult Result, Track? Track)> AddLinkAsync(Member member, Uri? link, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);

        if (link is null)
        {
            return (AddLinkResult.NotALink, null);
        }

        if (!LinkPolicy.IsAllowed(link, downloaderOptions.Value.AllowedHosts))
        {
            return (AddLinkResult.HostNotAllowed, null);
        }

        var track = new Track
        {
            Source = TrackSource.Friend,
            Origin = TrackOrigin.Link,
            State = TrackState.Pending,
            Title = Truncate(link.AbsoluteUri, 512),
            SourceUrl = Truncate(link.AbsoluteUri, 2048),
            AddedById = member.Id,
            AddedAt = time.GetUtcNow().UtcDateTime,
        };
        db.Tracks.Add(track);
        await db.SaveChangesAsync(cancellationToken);
        await downloads.EnqueueAsync(track.Id, cancellationToken);
        return (AddLinkResult.Queued, track);
    }

    /// <summary>Downloads a pending link track; called by <see cref="TrackDownloadWorker"/>.</summary>
    public async Task ProcessDownloadAsync(int trackId, CancellationToken cancellationToken)
    {
        var track = await GetAsync(trackId, cancellationToken);
        if (track is not { State: TrackState.Pending, SourceUrl: not null })
        {
            return;
        }

        var folder = media.EnsureFolder(MediaLayout.FriendsFolder);
        try
        {
            var audio = await downloader.DownloadAsync(new Uri(track.SourceUrl), folder, track.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), cancellationToken);
            var name = Path.GetFileName(audio.FilePath);
            track.FilePath = MediaStorage.RelativePath(MediaLayout.FriendsFolder, name);
            track.Title = Truncate(audio.Title ?? track.Title, 512);
            track.Artist = audio.Artist is null ? null : Truncate(audio.Artist, 512);
            track.DurationMs = audio.DurationSeconds * 1000;
            track.State = TrackState.Ready;
        }
        catch (AudioDownloadException ex)
        {
            LogDownloadFailed(ex, track.Id);
            track.State = TrackState.Failed;
        }

        await db.SaveChangesAsync(cancellationToken);

        if (track.State == TrackState.Ready)
        {
            await playlist.InsertAsync(track, cancellationToken);
            await events.TrackReadyAsync(track, cancellationToken);
        }
        else
        {
            await events.TrackFailedAsync(track, cancellationToken);
        }
    }

    /// <summary>Tracks of a member that are in rotation or still downloading.</summary>
    public async Task<IReadOnlyList<Track>> GetActiveByMemberAsync(Member member, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);

        return await db.Tracks
            .Where(t => t.AddedById == member.Id && (t.State == TrackState.Ready || t.State == TrackState.Pending))
            .OrderByDescending(t => t.AddedAt)
            .ToListAsync(cancellationToken);
    }

    /// <summary>The owner removes their own track, an admin removes any (D-018).</summary>
    public async Task<(RemoveTrackResult Result, Track? Track)> RemoveAsync(Member actor, int trackId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);

        var track = await db.Tracks.SingleOrDefaultAsync(t => t.Id == trackId, cancellationToken);
        if (track is null || track.State == TrackState.Removed)
        {
            return (RemoveTrackResult.NotFound, null);
        }

        if (track.AddedById != actor.Id && !actor.IsAdmin)
        {
            return (RemoveTrackResult.NotAllowed, track);
        }

        track.State = TrackState.Removed;
        track.RemovedAt = time.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(cancellationToken);
        await playlist.RemoveAsync(track.Id, cancellationToken);

        // A file on air stays until the next cleanup; Liquidsoap may still be reading it.
        var onAir = await db.Plays.AnyAsync(p => p.TrackId == track.Id && p.EndedAt == null, cancellationToken);
        if (!onAir)
        {
            media.Delete(track.FilePath);
        }

        return (RemoveTrackResult.Removed, track);
    }

    /// <summary>Moves friends' tracks older than the lifetime to the archive (D-014).</summary>
    public async Task<int> ArchiveExpiredAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var cutoff = now.AddDays(-radioOptions.Value.FriendTrackLifetimeDays);
        var expired = await db.Tracks
            .Where(t => t.Source == TrackSource.Friend && t.State == TrackState.Ready && t.AddedAt < cutoff)
            .ToListAsync(cancellationToken);

        foreach (var track in expired)
        {
            track.State = TrackState.Archived;
            track.ArchivedAt = now;
            await playlist.RemoveAsync(track.Id, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return expired.Count;
    }

    private static string Truncate(string value, int length) => value.Length <= length ? value : value[..length];

    [LoggerMessage(Level = LogLevel.Warning, Message = "Download of track {TrackId} failed")]
    private partial void LogDownloadFailed(Exception exception, int trackId);
}
