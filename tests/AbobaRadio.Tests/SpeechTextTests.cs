using AbobaRadio.Station.Intros;
using AbobaRadio.Station.Tracks;

namespace AbobaRadio.Tests;

public sealed class SpeechTextTests
{
    [Theory]
    [InlineData("Йоу, Банда!", "йоу, банда!")]
    [InlineData("Далі Kalush, «Stefania».", "далі калуш, «стефаніа».")]
    [InlineData("AbobaRadio", "абобарадіо")]
    [InlineData("Shake it", "шак іт")]
    [InlineData("Coldplay & Rihanna", "колдплай і ріганна")]
    [InlineData("пʼять", "п'ять")]
    public void Prepare_LowercasesAndTransliterates(string text, string expected) =>
        Assert.Equal(expected, SpeechText.Prepare(text));

    [Theory]
    [InlineData("0", "нуль")]
    [InlineData("7", "сім")]
    [InlineData("12", "дванадцять")]
    [InlineData("22", "двадцять два")]
    [InlineData("101", "сто один")]
    [InlineData("2004", "дві тисячі чотири")]
    [InlineData("1000", "одна тисяча")]
    [InlineData("5000000", "пʼять мільйонів")]
    [InlineData("007", "нуль нуль сім")]
    public void SpellNumber_ReadsUkrainian(string digits, string expected) =>
        Assert.Equal(expected, SpeechText.SpellNumber(digits));

    [Fact]
    public void Prepare_SpellsNumbersInsideText() =>
        Assert.Equal("трек номер двадцять два", SpeechText.Prepare("Трек номер 22"));

    [Fact]
    public void FfprobeParse_ReadsDurationAndTagsInAnyCase()
    {
        const string json = """{"format":{"duration":"183.506","tags":{"TITLE":"Обійми","Artist":"Океан Ельзи"}}}""";

        var tags = FfprobeAudioProbe.Parse(json);

        Assert.Equal(new AudioFileTags("Обійми", "Океан Ельзи", 183_506), tags);
    }

    [Fact]
    public void FfprobeParse_Garbage_IsUnknown() =>
        Assert.Equal(new AudioFileTags(null, null, null), FfprobeAudioProbe.Parse("not json"));
}
