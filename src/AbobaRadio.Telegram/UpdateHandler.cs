using AbobaRadio.Core.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace AbobaRadio.Telegram;

/// <summary>
/// Entry point for every update received from Telegram: opens a DI scope and hands the
/// update to <see cref="RadioBot"/>. Only private chats are served.
/// </summary>
public sealed partial class UpdateHandler(
    IServiceScopeFactory scopeFactory,
    BotTextsCatalog texts,
    ILogger<UpdateHandler> logger) : IUpdateHandler
{
    public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(botClient);
        ArgumentNullException.ThrowIfNull(update);

        var chat = update.Message?.Chat ?? update.CallbackQuery?.Message?.Chat;
        if (chat is not { Type: ChatType.Private })
        {
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var radio = scope.ServiceProvider.GetRequiredService<RadioBot>();
        try
        {
            if (update.Message is { } message)
            {
                await radio.HandleMessageAsync(message, cancellationToken);
            }
            else if (update.CallbackQuery is { } query)
            {
                await radio.HandleCallbackAsync(query, cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogUpdateFailed(ex, update.Id);
            var language = update.Message?.From?.LanguageCode ?? update.CallbackQuery?.From.LanguageCode;
            await botClient.SendMessage(chat.Id, texts.For(language).SomethingWentWrong, cancellationToken: cancellationToken);
        }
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

    [LoggerMessage(Level = LogLevel.Error, Message = "Telegram update handling failed ({Source})")]
    private partial void LogUpdateError(Exception exception, HandleErrorSource source);

    [LoggerMessage(Level = LogLevel.Error, Message = "Update {UpdateId} failed")]
    private partial void LogUpdateFailed(Exception exception, int updateId);
}
