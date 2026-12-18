namespace AbobaRadio.Core.Domain;

/// <summary>Who voices an intro (D-016).</summary>
public enum IntroKind
{
    /// <summary>A voice message recorded by the member.</summary>
    Voice,

    /// <summary>Text read by the synthesized host.</summary>
    Tts,
}
