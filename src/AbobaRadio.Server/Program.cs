using AbobaRadio.Data;
using AbobaRadio.Server;
using AbobaRadio.Station;
using AbobaRadio.Telegram;

var builder = WebApplication.CreateBuilder(args);

// Order matters: folders first, then migrations (inside AddRadioData), then the station
// workers and the bot.
builder.Services.AddHostedService<StorageInitializer>();
builder.Services.AddRadioData(builder.Configuration);
builder.Services.AddRadioStation(builder.Configuration);
builder.Services.AddRadioTelegram(builder.Configuration);

builder.Services.AddHealthChecks()
    .AddDbContextCheck<RadioDbContext>("database");

var app = builder.Build();

// Internal endpoints only: the bot is reachable inside the compose network,
// Liquidsoap and Icecast call it here.
app.MapHealthChecks("/health");
app.MapIcecastAuth();

await app.RunAsync();

/// <summary>Entry point, public so integration tests can host the app.</summary>
public partial class Program;
