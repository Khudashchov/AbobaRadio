using AbobaRadio.Data;
using AbobaRadio.Server;
using AbobaRadio.Telegram;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHostedService<StorageInitializer>();
builder.Services.AddRadioData(builder.Configuration);
builder.Services.AddRadioTelegram(builder.Configuration);

// A database check joins once migrations create the schema (stage 3).
builder.Services.AddHealthChecks();

var app = builder.Build();

// Internal endpoints only: the bot is reachable inside the compose network,
// Liquidsoap and Icecast will call it here (stage 5).
app.MapHealthChecks("/health");

await app.RunAsync();

/// <summary>Entry point, public so integration tests can host the app.</summary>
public partial class Program;
