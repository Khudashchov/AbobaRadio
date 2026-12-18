using AbobaRadio.Core.Domain;
using AbobaRadio.Station.Playlist;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AbobaRadio.Tests.Station;

public sealed class PlaylistServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Advance_EmptyRotation_ReturnsNull()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        await using var scope = station.Scope();

        var play = await scope.ServiceProvider.GetRequiredService<PlaylistService>().AdvanceAsync(Ct);

        Assert.Null(play);
    }

    [Fact]
    public async Task Advance_PlaysSlotsInOrder_ThenReshufflesEverything()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var a = await station.AddSlottedTrackAsync("A", 1024);
        var b = await station.AddSlottedTrackAsync("B", 2048);
        var c = await station.AddSlottedTrackAsync("C", 3072);

        var played = new List<int>();
        for (var i = 0; i < 6; i++)
        {
            await using var scope = station.Scope();
            var play = await scope.ServiceProvider.GetRequiredService<PlaylistService>().AdvanceAsync(Ct);
            played.Add(play!.TrackId);
            station.Time.Advance(TimeSpan.FromMinutes(3));
        }

        Assert.Equal([a.Id, b.Id, c.Id], played.Take(3));
        Assert.Equal(new[] { a.Id, b.Id, c.Id }.Order(), played.Skip(3).Order());
        Assert.NotEqual(c.Id, played[3]);

        await using var db = station.CreateContext();
        var plays = await db.Plays.OrderBy(p => p.Id).ToListAsync(Ct);
        Assert.Single(plays, p => p.EndedAt == null);
        Assert.All(plays.Where(p => p.EndedAt != null), p => Assert.Equal(PlayEndReason.Completed, p.EndReason));
    }

    [Fact]
    public async Task Insert_PutsNewTrackAmongUpcoming()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var a = await station.AddSlottedTrackAsync("A", 1024);
        await station.AddSlottedTrackAsync("B", 2048);
        Track fresh;
        await using (var db = station.CreateContext())
        {
            fresh = new Track { Source = TrackSource.Friend, Origin = TrackOrigin.File, State = TrackState.Ready, Title = "New", AddedAt = station.Time.GetUtcNow().UtcDateTime };
            db.Tracks.Add(fresh);
            await db.SaveChangesAsync(Ct);
        }

        await using var scope = station.Scope();
        var playlist = scope.ServiceProvider.GetRequiredService<PlaylistService>();
        await playlist.AdvanceAsync(Ct); // A is on air
        await playlist.InsertAsync(fresh, Ct);

        var upcoming = await playlist.GetUpcomingAsync(10, Ct);
        Assert.Equal(2, upcoming.Count);
        Assert.Contains(upcoming, t => t.Id == fresh.Id);
        Assert.DoesNotContain(upcoming, t => t.Id == a.Id);
    }

    [Fact]
    public async Task Move_ByAdmin_PutsTrackAtPlace_AndRenumbersWhenGapRunsOut()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var admin = await station.AddMemberAsync(1, isAdmin: true);
        var a = await station.AddSlottedTrackAsync("A", 1);
        var b = await station.AddSlottedTrackAsync("B", 2);
        var c = await station.AddSlottedTrackAsync("C", 3);

        await using var scope = station.Scope();
        var playlist = scope.ServiceProvider.GetRequiredService<PlaylistService>();

        Assert.Equal(MoveResult.Done, await playlist.MoveAsync(admin, c.Id, 1, Ct));
        Assert.Equal(MoveResult.Done, await playlist.MoveAsync(admin, a.Id, 2, Ct));

        var order = (await playlist.GetUpcomingAsync(10, Ct)).Select(t => t.Id);
        Assert.Equal([c.Id, a.Id, b.Id], order);
    }

    [Fact]
    public async Task Move_ByMember_IsRefused()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(1);
        var a = await station.AddSlottedTrackAsync("A", 1024);

        await using var scope = station.Scope();
        var result = await scope.ServiceProvider.GetRequiredService<PlaylistService>().MoveAsync(member, a.Id, 1, Ct);

        Assert.Equal(MoveResult.NotAdmin, result);
    }

    [Fact]
    public async Task Shuffle_StartsNewCycleFromTheTop()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        for (var i = 1; i <= 5; i++)
        {
            await station.AddSlottedTrackAsync($"T{i}", i * 1024);
        }

        await using var scope = station.Scope();
        var playlist = scope.ServiceProvider.GetRequiredService<PlaylistService>();
        await playlist.AdvanceAsync(Ct);
        await playlist.AdvanceAsync(Ct);
        Assert.Equal(3, await playlist.CountUpcomingAsync(Ct));

        await playlist.ShuffleAsync(Ct);

        Assert.Equal(5, await playlist.CountUpcomingAsync(Ct));
    }
}
