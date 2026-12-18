using System.Collections.Concurrent;

namespace AbobaRadio.Telegram;

/// <summary>What the bot waits for from a member after an intro button.</summary>
public enum PendingInputKind
{
    IntroVoice,
    IntroText,
}

public sealed record PendingInput(PendingInputKind Kind, int TrackId);

/// <summary>
/// Per-member dialog state between messages. Kept in memory: a restart only forgets
/// an unfinished intro, and the member can press the button again.
/// </summary>
public sealed class ConversationState
{
    private readonly ConcurrentDictionary<long, PendingInput> _pending = new();

    public void Expect(long telegramUserId, PendingInput input) => _pending[telegramUserId] = input;

    public PendingInput? Peek(long telegramUserId) => _pending.GetValueOrDefault(telegramUserId);

    public void Clear(long telegramUserId) => _pending.TryRemove(telegramUserId, out _);
}
