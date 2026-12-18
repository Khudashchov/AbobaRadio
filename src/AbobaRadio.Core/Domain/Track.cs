namespace AbobaRadio.Core.Domain;

/// <summary>A song in the playlist (D-014, D-017).</summary>
public sealed class Track
{
    public int Id { get; set; }

    public TrackSource Source { get; set; }

    public TrackOrigin Origin { get; set; }

    public TrackState State { get; set; }

    public required string Title { get; set; }

    public string? Artist { get; set; }

    public int? DurationMs { get; set; }

    /// <summary>Original link for <see cref="TrackOrigin.Link"/> tracks.</summary>
    public string? SourceUrl { get; set; }

    /// <summary>Telegram file id when the audio was sent to the bot.</summary>
    public string? TelegramFileId { get; set; }

    /// <summary>Audio path relative to the media root; null until the file is ready.</summary>
    public string? FilePath { get; set; }

    /// <summary>Position in the chart at the last refresh, for <see cref="TrackSource.Chart"/>.</summary>
    public int? ChartRank { get; set; }

    /// <summary>Who added the track; null for tracks added outside the bot.</summary>
    public int? AddedById { get; set; }

    public Member? AddedBy { get; set; }

    public DateTime AddedAt { get; set; }

    public DateTime? ArchivedAt { get; set; }

    public DateTime? RemovedAt { get; set; }

    public Intro? Intro { get; set; }

    public PlaylistSlot? Slot { get; set; }
}
