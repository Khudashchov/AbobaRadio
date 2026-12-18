namespace AbobaRadio.Core.Domain;

/// <summary>A member's vote to skip a play (D-018); one vote per member per play.</summary>
public sealed class SkipVote
{
    public long PlayId { get; set; }

    public Play Play { get; set; } = null!;

    public int MemberId { get; set; }

    public Member Member { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
}
