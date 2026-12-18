using AbobaRadio.Core.Localization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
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
    ILogger<BotPollingService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var me = await botClient.GetMe(stoppingToken);
        LogStarted(me.Username);
        await SetCommandMenuAsync(stoppingToken);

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

    private static IEnumerable<BotCommand> Menu(BotTexts botTexts) =>
        botTexts.CommandMenu.Select(c => new BotCommand { Command = c.Key, Description = c.Value });

    [LoggerMessage(Level = LogLevel.Information, Message = "Polling Telegram as @{Username}")]
    private partial void LogStarted(string? username);
}
