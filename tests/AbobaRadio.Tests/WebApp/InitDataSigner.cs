using System.Globalization;
using System.Text.Json;
using AbobaRadio.Server.WebApp;
using Microsoft.AspNetCore.WebUtilities;

namespace AbobaRadio.Tests.WebApp;

/// <summary>Builds launch data signed the way Telegram signs it for a Mini App.</summary>
internal static class InitDataSigner
{
    public static string Sign(long userId, DateTimeOffset authDate, string botToken = RadioServerFactory.BotToken, string firstName = "Tester", string? languageCode = "uk")
    {
        var fields = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["auth_date"] = authDate.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
            ["query_id"] = "AAHdF6IQAAAAAN0XohDhrOrc",
            ["user"] = JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["id"] = userId,
                ["first_name"] = firstName,
                ["username"] = $"user{userId}",
                ["language_code"] = languageCode,
            }),
        };

        var checkString = string.Join('\n', fields.Select(f => $"{f.Key}={f.Value}"));
        var hash = Convert.ToHexStringLower(InitDataValidator.Sign(checkString, botToken));

        var query = string.Empty;
        foreach (var (key, value) in fields)
        {
            query = QueryHelpers.AddQueryString(query, key, value);
        }

        return QueryHelpers.AddQueryString(query, "hash", hash).TrimStart('?');
    }
}
