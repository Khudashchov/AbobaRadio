using AbobaRadio.Core.Domain;
using AbobaRadio.Data;
using AbobaRadio.Station.Listening;
using AbobaRadio.Station.Playlist;
using Microsoft.EntityFrameworkCore;

namespace AbobaRadio.Station.Skips;

public enum SkipStatus
{
    NothingPlaying,
    Counted,
    AlreadyVoted,
    SkippedByVote,
    SkippedByAdmin,
}

/// <summary>Result of a skip request with the vote count and the threshold for this play.</summary>
public sealed record SkipOutcome(SkipStatus Status, Track? Track, int Votes, int Needed);

/// <summary>Skip votes for the play on air: how many there are, how many are needed, and whether the member voted.</summary>
public sealed record SkipTally(int Votes, int Needed, bool Voted);

/// <summary>
/// Skipping the track on air (D-018): an admin skips at once, anyone else votes;
/// the track goes when votes reach half of the current listeners (D-026).
/// </summary>
public sealed class SkipVoteService(
    RadioDbContext db,
    PlaylistService playlist,
    ListeningService listening,
    IPlayoutControl playout,
    TimeProvider time)
{
    /// <summary>Votes needed with <paramref name="listeners"/> listening: half, rounded up, at least one.</summary>
    public static int RequiredVotes(int listeners) => Math.Max(1, (listeners + 1) / 2);

    /// <summary>Votes for <paramref name="playId"/> as <paramref name="member"/> sees them.</summary>
    public async Task<SkipTally> GetTallyAsync(Member member, long playId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);

        var needed = RequiredVotes(await listening.CountListenersAsync(cancellationToken));
        var votes = await db.SkipVotes.Where(v => v.PlayId == playId).Select(v => v.MemberId).ToListAsync(cancellationToken);
        return new SkipTally(votes.Count, needed, votes.Contains(member.Id));
    }

    public async Task<SkipOutcome> RequestAsync(Member member, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);

        var play = await playlist.GetCurrentPlayAsync(cancellationToken);
        if (play is null)
        {
            return new SkipOutcome(SkipStatus.NothingPlaying, null, 0, 0);
        }

        if (member.IsAdmin)
        {
            await SkipAsync(PlayEndReason.SkippedByAdmin, cancellationToken);
            return new SkipOutcome(SkipStatus.SkippedByAdmin, play.Track, 0, 0);
        }

        var needed = RequiredVotes(await listening.CountListenersAsync(cancellationToken));
        var alreadyVoted = await db.SkipVotes.AnyAsync(v => v.PlayId == play.Id && v.MemberId == member.Id, cancellationToken);
        if (!alreadyVoted)
        {
            db.SkipVotes.Add(new SkipVote { PlayId = play.Id, MemberId = member.Id, CreatedAt = time.GetUtcNow().UtcDateTime });
            await db.SaveChangesAsync(cancellationToken);
        }

        var votes = await db.SkipVotes.CountAsync(v => v.PlayId == play.Id, cancellationToken);
        if (votes >= needed)
        {
            await SkipAsync(PlayEndReason.SkippedByVote, cancellationToken);
            return new SkipOutcome(SkipStatus.SkippedByVote, play.Track, votes, needed);
        }

        return new SkipOutcome(alreadyVoted ? SkipStatus.AlreadyVoted : SkipStatus.Counted, play.Track, votes, needed);
    }

    private async Task SkipAsync(PlayEndReason reason, CancellationToken cancellationToken)
    {
        await playlist.EndCurrentAsync(reason, cancellationToken);
        await playout.SkipAsync(cancellationToken);
    }
}
