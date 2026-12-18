namespace AbobaRadio.Core.Domain;

/// <summary>One connection of a member's player to the stream, for listening stats (D-021).</summary>
public sealed class ListenSession
{
    public long Id { get; set; }

    public int MemberId { get; set; }

    public Member Member { get; set; } = null!;

    public int StreamTokenId { get; set; }

    public StreamToken StreamToken { get; set; } = null!;

    /// <summary>Icecast's listener id, used to match the disconnect event.</summary>
    public required string IcecastClientId { get; set; }

    public DateTime StartedAt { get; set; }

    /// <summary>Null while the player is connected.</summary>
    public DateTime? EndedAt { get; set; }
}
