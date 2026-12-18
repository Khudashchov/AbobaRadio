using System.Globalization;
using System.Text;
using AbobaRadio.Core.Configuration;
using AbobaRadio.Core.Domain;
using AbobaRadio.Core.Localization;
using AbobaRadio.Station.Intros;
using AbobaRadio.Station.Listening;
using AbobaRadio.Station.Members;
using AbobaRadio.Station.Playlist;
using AbobaRadio.Station.Skips;
using AbobaRadio.Station.Tracks;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace AbobaRadio.Telegram;

/// <summary>
/// Bot commands and dialogs for one update. Scoped: created per update with its own
/// database context.
/// </summary>
public sealed class RadioBot(
    ITelegramBotClient bot,
    BotTextsCatalog catalog,
    ConversationState conversation,
    MemberService members,
    TrackService tracks,
    IntroService intros,
    PlaylistService playlist,
    SkipVoteService skips,
    ListeningService listening,
    IOptions<WebAppOptions> webApp,
    TimeProvider time)
{
    /// <summary>Bot API cloud servers let bots download files up to 20 MB.</summary>
    public const int MaxDownloadMegabytes = 20;

    private const long MaxDownloadBytes = MaxDownloadMegabytes * 1024L * 1024L;
    private const int QueuePageSize = 10;

    private Member _member = null!;
    private BotTexts _texts = null!;
    private long _chatId;

    public async Task HandleMessageAsync(Message message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.From is not { } from)
        {
            return;
        }

        await StartAsync(from, message.Chat.Id, cancellationToken);

        if (message.Text is { } text && text.StartsWith('/'))
        {
            conversation.Clear(from.Id);
            await HandleCommandAsync(text, cancellationToken);
            return;
        }

        var pending = conversation.Peek(from.Id);
        if (pending is { Kind: PendingInputKind.IntroVoice } && message.Voice is { } voice)
        {
            await SaveVoiceIntroAsync(pending.TrackId, voice, cancellationToken);
            return;
        }

        if (pending is { Kind: PendingInputKind.IntroText } && message.Text is { } introText)
        {
            await SaveTextIntroAsync(pending.TrackId, introText, cancellationToken);
            return;
        }

        if (message.Audio is { } audio)
        {
            await AddAudioAsync(audio.FileId, audio.FileSize, audio.FileName, audio.Title, audio.Performer, audio.Duration, cancellationToken);
        }
        else if (message.Document is { } document)
        {
            await AddAudioAsync(document.FileId, document.FileSize, document.FileName, null, null, null, cancellationToken);
        }
        else if (LinkPolicy.FindLink(message.Text) is { } link)
        {
            await AddLinkAsync(link, cancellationToken);
        }
        else
        {
            await ReplyAsync(_texts.AddPrompt, cancellationToken);
        }
    }

    public async Task HandleCallbackAsync(CallbackQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Message is not { } message)
        {
            return;
        }

        await StartAsync(query.From, message.Chat.Id, cancellationToken);
        await bot.AnswerCallbackQuery(query.Id, cancellationToken: cancellationToken);

        var (action, trackId) = CallbackData.Parse(query.Data);
        switch (action)
        {
            case CallbackData.IntroVoice:
                await RemoveButtonsAsync(message, cancellationToken);
                conversation.Expect(_member.TelegramUserId, new PendingInput(PendingInputKind.IntroVoice, trackId));
                await ReplyAsync(_texts.IntroAwaitVoice, cancellationToken);
                break;
            case CallbackData.IntroText:
                await RemoveButtonsAsync(message, cancellationToken);
                conversation.Expect(_member.TelegramUserId, new PendingInput(PendingInputKind.IntroText, trackId));
                await ReplyAsync(Format(_texts.IntroAwaitText, intros.MaxTextLength), cancellationToken);
                break;
            case CallbackData.IntroNone:
                await RemoveButtonsAsync(message, cancellationToken);
                conversation.Clear(_member.TelegramUserId);
                await ReplyIntroResultAsync(await intros.RemoveAsync(_member, trackId, cancellationToken), _texts.IntroNone, cancellationToken);
                break;
            case CallbackData.PlaceBefore or CallbackData.PlaceOver:
                await RemoveButtonsAsync(message, cancellationToken);
                var placement = action == CallbackData.PlaceBefore ? IntroPlacement.BeforeTrack : IntroPlacement.OverTrackStart;
                var placementName = placement == IntroPlacement.BeforeTrack ? _texts.PlacementBefore : _texts.PlacementOver;
                await ReplyIntroResultAsync(
                    await intros.SetPlacementAsync(_member, trackId, placement, cancellationToken),
                    Format(_texts.PlacementSaved, placementName),
                    cancellationToken);
                break;
            case CallbackData.Delete:
                await RemoveTrackAsync(trackId, cancellationToken);
                break;
            case CallbackData.Skip:
                await SkipAsync(cancellationToken);
                break;
            default:
                break;
        }
    }

    private async Task StartAsync(User from, long chatId, CancellationToken cancellationToken)
    {
        var name = string.Join(' ', new[] { from.FirstName, from.LastName }.Where(n => !string.IsNullOrWhiteSpace(n)));
        _member = await members.EnsureAsync(
            new MemberProfile(from.Id, from.Username, string.IsNullOrWhiteSpace(name) ? from.Username ?? from.Id.ToString(CultureInfo.InvariantCulture) : name, from.LanguageCode),
            cancellationToken);
        _texts = catalog.For(_member.LanguageCode);
        _chatId = chatId;
    }

    private async Task HandleCommandAsync(string text, CancellationToken cancellationToken)
    {
        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var command = parts[0].Split('@', 2)[0].ToLowerInvariant();
        var args = parts.Skip(1).ToArray();

        switch (command)
        {
            case "/start":
                await ReplyAsync(_texts.Welcome + AdminHelpSuffix(), cancellationToken, OpenAppButton());
                break;
            case "/app":
                await ReplyAsync(OpenAppButton() is null ? _texts.AppUnavailable : _texts.AppPrompt, cancellationToken, OpenAppButton());
                break;
            case "/help":
                await ReplyAsync(_texts.Help + AdminHelpSuffix(), cancellationToken);
                break;
            case "/add":
                await ReplyAsync(_texts.AddPrompt, cancellationToken);
                break;
            case "/now":
                await NowAsync(cancellationToken);
                break;
            case "/queue":
                await QueueAsync(cancellationToken);
                break;
            case "/skip":
                await SkipAsync(cancellationToken);
                break;
            case "/my":
                await MyTracksAsync(cancellationToken);
                break;
            case "/listen":
                var token = await listening.GetOrCreateTokenAsync(_member, cancellationToken);
                await ReplyAsync(Format(_texts.ListenLink, listening.StreamLink(token)), cancellationToken, preview: false);
                break;
            case "/newlink":
                var fresh = await listening.RotateTokenAsync(_member, cancellationToken);
                await ReplyAsync(Format(_texts.NewLink, listening.StreamLink(fresh)), cancellationToken, preview: false);
                break;
            case "/stats":
                await StatsAsync(cancellationToken);
                break;
            case "/delete":
                await DeleteCommandAsync(args, cancellationToken);
                break;
            case "/move":
                await MoveAsync(args, cancellationToken);
                break;
            case "/shuffle":
                await ShuffleAsync(cancellationToken);
                break;
            case "/admin" or "/unadmin":
                await SetAdminAsync(command == "/admin", args, cancellationToken);
                break;
            default:
                await ReplyAsync(_texts.UnknownCommand, cancellationToken);
                break;
        }
    }

    /// <summary>Inline button that opens the Mini App (D-030); null when its address is not configured.</summary>
    private InlineKeyboardMarkup? OpenAppButton() =>
        webApp.Value.Url is { } url ? new InlineKeyboardMarkup(InlineKeyboardButton.WithWebApp(_texts.OpenApp, new WebAppInfo { Url = url.AbsoluteUri })) : null;

    private string AdminHelpSuffix() => _member.IsAdmin ? "\n" + _texts.AdminHelp : string.Empty;

    private async Task AddAudioAsync(
        string fileId,
        long? fileSize,
        string? fileName,
        string? title,
        string? performer,
        int? durationSeconds,
        CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(fileName ?? string.Empty);
        if (string.IsNullOrEmpty(extension) && title is not null)
        {
            // Telegram audio without a file name is almost always MP3.
            extension = ".mp3";
        }

        if (!TrackService.AudioExtensions.Contains(extension))
        {
            await ReplyAsync(_texts.NotAudio, cancellationToken);
            return;
        }

        if (fileSize > MaxDownloadBytes)
        {
            await ReplyAsync(Format(_texts.FileTooBig, MaxDownloadMegabytes), cancellationToken);
            return;
        }

        var info = new AudioFileInfo(
            string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(fileName) ?? fileId : title,
            string.IsNullOrWhiteSpace(performer) ? null : performer,
            durationSeconds,
            fileId,
            extension);

        Track track;
        try
        {
            track = await tracks.AddFileAsync(
                _member,
                info,
                (stream, ct) => bot.GetInfoAndDownloadFile(fileId, stream, ct),
                cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or global::Telegram.Bot.Exceptions.ApiRequestException or HttpRequestException)
        {
            await ReplyAsync(_texts.FileFailed, cancellationToken);
            return;
        }

        await ReplyAsync(Format(_texts.TrackAdded, TrackFormat.Name(track), track.Id), cancellationToken);
        await AskIntroAsync(track.Id, cancellationToken);
    }

    private async Task AddLinkAsync(Uri link, CancellationToken cancellationToken)
    {
        var (result, track) = await tracks.AddLinkAsync(_member, link, cancellationToken);
        switch (result)
        {
            case AddLinkResult.Queued when track is not null:
                await ReplyAsync(_texts.LinkQueued, cancellationToken);
                await AskIntroAsync(track.Id, cancellationToken);
                break;
            case AddLinkResult.HostNotAllowed:
                await ReplyAsync(_texts.LinkHostNotAllowed, cancellationToken);
                break;
            default:
                await ReplyAsync(_texts.AddPrompt, cancellationToken);
                break;
        }
    }

    private Task AskIntroAsync(int trackId, CancellationToken cancellationToken)
    {
        var buttons = new InlineKeyboardMarkup(
        [
            [
                InlineKeyboardButton.WithCallbackData(_texts.ButtonIntroVoice, CallbackData.Build(CallbackData.IntroVoice, trackId)),
                InlineKeyboardButton.WithCallbackData(_texts.ButtonIntroText, CallbackData.Build(CallbackData.IntroText, trackId)),
            ],
            [InlineKeyboardButton.WithCallbackData(_texts.ButtonIntroNone, CallbackData.Build(CallbackData.IntroNone, trackId))],
        ]);
        return ReplyAsync(_texts.IntroAsk, cancellationToken, buttons);
    }

    private async Task SaveVoiceIntroAsync(int trackId, Voice voice, CancellationToken cancellationToken)
    {
        if (voice.FileSize > MaxDownloadBytes)
        {
            await ReplyAsync(Format(_texts.FileTooBig, MaxDownloadMegabytes), cancellationToken);
            return;
        }

        conversation.Clear(_member.TelegramUserId);
        var result = await intros.SetVoiceAsync(
            _member,
            trackId,
            voice.FileId,
            (stream, ct) => bot.GetInfoAndDownloadFile(voice.FileId, stream, ct),
            cancellationToken);
        await ReplyIntroSavedAsync(result, trackId, cancellationToken);
    }

    private async Task SaveTextIntroAsync(int trackId, string text, CancellationToken cancellationToken)
    {
        var result = await intros.SetTextAsync(_member, trackId, text, cancellationToken);
        if (result == IntroResult.TextTooLong)
        {
            // Keep waiting for a shorter text.
            await ReplyAsync(Format(_texts.IntroTooLong, intros.MaxTextLength), cancellationToken);
            return;
        }

        conversation.Clear(_member.TelegramUserId);
        await ReplyIntroSavedAsync(result, trackId, cancellationToken);
    }

    private Task ReplyIntroSavedAsync(IntroResult result, int trackId, CancellationToken cancellationToken)
    {
        if (result is not (IntroResult.Saved or IntroResult.SavedWithoutSpeech))
        {
            return ReplyIntroResultAsync(result, string.Empty, cancellationToken);
        }

        var buttons = new InlineKeyboardMarkup(
        [
            [
                InlineKeyboardButton.WithCallbackData(_texts.ButtonPlaceBefore, CallbackData.Build(CallbackData.PlaceBefore, trackId)),
                InlineKeyboardButton.WithCallbackData(_texts.ButtonPlaceOver, CallbackData.Build(CallbackData.PlaceOver, trackId)),
            ],
        ]);
        var text = result == IntroResult.Saved ? _texts.IntroSaved : _texts.IntroSavedWithoutSpeech;
        return ReplyAsync(text, cancellationToken, buttons);
    }

    private Task ReplyIntroResultAsync(IntroResult result, string successText, CancellationToken cancellationToken) =>
        ReplyAsync(
            result switch
            {
                IntroResult.Saved or IntroResult.SavedWithoutSpeech => successText,
                IntroResult.NotAllowed => _texts.NotYourTrack,
                IntroResult.TextTooLong => Format(_texts.IntroTooLong, intros.MaxTextLength),
                _ => _texts.TrackNotFound,
            },
            cancellationToken);

    private async Task NowAsync(CancellationToken cancellationToken)
    {
        var play = await playlist.GetCurrentPlayAsync(cancellationToken);
        if (play is null)
        {
            await ReplyAsync(_texts.NowNothing, cancellationToken);
            return;
        }

        var text = new StringBuilder(Format(_texts.NowPlaying, TrackFormat.Name(play.Track)));
        if (play.Track.AddedBy is { } addedBy)
        {
            text.Append('\n').Append(Format(_texts.NowAddedBy, addedBy.DisplayName));
        }

        var skip = new InlineKeyboardMarkup(InlineKeyboardButton.WithCallbackData(_texts.ButtonSkip, CallbackData.Build(CallbackData.Skip, play.TrackId)));
        await ReplyAsync(text.ToString(), cancellationToken, skip);
    }

    private async Task QueueAsync(CancellationToken cancellationToken)
    {
        var upcoming = await playlist.GetUpcomingAsync(QueuePageSize, cancellationToken);
        if (upcoming.Count == 0)
        {
            await ReplyAsync(_texts.QueueEmpty, cancellationToken);
            return;
        }

        var text = new StringBuilder(_texts.QueueHeader);
        for (var i = 0; i < upcoming.Count; i++)
        {
            var track = upcoming[i];
            text.Append('\n').Append(CultureInfo.InvariantCulture, $"{i + 1}. {TrackFormat.Name(track)} (№{track.Id})");
            if (track.AddedBy is { } addedBy)
            {
                text.Append(CultureInfo.InvariantCulture, $" · {addedBy.DisplayName}");
            }
        }

        var total = await playlist.CountUpcomingAsync(cancellationToken);
        if (total > upcoming.Count)
        {
            text.Append('\n').Append(Format(_texts.QueueMore, total - upcoming.Count));
        }

        await ReplyAsync(text.ToString(), cancellationToken);
    }

    private async Task SkipAsync(CancellationToken cancellationToken)
    {
        var outcome = await skips.RequestAsync(_member, cancellationToken);
        var name = outcome.Track is null ? string.Empty : TrackFormat.Name(outcome.Track);
        var text = outcome.Status switch
        {
            SkipStatus.NothingPlaying => _texts.SkipNothing,
            SkipStatus.Counted => Format(_texts.SkipCounted, outcome.Votes, outcome.Needed),
            SkipStatus.AlreadyVoted => Format(_texts.SkipAlreadyVoted, outcome.Votes, outcome.Needed),
            SkipStatus.SkippedByVote => Format(_texts.SkippedByVote, name),
            SkipStatus.SkippedByAdmin => Format(_texts.SkippedByAdmin, name),
            _ => _texts.SomethingWentWrong,
        };
        await ReplyAsync(text, cancellationToken);
    }

    private async Task MyTracksAsync(CancellationToken cancellationToken)
    {
        var own = await tracks.GetActiveByMemberAsync(_member, cancellationToken);
        if (own.Count == 0)
        {
            await ReplyAsync(_texts.MyTracksEmpty, cancellationToken);
            return;
        }

        var text = new StringBuilder(_texts.MyTracksHeader);
        var buttons = new List<InlineKeyboardButton[]>();
        foreach (var track in own)
        {
            text.Append('\n').Append(CultureInfo.InvariantCulture, $"№{track.Id} {TrackFormat.Name(track)}");
            if (track.State == TrackState.Pending)
            {
                text.Append(CultureInfo.InvariantCulture, $" ({_texts.Downloading})");
            }

            buttons.Add([InlineKeyboardButton.WithCallbackData(Format(_texts.ButtonDelete, track.Id), CallbackData.Build(CallbackData.Delete, track.Id))]);
        }

        await ReplyAsync(text.ToString(), cancellationToken, new InlineKeyboardMarkup(buttons), preview: false);
    }

    private async Task DeleteCommandAsync(string[] args, CancellationToken cancellationToken)
    {
        if (args.Length != 1 || !int.TryParse(args[0].TrimStart('№', '#'), NumberStyles.None, CultureInfo.InvariantCulture, out var trackId))
        {
            await ReplyAsync(_texts.DeleteUsage, cancellationToken);
            return;
        }

        await RemoveTrackAsync(trackId, cancellationToken);
    }

    private async Task RemoveTrackAsync(int trackId, CancellationToken cancellationToken)
    {
        var (result, track) = await tracks.RemoveAsync(_member, trackId, cancellationToken);
        var text = result switch
        {
            RemoveTrackResult.Removed when track is not null => Format(_texts.TrackRemoved, TrackFormat.Name(track)),
            RemoveTrackResult.NotAllowed => _texts.NotYourTrack,
            _ => _texts.TrackNotFound,
        };
        await ReplyAsync(text, cancellationToken);
    }

    private async Task MoveAsync(string[] args, CancellationToken cancellationToken)
    {
        if (!_member.IsAdmin)
        {
            await ReplyAsync(_texts.AdminOnly, cancellationToken);
            return;
        }

        if (args.Length != 2
            || !int.TryParse(args[0].TrimStart('№', '#'), NumberStyles.None, CultureInfo.InvariantCulture, out var trackId)
            || !int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out var place)
            || place < 1)
        {
            await ReplyAsync(_texts.MoveUsage, cancellationToken);
            return;
        }

        var result = await playlist.MoveAsync(_member, trackId, place, cancellationToken);
        var text = result switch
        {
            MoveResult.Done => Format(_texts.Moved, trackId, Math.Min(place, await playlist.CountUpcomingAsync(cancellationToken))),
            MoveResult.NotAdmin => _texts.AdminOnly,
            _ => _texts.NotInQueue,
        };
        await ReplyAsync(text, cancellationToken);
    }

    private async Task ShuffleAsync(CancellationToken cancellationToken)
    {
        if (!_member.IsAdmin)
        {
            await ReplyAsync(_texts.AdminOnly, cancellationToken);
            return;
        }

        await playlist.ShuffleAsync(cancellationToken);
        await ReplyAsync(_texts.Shuffled, cancellationToken);
    }

    private async Task SetAdminAsync(bool grant, string[] args, CancellationToken cancellationToken)
    {
        if (!members.IsOwner(_member))
        {
            await ReplyAsync(_texts.OwnerOnly, cancellationToken);
            return;
        }

        if (args.Length != 1)
        {
            await ReplyAsync(grant ? _texts.AdminUsage : _texts.UnadminUsage, cancellationToken);
            return;
        }

        var (result, target) = await members.SetAdminAsync(_member, args[0], grant, cancellationToken);
        var text = result switch
        {
            AdminChangeResult.Done when target is not null => Format(grant ? _texts.AdminGranted : _texts.AdminRevoked, target.DisplayName),
            AdminChangeResult.NotOwner => _texts.OwnerOnly,
            AdminChangeResult.CannotChangeOwner => _texts.CannotChangeOwner,
            _ => _texts.MemberNotFound,
        };
        await ReplyAsync(text, cancellationToken);
    }

    private async Task StatsAsync(CancellationToken cancellationToken)
    {
        var week = await listening.GetStatsAsync(time.GetUtcNow().UtcDateTime.AddDays(-7), cancellationToken);
        var allTime = await listening.GetStatsAsync(null, cancellationToken);
        if (allTime.Count == 0)
        {
            await ReplyAsync(_texts.StatsEmpty, cancellationToken);
            return;
        }

        var text = new StringBuilder();
        AppendStats(text, _texts.StatsWeek, week);
        text.Append('\n');
        AppendStats(text, _texts.StatsAllTime, allTime);
        await ReplyAsync(text.ToString().TrimEnd(), cancellationToken);
    }

    private void AppendStats(StringBuilder text, string header, IReadOnlyList<ListenerStats> stats)
    {
        text.Append(header).Append('\n');
        for (var i = 0; i < stats.Count; i++)
        {
            var duration = Format(_texts.Duration, (int)stats[i].Total.TotalHours, stats[i].Total.Minutes);
            text.Append(CultureInfo.InvariantCulture, $"{i + 1}. {stats[i].DisplayName}: {duration}\n");
        }
    }

    private async Task RemoveButtonsAsync(Message message, CancellationToken cancellationToken)
    {
        if (message.ReplyMarkup is not null)
        {
            await bot.EditMessageReplyMarkup(message.Chat.Id, message.MessageId, replyMarkup: null, cancellationToken: cancellationToken);
        }
    }

    private async Task ReplyAsync(string text, CancellationToken cancellationToken, InlineKeyboardMarkup? buttons = null, bool preview = true) =>
        await bot.SendMessage(
            _chatId,
            text,
            replyMarkup: buttons,
            linkPreviewOptions: preview ? null : LinkPreviewOptions.Disabled,
            cancellationToken: cancellationToken);

    private static string Format(string template, params object[] args) =>
        string.Format(CultureInfo.InvariantCulture, template, args);
}
