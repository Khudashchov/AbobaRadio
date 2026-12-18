using AbobaRadio.Core.Configuration;
using AbobaRadio.Core.Domain;
using AbobaRadio.Data;
using AbobaRadio.Station.Media;
using AbobaRadio.Station.Playlist;
using Microsoft.EntityFrameworkCore;

namespace AbobaRadio.Station.Tracks;

/// <summary>Changes made by one scan of the base library.</summary>
public sealed record BaseLibraryChanges(int Added, int Removed);

/// <summary>
/// The author's base library (D-014): audio files put into <c>/media/base</c> by hand.
/// A scan adds new files to the rotation and takes out the ones that disappeared (D-031).
/// </summary>
public sealed class BaseLibrary(
    RadioDbContext db,
    MediaStorage media,
    PlaylistService playlist,
    IAudioProbe probe,
    TimeProvider time)
{
    public async Task<BaseLibraryChanges> SyncAsync(CancellationToken cancellationToken)
    {
        var folder = media.EnsureFolder(MediaLayout.BaseFolder);
        var files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Where(f => TrackService.AudioExtensions.Contains(Path.GetExtension(f)))
            .ToDictionary(
                f => MediaStorage.RelativePath(MediaLayout.BaseFolder, Path.GetRelativePath(folder, f).Replace('\\', '/')),
                StringComparer.Ordinal);

        var known = await db.Tracks
            .Where(t => t.Source == TrackSource.Base && t.FilePath != null)
            .ToListAsync(cancellationToken);
        var byPath = known.ToDictionary(t => t.FilePath!, StringComparer.Ordinal);
        var now = time.GetUtcNow().UtcDateTime;
        int added = 0, removed = 0;

        foreach (var track in known.Where(t => t.State == TrackState.Ready && !files.ContainsKey(t.FilePath!)))
        {
            track.State = TrackState.Removed;
            track.RemovedAt = now;
            await playlist.RemoveAsync(track.Id, cancellationToken);
            removed++;
        }

        await db.SaveChangesAsync(cancellationToken);

        foreach (var (relative, fullPath) in files.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            if (byPath.TryGetValue(relative, out var existing))
            {
                if (existing.State != TrackState.Removed)
                {
                    continue;
                }

                // The file came back.
                existing.State = TrackState.Ready;
                existing.RemovedAt = null;
                await db.SaveChangesAsync(cancellationToken);
                await playlist.InsertAsync(existing, cancellationToken);
                added++;
                continue;
            }

            var tags = await probe.ProbeAsync(fullPath, cancellationToken);
            var (artist, title) = TrackFileNames.Parse(fullPath);
            var track = new Track
            {
                Source = TrackSource.Base,
                Origin = TrackOrigin.File,
                State = TrackState.Ready,
                Title = TrackFileNames.Clip(tags.Title ?? title),
                Artist = tags.Title is not null ? Clip(tags.Artist) : artist,
                DurationMs = tags.DurationMs,
                FilePath = relative,
                AddedAt = now,
            };
            db.Tracks.Add(track);
            await db.SaveChangesAsync(cancellationToken);
            await playlist.InsertAsync(track, cancellationToken);
            added++;
        }

        return new BaseLibraryChanges(added, removed);
    }

    private static string? Clip(string? value) => value is null ? null : TrackFileNames.Clip(value);
}
