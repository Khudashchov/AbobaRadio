using AbobaRadio.Core.Domain;
using AbobaRadio.Data;
using Microsoft.EntityFrameworkCore;

namespace AbobaRadio.Station.Playlist;

public enum MoveResult
{
    Done,
    NotAdmin,
    NotInQueue,
}

/// <summary>
/// The shuffled rotation (D-014, D-019). Slots play in <see cref="PlaylistSlot.Position"/> order
/// after the cursor (the position of the last play); after the last slot the whole rotation is
/// reshuffled. New tracks land at a random place among the upcoming slots.
/// </summary>
public sealed class PlaylistService(RadioDbContext db, TimeProvider time, Random random)
{
    private const int Step = PlaylistSlot.PositionStep;

    /// <summary>The play on air now, with its track, or null.</summary>
    public Task<Play?> GetCurrentPlayAsync(CancellationToken cancellationToken) =>
        db.Plays
            .Include(p => p.Track).ThenInclude(t => t.AddedBy)
            .Include(p => p.Track).ThenInclude(t => t.Intro)
            .Where(p => p.EndedAt == null)
            .OrderByDescending(p => p.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Upcoming tracks in play order (the rest of the current cycle).</summary>
    public async Task<IReadOnlyList<Track>> GetUpcomingAsync(int limit, CancellationToken cancellationToken)
    {
        var cursor = await GetCursorAsync(cancellationToken);
        return await db.Tracks
            .Include(t => t.AddedBy)
            .Include(t => t.Intro)
            .Where(t => t.Slot != null && t.Slot.Position > cursor)
            .OrderBy(t => t.Slot!.Position)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> CountUpcomingAsync(CancellationToken cancellationToken)
    {
        var cursor = await GetCursorAsync(cancellationToken);
        return await db.PlaylistSlots.CountAsync(s => s.Position > cursor, cancellationToken);
    }

    /// <summary>Puts a ready track into rotation at a random place among the upcoming slots.</summary>
    public async Task InsertAsync(Track track, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(track);

        if (await db.PlaylistSlots.AnyAsync(s => s.TrackId == track.Id, cancellationToken))
        {
            return;
        }

        var cursor = await GetCursorAsync(cancellationToken);
        var upcoming = await LoadUpcomingSlotsAsync(cursor, cancellationToken);
        var index = random.Next(upcoming.Count + 1);
        var position = await FreePositionAsync(cursor, upcoming, index, cancellationToken);

        db.PlaylistSlots.Add(new PlaylistSlot { TrackId = track.Id, Position = position });
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Takes the track out of rotation (archive, removal).</summary>
    public Task RemoveAsync(int trackId, CancellationToken cancellationToken) =>
        db.PlaylistSlots.Where(s => s.TrackId == trackId).ExecuteDeleteAsync(cancellationToken);

    /// <summary>
    /// Admin moves an upcoming track to <paramref name="place"/> (1 = next) in the queue (D-019).
    /// </summary>
    public async Task<MoveResult> MoveAsync(Member actor, int trackId, int place, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (!actor.IsAdmin)
        {
            return MoveResult.NotAdmin;
        }

        var cursor = await GetCursorAsync(cancellationToken);
        var upcoming = await LoadUpcomingSlotsAsync(cursor, cancellationToken);
        var slot = upcoming.Find(s => s.TrackId == trackId);
        if (slot is null)
        {
            return MoveResult.NotInQueue;
        }

        upcoming.Remove(slot);
        var index = Math.Clamp(place - 1, 0, upcoming.Count);
        slot.Position = await FreePositionAsync(cursor, upcoming, index, cancellationToken);
        slot.MovedById = actor.Id;
        slot.MovedAt = time.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(cancellationToken);
        return MoveResult.Done;
    }

    /// <summary>Shuffles the whole rotation and starts a new cycle.</summary>
    public async Task ShuffleAsync(CancellationToken cancellationToken)
    {
        var order = (await db.PlaylistSlots.ToListAsync(cancellationToken)).ToArray();
        random.Shuffle(order);

        // Do not start the new cycle with the track that has just played.
        var lastTrackId = await db.Plays
            .OrderByDescending(p => p.StartedAt)
            .ThenByDescending(p => p.Id)
            .Select(p => (int?)p.TrackId)
            .FirstOrDefaultAsync(cancellationToken);
        if (order.Length > 1 && order[0].TrackId == lastTrackId)
        {
            (order[0], order[1]) = (order[1], order[0]);
        }

        // A new cycle starts from the top: the cursor goes back to zero with the next play.
        var positions = order.Select((slot, i) => (slot, (i + 1) * Step)).ToList();
        foreach (var (slot, _) in positions)
        {
            slot.MovedById = null;
            slot.MovedAt = null;
        }

        await ApplyPositionsAsync(positions, cancellationToken);

        var lastPlay = await db.Plays
            .OrderByDescending(p => p.StartedAt)
            .ThenByDescending(p => p.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (lastPlay is not null)
        {
            lastPlay.Position = 0;
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Ends the current play (if any) and puts the next slot on air. Liquidsoap calls this
    /// through the bot when it needs the next item (stage 5). Returns null when the rotation is empty.
    /// </summary>
    public async Task<Play?> AdvanceAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        await EndCurrentAsync(PlayEndReason.Completed, now, cancellationToken);

        var cursor = await GetCursorAsync(cancellationToken);
        var next = await db.PlaylistSlots
            .Where(s => s.Position > cursor)
            .OrderBy(s => s.Position)
            .FirstOrDefaultAsync(cancellationToken);

        if (next is null)
        {
            if (!await db.PlaylistSlots.AnyAsync(cancellationToken))
            {
                return null;
            }

            await ShuffleAsync(cancellationToken);
            next = await db.PlaylistSlots.OrderBy(s => s.Position).FirstAsync(cancellationToken);
        }

        var track = await db.Tracks.Include(t => t.Intro).SingleAsync(t => t.Id == next.TrackId, cancellationToken);
        var play = new Play
        {
            TrackId = track.Id,
            Track = track,
            Position = next.Position,
            WithIntro = track.Intro is not null,
            StartedAt = now,
        };
        db.Plays.Add(play);
        await db.SaveChangesAsync(cancellationToken);
        return play;
    }

    /// <summary>Ends the play on air with <paramref name="reason"/>; false if nothing is playing.</summary>
    public async Task<bool> EndCurrentAsync(PlayEndReason reason, CancellationToken cancellationToken) =>
        await EndCurrentAsync(reason, time.GetUtcNow().UtcDateTime, cancellationToken);

    private async Task<bool> EndCurrentAsync(PlayEndReason reason, DateTime now, CancellationToken cancellationToken)
    {
        var open = await db.Plays.Where(p => p.EndedAt == null).ToListAsync(cancellationToken);
        foreach (var play in open)
        {
            play.EndedAt = now;
            play.EndReason = reason;
        }

        await db.SaveChangesAsync(cancellationToken);
        return open.Count > 0;
    }

    /// <summary>Position of the last play; zero before the first play of a cycle.</summary>
    private async Task<int> GetCursorAsync(CancellationToken cancellationToken)
    {
        var position = await db.Plays
            .OrderByDescending(p => p.StartedAt)
            .ThenByDescending(p => p.Id)
            .Select(p => p.Position)
            .FirstOrDefaultAsync(cancellationToken);
        return position ?? 0;
    }

    private Task<List<PlaylistSlot>> LoadUpcomingSlotsAsync(int cursor, CancellationToken cancellationToken) =>
        db.PlaylistSlots
            .Where(s => s.Position > cursor)
            .OrderBy(s => s.Position)
            .ToListAsync(cancellationToken);

    /// <summary>
    /// A free position that puts a slot before <c>upcoming[index]</c> (or last when
    /// <paramref name="index"/> equals the count). Renumbers the upcoming slots when the gap is used up.
    /// </summary>
    private async Task<int> FreePositionAsync(int cursor, List<PlaylistSlot> upcoming, int index, CancellationToken cancellationToken)
    {
        var position = Between(cursor, upcoming, index);
        if (position is not null)
        {
            return position.Value;
        }

        var renumbered = upcoming.Select((slot, i) => (slot, cursor + ((i + 1) * Step))).ToList();
        await ApplyPositionsAsync(renumbered, cancellationToken);
        return Between(cursor, upcoming, index)
            ?? throw new InvalidOperationException("No free position after renumbering.");
    }

    private static int? Between(int cursor, List<PlaylistSlot> upcoming, int index)
    {
        var before = index == 0 ? cursor : upcoming[index - 1].Position;
        if (index == upcoming.Count)
        {
            return before + Step;
        }

        var after = upcoming[index].Position;
        return after - before >= 2 ? before + ((after - before) / 2) : null;
    }

    /// <summary>
    /// Writes new positions without tripping the unique index: first to temporary negative
    /// values, then to the final ones.
    /// </summary>
    private async Task ApplyPositionsAsync(List<(PlaylistSlot Slot, int Position)> positions, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        for (var i = 0; i < positions.Count; i++)
        {
            positions[i].Slot.Position = -(i + 1);
        }

        await db.SaveChangesAsync(cancellationToken);

        foreach (var (slot, position) in positions)
        {
            slot.Position = position;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
