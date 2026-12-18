using AbobaRadio.Core.Configuration;
using AbobaRadio.Server.WebApp;
using AbobaRadio.Telegram;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace AbobaRadio.Tests.WebApp;

public sealed class InitDataValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    private static InitDataValidator Validator() => new(
        Options.Create(new TelegramOptions { BotToken = RadioServerFactory.BotToken }),
        Options.Create(new WebAppOptions { InitDataLifetimeHours = 24 }),
        new FakeTimeProvider(Now));

    [Fact]
    public void Validate_SignedData_ReturnsUser()
    {
        var profile = Validator().Validate(InitDataSigner.Sign(42, Now.AddMinutes(-1), firstName: "Оля"));

        Assert.NotNull(profile);
        Assert.Equal(42, profile.TelegramUserId);
        Assert.Equal("Оля", profile.DisplayName);
        Assert.Equal("user42", profile.Username);
        Assert.Equal("uk", profile.LanguageCode);
    }

    [Fact]
    public void Validate_OtherBotToken_ReturnsNull()
    {
        Assert.Null(Validator().Validate(InitDataSigner.Sign(42, Now, botToken: "999:other")));
    }

    [Fact]
    public void Validate_TamperedUser_ReturnsNull()
    {
        var data = InitDataSigner.Sign(42, Now).Replace("%3A42", "%3A43", StringComparison.Ordinal);

        Assert.Null(Validator().Validate(data));
    }

    [Fact]
    public void Validate_Expired_ReturnsNull()
    {
        Assert.Null(Validator().Validate(InitDataSigner.Sign(42, Now.AddHours(-25))));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("user=%7B%7D&auth_date=1")]
    [InlineData("hash=zz&auth_date=1&user=%7B%22id%22%3A1%7D")]
    public void Validate_Garbage_ReturnsNull(string? data)
    {
        Assert.Null(Validator().Validate(data));
    }
}
