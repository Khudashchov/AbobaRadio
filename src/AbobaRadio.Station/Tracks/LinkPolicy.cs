namespace AbobaRadio.Station.Tracks;

/// <summary>Decides which links can be downloaded (D-017).</summary>
public static class LinkPolicy
{
    /// <summary>Finds the first http(s) link in <paramref name="text"/>.</summary>
    public static Uri? FindLink(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        foreach (var word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (Uri.TryCreate(word, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
            {
                return uri;
            }
        }

        return null;
    }

    /// <summary>True when the link's host is one of <paramref name="allowedHosts"/> or their subdomain.</summary>
    public static bool IsAllowed(Uri link, IEnumerable<string> allowedHosts)
    {
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(allowedHosts);

        var host = link.IdnHost.TrimEnd('.');
        return allowedHosts.Any(allowed =>
            host.Equals(allowed, StringComparison.OrdinalIgnoreCase)
            || host.EndsWith("." + allowed, StringComparison.OrdinalIgnoreCase));
    }
}
