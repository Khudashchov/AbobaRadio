using System.Globalization;
using AbobaRadio.Core.Domain;
using AbobaRadio.Core.Localization;
using AbobaRadio.Station.Tracks;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace AbobaRadio.Telegram;

/// <summary>Tells the member in their private chat how a link download ended.</summary>
public sealed class TelegramTrackEvents(
    ITelegramBotClient bot,
    BotTextsCatalog catalog,
    IOptions<DownloaderOptions> downloaderOptions) : ITrackEvents
{
    public async Task TrackReadyAsync(Track track, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.AddedBy is not { } member)
        {
            return;
        }

        var texts = catalog.For(member.LanguageCode);
        var text = string.Format(CultureInfo.InvariantCulture, texts.TrackAdded, TrackFormat.Name(track), track.Id);
        await bot.SendMessage(member.TelegramUserId, text, cancellationToken: cancellationToken);
    }

    public async Task TrackFailedAsync(Track track, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.AddedBy is not { } member)
        {
            return;
        }

        var texts = catalog.For(member.LanguageCode);
        var text = string.Format(CultureInfo.InvariantCulture, texts.LinkFailed, track.SourceUrl, downloaderOptions.Value.MaxDurationMinutes);
        await bot.SendMessage(member.TelegramUserId, text, linkPreviewOptions: LinkPreviewOptions.Disabled, cancellationToken: cancellationToken);
    }
}
