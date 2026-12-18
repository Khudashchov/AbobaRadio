using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using AbobaRadio.Core.Localization;
using AbobaRadio.Server;
using AbobaRadio.Station.Tracks;
using AbobaRadio.Telegram;

namespace AbobaRadio.Tests;

public sealed partial class HelpersTests
{
    [Theory]
    [InlineData("глянь https://youtu.be/abc круто", "https://youtu.be/abc")]
    [InlineData("https://soundcloud.com/a/b", "https://soundcloud.com/a/b")]
    [InlineData("ftp://example.com/x", null)]
    [InlineData("просто текст", null)]
    public void FindLink_TakesFirstHttpLink(string text, string? expected)
    {
        Assert.Equal(expected, LinkPolicy.FindLink(text)?.AbsoluteUri);
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=1", true)]
    [InlineData("https://m.soundcloud.com/x", true)]
    [InlineData("https://youtube.com.evil.net/x", false)]
    [InlineData("https://fakeyoutube.com/x", false)]
    public void IsAllowed_MatchesHostAndSubdomains(string link, bool expected)
    {
        Assert.Equal(expected, LinkPolicy.IsAllowed(new Uri(link), ["youtube.com", "soundcloud.com"]));
    }

    [Fact]
    public void YtDlp_ParsesPrintedInfo()
    {
        const string output = """
            {"title": "Video title", "track": "Real track", "artist": null, "uploader": "Channel", "duration": 201.4, "filepath": "/media/friends/7.mp3"}
            """;

        var info = YtDlpDownloader.ParseInfo(output);

        Assert.Equal(new DownloadedAudio("/media/friends/7.mp3", "Real track", "Channel", 201), info);
        Assert.Null(YtDlpDownloader.ParseInfo(string.Empty));
    }

    [Fact]
    public void YtDlp_ArgumentsEndWithTheLinkAfterSeparator()
    {
        var args = YtDlpDownloader.BuildArguments(new Uri("https://youtu.be/x"), "/media/friends", "7", 15);

        Assert.Equal(["--", "https://youtu.be/x"], args.TakeLast(2));
        Assert.Contains("duration <= 900 & !is_live", args);
        Assert.Contains("--no-playlist", args);
    }

    [Theory]
    [InlineData("/stream?token=abc", "abc")]
    [InlineData("/stream?x=1&token=t0k", "t0k")]
    [InlineData("/stream", null)]
    public void Icecast_TokenFromMount(string mount, string? expected)
    {
        Assert.Equal(expected, IcecastEndpoints.TokenFrom(mount));
    }

    [Fact]
    public void CallbackData_RoundTrips()
    {
        var data = CallbackData.Build(CallbackData.Delete, 42);

        Assert.Equal((CallbackData.Delete, 42), CallbackData.Parse(data));
        Assert.True(data.Length <= 64);
        Assert.Equal((string.Empty, 0), CallbackData.Parse(null));
    }

    [Fact]
    public void HostLines_UseNamesAndTitle()
    {
        var friend = HostLines.Announce("Пісня", "Гурт", "Саша", _ => 0);
        var station = HostLines.Announce("Пісня", null, null, n => n - 1);

        Assert.Contains("Гурт, «Пісня»", friend, StringComparison.Ordinal);
        Assert.Contains("Саша", friend, StringComparison.Ordinal);
        Assert.Contains("«Пісня»", station, StringComparison.Ordinal);
        Assert.DoesNotContain("{", station, StringComparison.Ordinal);
    }

    [Fact]
    public void BotTexts_BothLanguagesFilled_WithSamePlaceholders()
    {
        var catalog = new BotTextsCatalog();
        var uk = catalog.For(BotLanguage.Ukrainian);
        var en = catalog.For(BotLanguage.English);

        foreach (var property in typeof(BotTexts).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.PropertyType == typeof(string)))
        {
            var ukText = (string)property.GetValue(uk)!;
            var enText = (string)property.GetValue(en)!;
            Assert.False(string.IsNullOrWhiteSpace(ukText), property.Name);
            Assert.False(string.IsNullOrWhiteSpace(enText), property.Name);
            Assert.Equal(Placeholders(ukText), Placeholders(enText));
        }

        Assert.Equal(uk.CommandMenu.Select(c => c.Key), en.CommandMenu.Select(c => c.Key));
    }

    private static string[] Placeholders(string text) =>
        [.. PlaceholderPattern().Matches(text).Select(m => m.Value).Distinct().Order(StringComparer.Ordinal)];

    [GeneratedRegex(@"\{\d+\}", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderPattern();

    [Fact]
    public void Formats_AreValid()
    {
        var uk = new BotTextsCatalog().For(BotLanguage.Ukrainian);

        Assert.Equal("Голос зараховано: 1 з 2.", string.Format(CultureInfo.InvariantCulture, uk.SkipCounted, 1, 2));
    }
}
