using AbobaRadio.Core.Domain;
using AbobaRadio.Station.Intros;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AbobaRadio.Tests.Station;

public sealed class IntroServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TextIntro_IsRenderedByTheHost()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(1);
        var track = await station.AddSlottedTrackAsync("Song", 1024, member);

        await using (var scope = station.Scope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<IntroService>().SetTextAsync(member, track.Id, "  Це для Саші!  ", Ct);
            Assert.Equal(IntroResult.Saved, result);
        }

        Assert.Equal(["Це для Саші!"], station.Speech.Spoken);
        await using var db = station.CreateContext();
        var intro = await db.Intros.SingleAsync(Ct);
        Assert.Equal(IntroKind.Tts, intro.Kind);
        Assert.Equal($"intros/{track.Id}-host.wav", intro.FilePath);
        Assert.True(File.Exists(Path.Combine(station.MediaRoot, "intros", $"{track.Id}-host.wav")));
    }

    [Fact]
    public async Task TextIntro_WhenTtsIsDown_KeepsTheText()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(1);
        var track = await station.AddSlottedTrackAsync("Song", 1024, member);
        station.Speech.Fail = true;

        await using var scope = station.Scope();
        var result = await scope.ServiceProvider.GetRequiredService<IntroService>().SetTextAsync(member, track.Id, "Привіт", Ct);

        Assert.Equal(IntroResult.SavedWithoutSpeech, result);
        await using var db = station.CreateContext();
        var intro = await db.Intros.SingleAsync(Ct);
        Assert.Equal("Привіт", intro.Text);
        Assert.Null(intro.FilePath);
    }

    [Fact]
    public async Task TextIntro_TooLong_IsRefused()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(1);
        var track = await station.AddSlottedTrackAsync("Song", 1024, member);

        await using var scope = station.Scope();
        var result = await scope.ServiceProvider.GetRequiredService<IntroService>().SetTextAsync(member, track.Id, new string('а', 501), Ct);

        Assert.Equal(IntroResult.TextTooLong, result);
    }

    [Fact]
    public async Task VoiceIntro_ReplacesText_AndKeepsPlacement()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var member = await station.AddMemberAsync(1);
        var track = await station.AddSlottedTrackAsync("Song", 1024, member);

        await using (var scope = station.Scope())
        {
            var intros = scope.ServiceProvider.GetRequiredService<IntroService>();
            await intros.SetTextAsync(member, track.Id, "Текст", Ct);
            Assert.Equal(IntroResult.Saved, await intros.SetPlacementAsync(member, track.Id, IntroPlacement.OverTrackStart, Ct));
        }

        await using (var scope = station.Scope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<IntroService>().SetVoiceAsync(
                member, track.Id, "voice-1", (s, ct) => s.WriteAsync(new byte[] { 7 }, ct).AsTask(), Ct);
            Assert.Equal(IntroResult.Saved, result);
        }

        await using var db = station.CreateContext();
        var intro = await db.Intros.SingleAsync(Ct);
        Assert.Equal(IntroKind.Voice, intro.Kind);
        Assert.Equal(IntroPlacement.OverTrackStart, intro.Placement);
        Assert.Equal($"intros/{track.Id}-voice.ogg", intro.FilePath);
        Assert.False(File.Exists(Path.Combine(station.MediaRoot, "intros", $"{track.Id}-host.wav")));
        Assert.True(File.Exists(Path.Combine(station.MediaRoot, "intros", $"{track.Id}-voice.ogg")));
    }

    [Fact]
    public async Task Intro_OnSomeoneElsesTrack_IsRefused()
    {
        await using var station = await TestStation.CreateAsync(Ct);
        var owner = await station.AddMemberAsync(1);
        var stranger = await station.AddMemberAsync(2);
        var track = await station.AddSlottedTrackAsync("Song", 1024, owner);

        await using var scope = station.Scope();
        var result = await scope.ServiceProvider.GetRequiredService<IntroService>().SetTextAsync(stranger, track.Id, "Хі", Ct);

        Assert.Equal(IntroResult.NotAllowed, result);
    }
}
