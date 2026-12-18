using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AbobaRadio.Core.Configuration;
using AbobaRadio.Station.Members;
using AbobaRadio.Telegram;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Server.WebApp;

/// <summary>
/// Checks the signed launch data (<c>Telegram.WebApp.initData</c>) that Telegram gives a Mini App:
/// HMAC-SHA256 over the sorted fields with a key derived from the bot token. A valid signature
/// proves the user came from Telegram, so no separate login is needed (D-030).
/// </summary>
public sealed class InitDataValidator(IOptions<TelegramOptions> telegram, IOptions<WebAppOptions> webApp, TimeProvider time)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Returns the Telegram user from valid, fresh launch data; null otherwise.</summary>
    public MemberProfile? Validate(string? initData)
    {
        if (string.IsNullOrEmpty(initData))
        {
            return null;
        }

        var fields = QueryHelpers.ParseQuery(initData);
        if (!fields.TryGetValue("hash", out var hash) || !fields.TryGetValue("auth_date", out var authDate) || !fields.TryGetValue("user", out var userJson))
        {
            return null;
        }

        var checkString = string.Join('\n', fields
            .Where(f => f.Key != "hash")
            .OrderBy(f => f.Key, StringComparer.Ordinal)
            .Select(f => $"{f.Key}={f.Value}"));

        var expected = Sign(checkString, telegram.Value.BotToken);
        byte[] actual;
        try
        {
            actual = Convert.FromHexString(hash.ToString());
        }
        catch (FormatException)
        {
            return null;
        }

        if (!CryptographicOperations.FixedTimeEquals(expected, actual))
        {
            return null;
        }

        if (!long.TryParse(authDate, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var seconds))
        {
            return null;
        }

        var age = time.GetUtcNow() - DateTimeOffset.FromUnixTimeSeconds(seconds);
        if (age > TimeSpan.FromHours(webApp.Value.InitDataLifetimeHours) || age < TimeSpan.FromMinutes(-5))
        {
            return null;
        }

        TelegramWebAppUser? user;
        try
        {
            user = JsonSerializer.Deserialize<TelegramWebAppUser>(userJson.ToString(), JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }

        if (user is not { Id: > 0 })
        {
            return null;
        }

        var name = string.Join(' ', new[] { user.FirstName, user.LastName }.Where(n => !string.IsNullOrWhiteSpace(n)));
        return new MemberProfile(user.Id, user.Username, name.Length > 0 ? name : user.Username ?? user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), user.LanguageCode);
    }

    /// <summary>HMAC-SHA256 of <paramref name="checkString"/> with the Mini App key for <paramref name="botToken"/>.</summary>
    internal static byte[] Sign(string checkString, string botToken)
    {
        var secret = HMACSHA256.HashData(Encoding.UTF8.GetBytes("WebAppData"), Encoding.UTF8.GetBytes(botToken));
        return HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(checkString));
    }

    private sealed record TelegramWebAppUser(
        long Id,
        [property: JsonPropertyName("first_name")] string? FirstName,
        [property: JsonPropertyName("last_name")] string? LastName,
        string? Username,
        [property: JsonPropertyName("language_code")] string? LanguageCode);
}
