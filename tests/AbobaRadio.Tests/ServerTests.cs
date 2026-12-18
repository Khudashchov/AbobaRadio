using System.Net;
using AbobaRadio.Telegram;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Tests;

public sealed class ServerTests
{
    [Fact]
    public async Task Health_ReturnsOk()
    {
        await using var factory = new RadioServerFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Playout_GivesBaseTrackToLiquidsoap_AndTakesStartReports()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = new RadioServerFactory();
        using var client = factory.CreateClient();

        var empty = await client.GetAsync(new Uri("/internal/playout/next", UriKind.Relative), ct);
        Assert.Equal(HttpStatusCode.NoContent, empty.StatusCode);

        Directory.CreateDirectory(Path.Combine(factory.MediaRoot, "base"));
        await File.WriteAllBytesAsync(Path.Combine(factory.MediaRoot, "base", "Artist - Song.mp3"), [1, 2, 3], ct);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AbobaRadio.Station.Tracks.BaseLibrary>().SyncAsync(ct);
        }

        var next = await client.GetStringAsync(new Uri("/internal/playout/next", UriKind.Relative), ct);
        Assert.StartsWith("annotate:kind=\"track\",play_id=\"1\"", next, StringComparison.Ordinal);
        Assert.EndsWith(":/media/base/Artist - Song.mp3", next, StringComparison.Ordinal);

        var started = await client.PostAsync(new Uri("/internal/playout/started?play=1", UriKind.Relative), null, ct);
        Assert.Equal("ok", await started.Content.ReadAsStringAsync(ct));
    }

    [Fact]
    public void TelegramOptions_WithoutToken_FailValidation()
    {
        var services = new ServiceCollection();
        services.AddRadioTelegram(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<TelegramOptions>>();

        Assert.Throws<OptionsValidationException>(() => options.Value);
    }
}
