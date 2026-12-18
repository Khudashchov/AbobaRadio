using AbobaRadio.Core.Configuration;
using AbobaRadio.Station.Intros;
using AbobaRadio.Station.Listening;
using AbobaRadio.Station.Media;
using AbobaRadio.Station.Members;
using AbobaRadio.Station.Playlist;
using AbobaRadio.Station.Playout;
using AbobaRadio.Station.Skips;
using AbobaRadio.Station.Tracks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Station;

public static class StationServiceCollectionExtensions
{
    /// <summary>
    /// Registers the station services: members, tracks, intros, playlist, skips, listening, playout.
    /// Call after <c>AddRadioData</c> so migrations run before the workers start.
    /// The host must register an <see cref="ITrackEvents"/> implementation.
    /// </summary>
    public static IServiceCollection AddRadioStation(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RadioOptions>()
            .Bind(configuration.GetSection(RadioOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<DownloaderOptions>()
            .Bind(configuration.GetSection(DownloaderOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<PlayoutOptions>()
            .Bind(configuration.GetSection(PlayoutOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<TtsOptions>()
            .Bind(configuration.GetSection(TtsOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(Random.Shared);
        services.AddSingleton<MediaStorage>();
        services.AddSingleton<TrackDownloadChannel>();
        services.AddSingleton<PlayoutState>();
        services.TryAddSingleton<IAudioDownloader, YtDlpDownloader>();
        services.TryAddSingleton<IAudioProbe, FfprobeAudioProbe>();

        services.AddHttpClient<IPlayoutControl, LiquidsoapPlayoutControl>((provider, http) =>
        {
            http.BaseAddress = provider.GetRequiredService<IOptions<PlayoutOptions>>().Value.LiquidsoapUrl;
            http.Timeout = TimeSpan.FromSeconds(5);
        });

        services.AddHttpClient<ISpeechSynthesizer, PiperSpeechSynthesizer>((provider, http) =>
        {
            http.BaseAddress = provider.GetRequiredService<IOptions<TtsOptions>>().Value.BaseUrl;
            http.Timeout = TimeSpan.FromMinutes(1);
        });

        services.AddScoped<MemberService>();
        services.AddScoped<PlaylistService>();
        services.AddScoped<TrackService>();
        services.AddScoped<IntroService>();
        services.AddScoped<ListeningService>();
        services.AddScoped<SkipVoteService>();
        services.AddScoped<BaseLibrary>();
        services.AddScoped<HostAnnouncements>();
        services.AddScoped<PlayoutService>();

        services.AddHostedService<TrackDownloadWorker>();
        services.AddHostedService<ArchiveWorker>();
        services.AddHostedService<PlayoutWorker>();

        return services;
    }
}
