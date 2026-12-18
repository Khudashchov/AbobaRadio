using System.ComponentModel.DataAnnotations;

namespace AbobaRadio.Station.Intros;

/// <summary>
/// The host's voice: Piper HTTP server in the <c>tts</c> container (D-028).
/// Bound from the <c>Tts</c> section (env: <c>Tts__*</c>).
/// </summary>
public sealed class TtsOptions
{
    public const string SectionName = "Tts";

    /// <summary>Base address of the Piper server.</summary>
    [Required]
    public Uri BaseUrl { get; set; } = new("http://tts:5000/");

    /// <summary>
    /// Speaker of the multi-speaker voice (lada, mykyta, tetiana); empty means the voice's default.
    /// The author chose mykyta (D-031).
    /// </summary>
    public string? Speaker { get; set; } = "mykyta";

    /// <summary>Longest text the host reads (keeps intros short and synthesis fast).</summary>
    [Range(1, 2000)]
    public int MaxTextLength { get; set; } = 500;
}
