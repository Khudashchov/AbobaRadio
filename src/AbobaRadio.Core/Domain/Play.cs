namespace AbobaRadio.Core.Domain;

/// <summary>One airing of a track: play history and the source of <c>/now</c> (D-021).</summary>
public sealed class Play
{
    public long Id { get; set; }

    public int TrackId { get; set; }

    public Track Track { get; set; } = null!;

    /// <summary>Whether the track's intro was aired with it.</summary>
    public bool WithIntro { get; set; }

    /// <summary>
    /// The slot position the track had when it went on air: the rotation cursor.
    /// The next play is the first slot after it (D-019).
    /// </summary>
    public int? Position { get; set; }

    /// <summary>
    /// When the track went on air; while <see cref="Queued"/> it is when Liquidsoap took it.
    /// </summary>
    public DateTime StartedAt { get; set; }

    /// <summary>
    /// Liquidsoap has taken the track but it is not on air yet: Liquidsoap fetches the next
    /// item while the current one plays and confirms the start later (stage 5).
    /// </summary>
    public bool Queued { get; set; }

    /// <summary>Null while the track is queued or on air.</summary>
    public DateTime? EndedAt { get; set; }

    public PlayEndReason? EndReason { get; set; }

    public List<SkipVote> SkipVotes { get; } = [];
}
