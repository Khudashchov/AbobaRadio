namespace AbobaRadio.Core.Domain;

/// <summary>
/// A track's place in the shuffled rotation (D-019). The scheduler plays slots in
/// <see cref="Position"/> order, reshuffles after the last one, and admins can move slots.
/// Only tracks in rotation have a slot.
/// </summary>
public sealed class PlaylistSlot
{
    /// <summary>Distance between neighbouring positions after a shuffle.</summary>
    public const int PositionStep = 1024;

    public int TrackId { get; set; }

    public Track Track { get; set; } = null!;

    /// <summary>
    /// Order in the current cycle; unique. Positions are spread with gaps (see
    /// <see cref="PositionStep"/>), so a move takes a free value between neighbours
    /// and only renumbers when the gap runs out.
    /// </summary>
    public int Position { get; set; }

    /// <summary>Admin who last moved the slot by hand; null when placed by the shuffle.</summary>
    public int? MovedById { get; set; }

    public Member? MovedBy { get; set; }

    public DateTime? MovedAt { get; set; }
}
