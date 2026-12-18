using AbobaRadio.Station.Listening;
using AbobaRadio.Station.Members;
using Microsoft.Extensions.DependencyInjection;

namespace AbobaRadio.Tests.Station;

public sealed class MemberAndListeningTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Owner_FromConfig_BecomesAdmin()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        await using var scope = station.Scope();
        var members = scope.ServiceProvider.GetRequiredService<MemberService>();

        var owner = await members.EnsureAsync(new MemberProfile(TestStation.OwnerTelegramId, "boss", "Boss", "uk"), Ct);
        var friend = await members.EnsureAsync(new MemberProfile(2, "friend", "Friend", "uk"), Ct);
        var again = await members.EnsureAsync(new MemberProfile(2, "friend", "Friend Renamed", "en"), Ct);

        Assert.True(owner.IsAdmin);
        Assert.False(friend.IsAdmin);
        Assert.Equal(friend.Id, again.Id);
        Assert.Equal("Friend Renamed", again.DisplayName);
    }

    [Fact]
    public async Task OnlyOwner_GrantsAndRevokesAdmin()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var owner = await station.AddMemberAsync(TestStation.OwnerTelegramId, isAdmin: true, username: "boss");
        var admin = await station.AddMemberAsync(2, isAdmin: true);
        await station.AddMemberAsync(3, username: "Sasha");

        await using var scope = station.Scope();
        var members = scope.ServiceProvider.GetRequiredService<MemberService>();

        Assert.Equal(AdminChangeResult.NotOwner, (await members.SetAdminAsync(admin, "@sasha", true, Ct)).Result);

        var (granted, target) = await members.SetAdminAsync(owner, "@SASHA", true, Ct);
        Assert.Equal(AdminChangeResult.Done, granted);
        Assert.True(target!.IsAdmin);

        Assert.Equal(AdminChangeResult.Done, (await members.SetAdminAsync(owner, "3", false, Ct)).Result);
        Assert.Equal(AdminChangeResult.MemberNotFound, (await members.SetAdminAsync(owner, "@nobody", true, Ct)).Result);
        Assert.Equal(AdminChangeResult.CannotChangeOwner, (await members.SetAdminAsync(owner, "@boss", false, Ct)).Result);
    }

    [Fact]
    public async Task StreamToken_IsStable_UntilRotated()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(1);

        await using var scope = station.Scope();
        var listening = scope.ServiceProvider.GetRequiredService<ListeningService>();
        var first = await listening.GetOrCreateTokenAsync(member, Ct);
        var same = await listening.GetOrCreateTokenAsync(member, Ct);
        var rotated = await listening.RotateTokenAsync(member, Ct);

        Assert.Equal(first.Value, same.Value);
        Assert.NotEqual(first.Value, rotated.Value);
        Assert.Equal(new Uri($"https://radio.test/stream?token={rotated.Value}"), listening.StreamLink(rotated));
        Assert.False(await listening.ConnectAsync(first.Value, "c1", Ct));
        Assert.True(await listening.ConnectAsync(rotated.Value, "c2", Ct));
    }

    [Fact]
    public async Task Stats_SumListeningTimePerMember()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var a = await station.AddMemberAsync(1);
        var b = await station.AddMemberAsync(2);

        await using var scope = station.Scope();
        var listening = scope.ServiceProvider.GetRequiredService<ListeningService>();
        var tokenA = await listening.GetOrCreateTokenAsync(a, Ct);
        var tokenB = await listening.GetOrCreateTokenAsync(b, Ct);

        await listening.ConnectAsync(tokenA.Value, "a1", Ct);
        station.Time.Advance(TimeSpan.FromDays(10));
        await listening.DisconnectAsync("a1", Ct); // 10 days, mostly before the last week

        await listening.ConnectAsync(tokenB.Value, "b1", Ct);
        await listening.ConnectAsync(tokenA.Value, "a2", Ct);
        station.Time.Advance(TimeSpan.FromMinutes(90));
        await listening.DisconnectAsync("a2", Ct); // b1 is still listening

        Assert.Equal(1, await listening.CountListenersAsync(Ct));

        var allTime = await listening.GetStatsAsync(null, Ct);
        Assert.Equal(["User 1", "User 2"], allTime.Select(s => s.DisplayName));
        Assert.Equal(TimeSpan.FromDays(10) + TimeSpan.FromMinutes(90), allTime[0].Total);
        Assert.Equal(TimeSpan.FromMinutes(90), allTime[1].Total);

        var week = await listening.GetStatsAsync(station.Time.GetUtcNow().UtcDateTime.AddDays(-7), Ct);
        Assert.Equal(TimeSpan.FromDays(7), week.Single(s => s.DisplayName == "User 1").Total);
    }
}
