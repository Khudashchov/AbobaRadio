using AbobaRadio.Core.Localization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Telegram.Bot;

namespace AbobaRadio.Telegram;

public static class TelegramServiceCollectionExtensions
{
    /// <summary>Registers the Telegram client, update handler and the polling background service.</summary>
    public static IServiceCollection AddRadioTelegram(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TelegramOptions>()
            .Bind(configuration.GetSection(TelegramOptions.SectionName))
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

        services.AddSingleton<UpdateHandler>();
        services.AddHostedService<BotPollingService>();

        return services;
    }
}
