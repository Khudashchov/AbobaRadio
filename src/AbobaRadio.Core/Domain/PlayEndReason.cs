namespace AbobaRadio.Core.Domain;

/// <summary>Why a play ended.</summary>
public enum PlayEndReason
{
    Completed,

    /// <summary>Enough skip votes were collected (D-018).</summary>
    SkippedByVote,

    /// <summary>An admin skipped the track (D-018).</summary>
    SkippedByAdmin,

    Failed,
}
