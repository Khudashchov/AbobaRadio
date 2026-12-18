using AbobaRadio.Station.Intros;
using AbobaRadio.Station.Playlist;
using AbobaRadio.Station.Playout;
using AbobaRadio.Station.Tracks;
using AbobaRadio.Telegram;
using AbobaRadio.Tests.Station;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AbobaRadio.Tests;

/// <summary>
/// Hosts the server in-process with a temp storage folder, without Telegram polling and the playout worker.
/// </summary>
internal sealed class RadioServerFactory : WebApplicationFactory<Program>
{
    public const long OwnerTelegramId = 1000;

    public const string BotToken = "123456:test-token";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "abobaradio-tests", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Telegram:BotToken", BotToken);
        builder.UseSetting("Storage:DatabasePath", Path.Combine(_root, "data", "test.db"));
        builder.UseSetting("Storage:MediaPath", Path.Combine(_root, "media"));
        builder.UseSetting("Radio:OwnerTelegramId", OwnerTelegramId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("Radio:StreamUrl", "https://radio.test/stream");

        builder.ConfigureServices(services =>
        {
            var polling = services.Single(d =>
                d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(BotPollingService));
            services.Remove(polling);

            // Tests drive the base library scan and host lines themselves.
            services.Remove(services.Single(d =>
                d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(PlayoutWorker)));

            // No yt-dlp, Piper or Telegram in tests.
            services.AddSingleton<IAudioDownloader>(Downloader);
            services.AddSingleton<ISpeechSynthesizer>(Speech);
            services.AddSingleton<ITrackEvents>(Events);
            services.AddSingleton<IAudioProbe>(Probe);
            services.AddSingleton<IPlayoutControl>(Playout);
        });
    }

    public FakeDownloader Downloader { get; } = new();

    public FakeSpeech Speech { get; } = new();

    public FakeTrackEvents Events { get; } = new();

    public FakeProbe Probe { get; } = new();

    public FakePlayout Playout { get; } = new();

    public string MediaRoot => Path.Combine(_root, "media");

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
