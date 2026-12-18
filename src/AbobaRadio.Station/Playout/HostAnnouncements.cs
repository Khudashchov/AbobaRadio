using System.Globalization;
using AbobaRadio.Core.Configuration;
using AbobaRadio.Core.Domain;
using AbobaRadio.Core.Localization;
using AbobaRadio.Data;
using AbobaRadio.Station.Intros;
using AbobaRadio.Station.Media;
using AbobaRadio.Station.Playlist;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Station.Playout;

/// <summary>
/// The host's own lines (D-016, D-027): a track without an intro is announced by the synthesized
/// host. Speech takes time, so lines are rendered ahead for the next few tracks and dropped once
/// the track has aired, so the next round gets a fresh line. Text intros that could not be
/// rendered when they were saved are rendered here too.
/// </summary>
public sealed partial class HostAnnouncements(
    RadioDbContext db,
    PlaylistService playlist,
    IntroService intros,
    MediaStorage media,
    ISpeechSynthesizer speech,
    IOptions<PlayoutOptions> options,
    Random random,
    ILogger<HostAnnouncements> logger)
{
    private const string Prefix = "announce-";

    /// <summary>Relative path of the rendered announcement of <paramref name="trackId"/>.</summary>
    public static string PathFor(int trackId) =>
        MediaStorage.RelativePath(MediaLayout.IntrosFolder, string.Create(CultureInfo.InvariantCulture, $"{Prefix}{trackId}.wav"));

    /// <summary>The line the host says before <paramref name="track"/>.</summary>
    public string LineFor(Track track)
    {
        ArgumentNullException.ThrowIfNull(track);
        var addedBy = track.Source == TrackSource.Friend ? track.AddedBy?.DisplayName : null;
        return HostLines.Announce(track.Title, track.Artist, addedBy, random.Next);
    }

    /// <summary>Renders what the next tracks need and removes lines that are no longer needed.</summary>
    public async Task PrepareAsync(CancellationToken cancellationToken)
    {
        var upcoming = await playlist.GetUpcomingAsync(options.Value.AnnounceAhead, cancellationToken);
        var openTrackIds = await db.Plays
            .Where(p => p.EndedAt == null)
            .Select(p => p.TrackId)
            .ToListAsync(cancellationToken);

        foreach (var track in upcoming)
        {
            if (track.Intro is { Kind: IntroKind.Tts, FilePath: null } textIntro)
            {
                if (await intros.RenderAsync(textIntro, cancellationToken))
                {
                    await db.SaveChangesAsync(cancellationToken);
                }
            }
            else if (track.Intro is null && !File.Exists(media.FullPath(PathFor(track.Id))))
            {
                await RenderAsync(track, cancellationToken);
            }
        }

        var keep = upcoming.Select(t => t.Id).Concat(openTrackIds).ToHashSet();
        CleanUp(keep);
    }

    private async Task RenderAsync(Track track, CancellationToken cancellationToken)
    {
        var relative = PathFor(track.Id);
        var target = media.FullPath(relative);
        var temp = target + ".tmp";
        try
        {
            media.EnsureFolder(MediaLayout.IntrosFolder);
            await using (var file = File.Create(temp))
            {
                await speech.SynthesizeAsync(LineFor(track), file, cancellationToken);
            }

            File.Move(temp, target, overwrite: true);
        }
        catch (SpeechSynthesisException ex)
        {
            LogRenderFailed(ex, track.Id);
            File.Delete(temp);
        }
    }

    private void CleanUp(HashSet<int> keep)
    {
        var folder = media.FullPath(MediaLayout.IntrosFolder);
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(folder, Prefix + "*.wav"))
        {
            var id = Path.GetFileNameWithoutExtension(file)[Prefix.Length..];
            if (!int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var trackId) || !keep.Contains(trackId))
            {
                File.Delete(file);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Host announcement for track {TrackId} failed")]
    private partial void LogRenderFailed(Exception exception, int trackId);
}
