using AbobaRadio.Core.Domain;
using AbobaRadio.Station.Listening;
using AbobaRadio.Station.Playlist;
using AbobaRadio.Station.Skips;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AbobaRadio.Tests.Station;

public sealed class SkipVoteServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(4, 2)]
    [InlineData(5, 3)]
    public void RequiredVotes_IsHalfOfListeners(int listeners, int expected)
    {
        Assert.Equal(expected, SkipVoteService.RequiredVotes(listeners));
    }

    [Fact]
    public async Task Votes_SkipWhenHalfOfListenersAgree()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var voters = new List<Member>();
        for (var i = 1; i <= 4; i++)
        {
            voters.Add(await station.AddMemberAsync(i));
        }

        await station.AddSlottedTrackAsync("A", 1024);
        await station.AddSlottedTrackAsync("B", 2048);

        await using (var scope = station.Scope())
        {
            await scope.ServiceProvider.GetRequiredService<PlaylistService>().AdvanceAsync(Ct);
            var listening = scope.ServiceProvider.GetRequiredService<ListeningService>();
            foreach (var voter in voters)
            {
                var token = await listening.GetOrCreateTokenAsync(voter, Ct);
                Assert.True(await listening.ConnectAsync(token.Value, $"client-{voter.Id}", Ct));
            }
        }

        await using (var scope = station.Scope())
        {
            var skips = scope.ServiceProvider.GetRequiredService<SkipVoteService>();

            var first = await skips.RequestAsync(voters[0], Ct);
            Assert.Equal(new { Status = SkipStatus.Counted, Votes = 1, Needed = 2 }, new { first.Status, first.Votes, first.Needed });

            var again = await skips.RequestAsync(voters[0], Ct);
            Assert.Equal(SkipStatus.AlreadyVoted, again.Status);
            Assert.Equal(1, again.Votes);

            var second = await skips.RequestAsync(voters[1], Ct);
            Assert.Equal(SkipStatus.SkippedByVote, second.Status);
            Assert.Equal("A", second.Track!.Title);
        }

        Assert.Equal(1, station.Playout.Skips);
        await using var db = station.CreateContext();
        var play = await db.Plays.SingleAsync(Ct);
        Assert.Equal(PlayEndReason.SkippedByVote, play.EndReason);
    }

    [Fact]
    public async Task Admin_SkipsAtOnce()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var admin = await station.AddMemberAsync(1, isAdmin: true);
        await station.AddSlottedTrackAsync("A", 1024);

        await using var scope = station.Scope();
        await scope.ServiceProvider.GetRequiredService<PlaylistService>().AdvanceAsync(Ct);
        var outcome = await scope.ServiceProvider.GetRequiredService<SkipVoteService>().RequestAsync(admin, Ct);

        Assert.Equal(SkipStatus.SkippedByAdmin, outcome.Status);
        Assert.Equal(1, station.Playout.Skips);
    }

    [Fact]
    public async Task NothingPlaying_IsReported()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(1);

        await using var scope = station.Scope();
        var outcome = await scope.ServiceProvider.GetRequiredService<SkipVoteService>().RequestAsync(member, Ct);

        Assert.Equal(SkipStatus.NothingPlaying, outcome.Status);
        Assert.Equal(0, station.Playout.Skips);
    }
}
