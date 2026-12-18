using AbobaRadio.Data;
using System.Text.Json.Serialization;
using AbobaRadio.Server;
using AbobaRadio.Server.WebApp;
using AbobaRadio.Station;
using AbobaRadio.Telegram;

var builder = WebApplication.CreateBuilder(args);

// Order matters: folders first, then migrations (inside AddRadioData), then the station
// workers and the bot.
builder.Services.AddHostedService<StorageInitializer>();
builder.Services.AddRadioData(builder.Configuration);
builder.Services.AddRadioStation(builder.Configuration);
builder.Services.AddRadioTelegram(builder.Configuration);

builder.Services.AddSingleton<InitDataValidator>();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddHealthChecks()
    .AddDbContextCheck<RadioDbContext>("database");

var app = builder.Build();

// The Mini App (D-030): static page under /app/ and its API under /api, both behind Caddy.
// The page itself is public; every API call is checked against Telegram's signature.
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        // Files are not fingerprinted: always revalidate so a deploy shows up at once.
        context.Context.Response.Headers.CacheControl = "no-cache";
    },
});
app.MapWebAppApi();

// Internal endpoints: Liquidsoap and Icecast call them inside the compose network;
// Caddy does not expose them.
app.MapHealthChecks("/health");
app.MapIcecastAuth();
app.MapPlayout();

await app.RunAsync();

/// <summary>Entry point, public so integration tests can host the app.</summary>
public partial class Program;
