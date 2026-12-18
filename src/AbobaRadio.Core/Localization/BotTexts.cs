namespace AbobaRadio.Core.Localization;

/// <summary>
/// All user-facing bot messages for one language. Every text lives here,
/// handlers never hard-code strings. Texts with <c>{0}</c> are composite format strings.
/// </summary>
public sealed record BotTexts
{
    public required string Welcome { get; init; }

    /// <summary>The bot's command menu in Telegram: command without the slash and its description.</summary>
    public required IReadOnlyList<KeyValuePair<string, string>> CommandMenu { get; init; }

    public required string Help { get; init; }

    public required string AdminHelp { get; init; }

    // Mini App (D-030).

    /// <summary>Label of the inline button and the chat menu button that open the web app.</summary>
    public required string OpenApp { get; init; }

    /// <summary>Reply to <c>/app</c> above the open button.</summary>
    public required string AppPrompt { get; init; }

    /// <summary>Reply to <c>/app</c> when the web app address is not configured.</summary>
    public required string AppUnavailable { get; init; }

    public required string UnknownCommand { get; init; }

    public required string SomethingWentWrong { get; init; }

    // Adding tracks (D-017).
    public required string AddPrompt { get; init; }

    public required string NotAudio { get; init; }

    /// <summary>{0} = size limit in MB.</summary>
    public required string FileTooBig { get; init; }

    public required string FileFailed { get; init; }

    public required string LinkHostNotAllowed { get; init; }

    public required string LinkQueued { get; init; }

    /// <summary>{0} = track, {1} = track number.</summary>
    public required string TrackAdded { get; init; }

    /// <summary>{0} = link, {1} = max duration in minutes.</summary>
    public required string LinkFailed { get; init; }

    // Intros (D-016).
    public required string IntroAsk { get; init; }

    public required string IntroAwaitVoice { get; init; }

    /// <summary>{0} = max length.</summary>
    public required string IntroAwaitText { get; init; }

    public required string IntroSaved { get; init; }

    public required string IntroSavedWithoutSpeech { get; init; }

    /// <summary>{0} = max length.</summary>
    public required string IntroTooLong { get; init; }

    public required string IntroNone { get; init; }

    /// <summary>{0} = <see cref="PlacementBefore"/> or <see cref="PlacementOver"/>.</summary>
    public required string PlacementSaved { get; init; }

    public required string PlacementBefore { get; init; }

    public required string PlacementOver { get; init; }

    public required string ButtonIntroVoice { get; init; }

    public required string ButtonIntroText { get; init; }

    public required string ButtonIntroNone { get; init; }

    public required string ButtonPlaceBefore { get; init; }

    public required string ButtonPlaceOver { get; init; }

    /// <summary>{0} = track number.</summary>
    public required string ButtonDelete { get; init; }

    public required string ButtonSkip { get; init; }

    // Tracks and queue.
    public required string TrackNotFound { get; init; }

    public required string NotYourTrack { get; init; }

    /// <summary>{0} = track.</summary>
    public required string TrackRemoved { get; init; }

    public required string MyTracksEmpty { get; init; }

    public required string MyTracksHeader { get; init; }

    public required string Downloading { get; init; }

    public required string QueueEmpty { get; init; }

    public required string QueueHeader { get; init; }

    /// <summary>{0} = how many more.</summary>
    public required string QueueMore { get; init; }

    // Now playing (D-021).
    public required string NowNothing { get; init; }

    /// <summary>{0} = track.</summary>
    public required string NowPlaying { get; init; }

    /// <summary>{0} = member name.</summary>
    public required string NowAddedBy { get; init; }

    // Skips (D-018, D-026).
    public required string SkipNothing { get; init; }

    /// <summary>{0} = votes, {1} = needed.</summary>
    public required string SkipCounted { get; init; }

    /// <summary>{0} = votes, {1} = needed.</summary>
    public required string SkipAlreadyVoted { get; init; }

    /// <summary>{0} = track.</summary>
    public required string SkippedByVote { get; init; }

    /// <summary>{0} = track.</summary>
    public required string SkippedByAdmin { get; init; }

    // Listening (D-015, D-021).
    /// <summary>{0} = personal stream link.</summary>
    public required string ListenLink { get; init; }

    /// <summary>{0} = new stream link.</summary>
    public required string NewLink { get; init; }

    public required string StatsEmpty { get; init; }

    public required string StatsWeek { get; init; }

    public required string StatsAllTime { get; init; }

    /// <summary>{0} = hours, {1} = minutes.</summary>
    public required string Duration { get; init; }

    // Admin (D-018, D-019, D-026).
    public required string AdminOnly { get; init; }

    public required string OwnerOnly { get; init; }

    public required string AdminUsage { get; init; }

    public required string UnadminUsage { get; init; }

    /// <summary>{0} = member name.</summary>
    public required string AdminGranted { get; init; }

    /// <summary>{0} = member name.</summary>
    public required string AdminRevoked { get; init; }

    public required string MemberNotFound { get; init; }

    public required string CannotChangeOwner { get; init; }

    public required string DeleteUsage { get; init; }

    public required string MoveUsage { get; init; }

    /// <summary>{0} = track number, {1} = place in the queue.</summary>
    public required string Moved { get; init; }

    public required string NotInQueue { get; init; }

    public required string Shuffled { get; init; }
}
