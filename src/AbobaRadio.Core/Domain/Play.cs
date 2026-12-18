namespace AbobaRadio.Core.Domain;

/// <summary>One airing of a track: play history and the source of <c>/now</c> (D-021).</summary>
public sealed class Play
{
    public long Id { get; set; }

    public int TrackId { get; set; }

    public Track Track { get; set; } = null!;

    /// <summary>Whether the track's intro was aired with it.</summary>
    public bool WithIntro { get; set; }

    public DateTime StartedAt { get; set; }

    /// <summary>Null while the track is on air.</summary>
    public DateTime? EndedAt { get; set; }

    public PlayEndReason? EndReason { get; set; }

    public List<SkipVote> SkipVotes { get; } = [];
}
