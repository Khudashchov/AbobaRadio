using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Station.Intros;

/// <summary>
/// Client of the Piper HTTP server (<c>POST /synthesize</c>, returns WAV). Text goes through
/// <see cref="SpeechText"/> first: the Ukrainian voice reads only lower-case Cyrillic.
/// </summary>
public sealed class PiperSpeechSynthesizer(HttpClient http, IOptions<TtsOptions> options) : ISpeechSynthesizer
{
    public async Task SynthesizeAsync(string text, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        var speaker = options.Value.Speaker;
        var request = new SynthesizeRequest(SpeechText.Prepare(text), string.IsNullOrWhiteSpace(speaker) ? null : speaker);
        try
        {
            // A buffered body with Content-Length: Piper's simple HTTP server may not read chunked bodies.
            using var content = new StringContent(JsonSerializer.Serialize(request), Encoding.UTF8, "application/json");
            using var response = await http.PostAsync(new Uri("synthesize", UriKind.Relative), content, cancellationToken);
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
