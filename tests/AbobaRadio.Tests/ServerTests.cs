using System.Net;
using AbobaRadio.Telegram;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Tests;

public sealed class ServerTests
{
    [Fact]
    public async Task Health_ReturnsOk()
    {
        await using var factory = new RadioServerFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void TelegramOptions_WithoutToken_FailValidation()
    {
        var services = new ServiceCollection();
        services.AddRadioTelegram(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<TelegramOptions>>();

        Assert.Throws<OptionsValidationException>(() => options.Value);
    }
}
