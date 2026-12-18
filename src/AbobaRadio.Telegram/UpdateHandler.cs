using AbobaRadio.Core.Localization;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace AbobaRadio.Telegram;

/// <summary>
/// Entry point for every update received from Telegram.
/// Stage 2 only answers <c>/start</c>; real commands arrive in stage 4.
/// </summary>
public sealed partial class UpdateHandler(BotTextsCatalog texts, ILogger<UpdateHandler> logger) : IUpdateHandler
{
    public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        if (update is not { Type: UpdateType.Message, Message: { Text: { } text } message })
        {
            return;
        }

        var botTexts = texts.For(message.From?.LanguageCode);
        var reply = IsCommand(text, "/start") ? botTexts.Welcome : botTexts.UnknownCommand;

        await botClient.SendMessage(message.Chat.Id, reply, cancellationToken: cancellationToken);
    }

    public Task HandleErrorAsync(
        ITelegramBotClient botClient,
        Exception exception,
        HandleErrorSource source,
        CancellationToken cancellationToken)
    {
        LogUpdateError(exception, source);
        return Task.CompletedTask;
    }

    private static bool IsCommand(string text, string command)
    {
        var firstWord = text.Split(' ', 2)[0];
        var name = firstWord.Split('@', 2)[0];
        return string.Equals(name, command, StringComparison.OrdinalIgnoreCase);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Telegram update handling failed ({Source})")]
    private partial void LogUpdateError(Exception exception, HandleErrorSource source);
}
