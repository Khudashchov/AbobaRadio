using AbobaRadio.Telegram;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AbobaRadio.Tests;

/// <summary>
/// Hosts the server in-process with a temp storage folder and without Telegram polling.
/// </summary>
public sealed class RadioServerFactory : WebApplicationFactory<Program>
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "abobaradio-tests", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Telegram:BotToken", "123456:test-token");
        builder.UseSetting("Storage:DatabasePath", Path.Combine(_root, "data", "test.db"));
        builder.UseSetting("Storage:MediaPath", Path.Combine(_root, "media"));

        builder.ConfigureServices(services =>
        {
            var polling = services.Single(d =>
                d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(BotPollingService));
            services.Remove(polling);
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
