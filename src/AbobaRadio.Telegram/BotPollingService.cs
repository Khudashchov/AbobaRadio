using AbobaRadio.Core.Configuration;
using AbobaRadio.Core.Localization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace AbobaRadio.Telegram;

/// <summary>
/// Receives updates from Telegram via long polling, so no inbound webhook is needed.
/// </summary>
public sealed partial class BotPollingService(
    ITelegramBotClient botClient,
    UpdateHandler updateHandler,
    BotTextsCatalog texts,
    IOptions<WebAppOptions> webApp,
    ILogger<BotPollingService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var me = await botClient.GetMe(stoppingToken);
        LogStarted(me.Username);
        await SetCommandMenuAsync(stoppingToken);
        await SetMenuButtonAsync(stoppingToken);

        var receiverOptions = new ReceiverOptions
        {
            AllowedUpdates = [UpdateType.Message, UpdateType.CallbackQuery],
            DropPendingUpdates = false,
        };

        await botClient.ReceiveAsync(updateHandler, receiverOptions, stoppingToken);
    }

    /// <summary>Shows the command menu in Telegram: Ukrainian for uk users, English for everyone else (D-020).</summary>
    private async Task SetCommandMenuAsync(CancellationToken cancellationToken)
    {
        await botClient.SetMyCommands(Menu(texts.For(BotLanguage.English)), cancellationToken: cancellationToken);
        await botClient.SetMyCommands(Menu(texts.For(BotLanguage.Ukrainian)), languageCode: "uk", cancellationToken: cancellationToken);
    }

    /// <summary>
    /// The button next to the message field opens the Mini App (D-030). One label for everyone:
    /// Telegram has no per-language menu button.
    /// </summary>
    private async Task SetMenuButtonAsync(CancellationToken cancellationToken)
    {
        MenuButton button = webApp.Value.Url is { } url
            ? new MenuButtonWebApp { Text = texts.For(BotLanguage.Ukrainian).OpenApp, WebApp = new WebAppInfo { Url = url.AbsoluteUri } }
            : new MenuButtonCommands();
        await botClient.SetChatMenuButton(menuButton: button, cancellationToken: cancellationToken);
    }

    private static IEnumerable<BotCommand> Menu(BotTexts botTexts) =>
        botTexts.CommandMenu.Select(c => new BotCommand { Command = c.Key, Description = c.Value });

    [LoggerMessage(Level = LogLevel.Information, Message = "Polling Telegram as @{Username}")]
    private partial void LogStarted(string? username);
}
