namespace AbobaRadio.Core.Domain;

/// <summary>Optional host-style introduction of a track (D-016); at most one per track.</summary>
public sealed class Intro
{
    public int Id { get; set; }

    public int TrackId { get; set; }

    public Track Track { get; set; } = null!;

    public IntroKind Kind { get; set; }

    public IntroPlacement Placement { get; set; } = IntroPlacement.BeforeTrack;

    /// <summary>Text for the synthesized host; set for <see cref="IntroKind.Tts"/>.</summary>
    public string? Text { get; set; }

    /// <summary>Telegram file id of the voice message; set for <see cref="IntroKind.Voice"/>.</summary>
    public string? TelegramFileId { get; set; }

    /// <summary>Audio path relative to the media root (voice file or rendered speech).</summary>
    public string? FilePath { get; set; }

    public DateTime CreatedAt { get; set; }
}
