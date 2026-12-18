using AbobaRadio.Core.Configuration;
using AbobaRadio.Core.Domain;
using AbobaRadio.Data;
using AbobaRadio.Station.Media;
using AbobaRadio.Station.Tracks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Station.Intros;

public enum IntroResult
{
    Saved,

    /// <summary>Text is saved, but speech failed; it is rendered again before airing (stage 5).</summary>
    SavedWithoutSpeech,

    TrackNotFound,
    NotAllowed,
    TextTooLong,
}

/// <summary>Members' optional intros (D-016): a voice message or text for the host.</summary>
public sealed partial class IntroService(
    RadioDbContext db,
    MediaStorage media,
    ISpeechSynthesizer speech,
    IOptions<TtsOptions> ttsOptions,
    TimeProvider time,
    ILogger<IntroService> logger)
{
    public int MaxTextLength => ttsOptions.Value.MaxTextLength;

    /// <summary>Extensions accepted for recorded or uploaded voice intros (browser recorders give WebM or MP4).</summary>
    public static readonly IReadOnlySet<string> VoiceExtensions =
        new HashSet<string>(TrackService.AudioExtensions.Concat([".webm", ".mp4"]), StringComparer.OrdinalIgnoreCase);

    /// <summary>Saves a Telegram voice message as the intro; <paramref name="writeContent"/> writes the OGG file.</summary>
    public Task<IntroResult> SetVoiceAsync(
        Member actor,
        int trackId,
        string telegramFileId,
        Func<Stream, CancellationToken, Task> writeContent,
        CancellationToken cancellationToken) =>
        SetVoiceCoreAsync(actor, trackId, telegramFileId, ".ogg", writeContent, cancellationToken);

    /// <summary>
    /// Saves a recorded or uploaded voice file from the web app as the intro;
    /// <paramref name="extension"/> must be one of <see cref="VoiceExtensions"/>.
    /// </summary>
    public Task<IntroResult> SetVoiceFileAsync(
        Member actor,
        int trackId,
        string extension,
        Func<Stream, CancellationToken, Task> writeContent,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(extension);
        if (!VoiceExtensions.Contains(extension))
        {
            throw new ArgumentException("Unsupported voice file extension.", nameof(extension));
        }

        return SetVoiceCoreAsync(actor, trackId, null, extension.ToLowerInvariant(), writeContent, cancellationToken);
    }

    private async Task<IntroResult> SetVoiceCoreAsync(
        Member actor,
        int trackId,
        string? telegramFileId,
        string extension,
        Func<Stream, CancellationToken, Task> writeContent,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(writeContent);

        var (result, track) = await LoadEditableAsync(actor, trackId, cancellationToken);
        if (track is null)
        {
            return result;
        }

        // Replace first: it deletes the old file, which may have the same name.
        var intro = Replace(track, IntroKind.Voice);
        var relative = MediaStorage.RelativePath(MediaLayout.IntrosFolder, $"{track.Id}-voice{extension}");
        media.EnsureFolder(MediaLayout.IntrosFolder);
        await using (var file = File.Create(media.FullPath(relative)))
        {
            await writeContent(file, cancellationToken);
        }

        intro.TelegramFileId = telegramFileId;
        intro.FilePath = relative;
        await db.SaveChangesAsync(cancellationToken);
        return IntroResult.Saved;
    }

    /// <summary>Saves text for the host and renders it with the TTS engine.</summary>
    public async Task<IntroResult> SetTextAsync(Member actor, int trackId, string text, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);

        var trimmed = text.Trim();
        if (trimmed.Length > MaxTextLength)
        {
            return IntroResult.TextTooLong;
        }

        var (result, track) = await LoadEditableAsync(actor, trackId, cancellationToken);
        if (track is null)
        {
            return result;
        }

        var intro = Replace(track, IntroKind.Tts);
        intro.Text = trimmed;
        await db.SaveChangesAsync(cancellationToken);

        if (!await RenderAsync(intro, cancellationToken))
        {
            return IntroResult.SavedWithoutSpeech;
        }

        await db.SaveChangesAsync(cancellationToken);
        return IntroResult.Saved;
    }

    /// <summary>Changes where the intro sounds (D-016).</summary>
    public async Task<IntroResult> SetPlacementAsync(Member actor, int trackId, IntroPlacement placement, CancellationToken cancellationToken)
    {
        var (result, track) = await LoadEditableAsync(actor, trackId, cancellationToken);
        if (track is null)
        {
            return result;
        }

        if (track.Intro is null)
        {
            return IntroResult.TrackNotFound;
        }

        track.Intro.Placement = placement;
        await db.SaveChangesAsync(cancellationToken);
        return IntroResult.Saved;
    }

    public async Task<IntroResult> RemoveAsync(Member actor, int trackId, CancellationToken cancellationToken)
    {
        var (result, track) = await LoadEditableAsync(actor, trackId, cancellationToken);
        if (track is null)
        {
            return result;
        }

        if (track.Intro is not null)
        {
            media.Delete(track.Intro.FilePath);
            db.Intros.Remove(track.Intro);
            await db.SaveChangesAsync(cancellationToken);
        }

        return IntroResult.Saved;
    }

    /// <summary>Renders a text intro into <c>intros/{trackId}-host.wav</c>; false when the engine fails.</summary>
    public async Task<bool> RenderAsync(Intro intro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(intro);

        if (intro is not { Kind: IntroKind.Tts, Text: { } text })
        {
            return false;
        }

        var relative = MediaStorage.RelativePath(MediaLayout.IntrosFolder, $"{intro.TrackId}-host.wav");
        var temp = media.FullPath(relative) + ".tmp";
        try
        {
            media.EnsureFolder(MediaLayout.IntrosFolder);
            await using (var file = File.Create(temp))
            {
                await speech.SynthesizeAsync(text, file, cancellationToken);
            }

            File.Move(temp, media.FullPath(relative), overwrite: true);
            intro.FilePath = relative;
            return true;
        }
        catch (SpeechSynthesisException ex)
        {
            LogSynthesisFailed(ex, intro.TrackId);
            File.Delete(temp);
            return false;
        }
    }

    private async Task<(IntroResult Result, Track? Track)> LoadEditableAsync(Member actor, int trackId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);

        var track = await db.Tracks.Include(t => t.Intro).SingleOrDefaultAsync(t => t.Id == trackId, cancellationToken);
        if (track is null || track.State is TrackState.Removed or TrackState.Failed)
        {
            return (IntroResult.TrackNotFound, null);
        }

        if (track.AddedById != actor.Id && !actor.IsAdmin)
        {
            return (IntroResult.NotAllowed, null);
        }

        return (IntroResult.Saved, track);
    }

    /// <summary>Starts a new intro of <paramref name="kind"/>, keeping the placement of the old one.</summary>
    private Intro Replace(Track track, IntroKind kind)
    {
        var placement = IntroPlacement.BeforeTrack;
        if (track.Intro is { } old)
        {
            placement = old.Placement;
            media.Delete(old.FilePath);
            db.Intros.Remove(old);
        }

        var intro = new Intro
        {
            Track = track,
            TrackId = track.Id,
            Kind = kind,
            Placement = placement,
            CreatedAt = time.GetUtcNow().UtcDateTime,
        };
        db.Intros.Add(intro);
        track.Intro = intro;
        return intro;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Speech for the intro of track {TrackId} failed")]
    private partial void LogSynthesisFailed(Exception exception, int trackId);
}
