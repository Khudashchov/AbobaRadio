namespace AbobaRadio.Station.Intros;

/// <summary>Turns host text into speech (D-028).</summary>
public interface ISpeechSynthesizer
{
    /// <summary>Writes WAV audio of <paramref name="text"/> to <paramref name="destination"/>.</summary>
    /// <exception cref="SpeechSynthesisException">The engine is unreachable or refused the text.</exception>
    public Task SynthesizeAsync(string text, Stream destination, CancellationToken cancellationToken);
}

public sealed class SpeechSynthesisException : Exception
{
    public SpeechSynthesisException()
    {
    }

    public SpeechSynthesisException(string message)
        : base(message)
    {
    }

    public SpeechSynthesisException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
