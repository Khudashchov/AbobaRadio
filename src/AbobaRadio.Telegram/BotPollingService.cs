using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types.Enums;

namespace AbobaRadio.Telegram;

/// <summary>
/// Receives updates from Telegram via long polling, so no inbound webhook is needed.
/// </summary>
public sealed partial class BotPollingService(
    ITelegramBotClient botClient,
    UpdateHandler updateHandler,
    ILogger<BotPollingService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var me = await botClient.GetMe(stoppingToken);
        LogStarted(me.Username);

        var receiverOptions = new ReceiverOptions
        {
            AllowedUpdates = [UpdateType.Message, UpdateType.CallbackQuery],
            DropPendingUpdates = false,
        };

        await botClient.ReceiveAsync(updateHandler, receiverOptions, stoppingToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Polling Telegram as @{Username}")]
    private partial void LogStarted(string? username);
}
