using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Station.Intros;

/// <summary>Client of the Piper HTTP server (<c>POST /synthesize</c>, returns WAV).</summary>
public sealed class PiperSpeechSynthesizer(HttpClient http, IOptions<TtsOptions> options) : ISpeechSynthesizer
{
    public async Task SynthesizeAsync(string text, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        var speaker = options.Value.Speaker;
        var request = new SynthesizeRequest(text, string.IsNullOrWhiteSpace(speaker) ? null : speaker);
        try
        {
            using var response = await http.PostAsJsonAsync(new Uri("synthesize", UriKind.Relative), request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new SpeechSynthesisException($"Piper answered {(int)response.StatusCode}.");
            }

            await response.Content.CopyToAsync(destination, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new SpeechSynthesisException("Piper is unreachable.", ex);
        }
    }

    private sealed record SynthesizeRequest(
        [property: JsonPropertyName("text")] string Text,
        [property: JsonPropertyName("speaker"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Speaker);
}
