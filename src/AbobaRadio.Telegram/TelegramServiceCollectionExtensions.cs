using AbobaRadio.Core.Configuration;
using AbobaRadio.Core.Localization;
using AbobaRadio.Station.Tracks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Telegram.Bot;

namespace AbobaRadio.Telegram;

public static class TelegramServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Telegram client, the bot dialogs, track download notifications and the
    /// polling background service. Needs the station services (<c>AddRadioStation</c>).
    /// </summary>
    public static IServiceCollection AddRadioTelegram(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TelegramOptions>()
            .Bind(configuration.GetSection(TelegramOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<WebAppOptions>()
            .Bind(configuration.GetSection(WebAppOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<BotTextsCatalog>();

        services.AddHttpClient(nameof(TelegramBotClient));
        services.AddSingleton<ITelegramBotClient>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<TelegramOptions>>().Value;
            var httpClient = provider.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(TelegramBotClient));
            return new TelegramBotClient(options.BotToken, httpClient);
        });

        services.AddSingleton<ConversationState>();
        services.AddSingleton<ITrackEvents, TelegramTrackEvents>();
        services.AddScoped<RadioBot>();
        services.AddSingleton<UpdateHandler>();
        services.AddHostedService<BotPollingService>();

        return services;
    }
}
