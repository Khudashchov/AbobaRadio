using AbobaRadio.Core.Localization;

namespace AbobaRadio.Tests;

public sealed class BotTextsCatalogTests
{
    [Theory]
    [InlineData("uk", BotLanguage.Ukrainian)]
    [InlineData("uk-UA", BotLanguage.Ukrainian)]
    [InlineData("en", BotLanguage.English)]
    [InlineData("de", BotLanguage.English)]
    [InlineData(null, BotLanguage.English)]
    public void ResolveLanguage_MapsTelegramLanguageCode(string? languageCode, BotLanguage expected)
    {
        Assert.Equal(expected, BotTextsCatalog.ResolveLanguage(languageCode));
    }

    [Fact]
    public void For_ReturnsDifferentTextsPerLanguage()
    {
        var catalog = new BotTextsCatalog();

        Assert.NotEqual(catalog.For(BotLanguage.Ukrainian).Welcome, catalog.For(BotLanguage.English).Welcome);
    }
}
