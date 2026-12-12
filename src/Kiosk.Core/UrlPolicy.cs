namespace Kiosk.Core;

/// <summary>Decides which addresses the kiosk may show.</summary>
public sealed class UrlPolicy
{
    readonly List<string> _domains;
    public Uri HomeUrl { get; }

    UrlPolicy(Uri home, List<string> domains) => (HomeUrl, _domains) = (home, domains);

    /// <summary>Returns null when the home address is not a usable http(s) address.</summary>
    public static UrlPolicy? Create(string homeUrl, IEnumerable<string> extraDomains)
    {
        var home = Parse(homeUrl);
        if (home is null) return null;
        var domains = new List<string> { Domain(home) };
        foreach (var extra in extraDomains)
            // A bare suffix such as "pl" would open half the internet.
            if (Parse(extra) is { } uri && (Domain(uri).Contains('.') || Domain(uri) == "localhost"))
                domains.Add(Domain(uri));
        return new UrlPolicy(home, domains);
    }

    public bool IsAllowed(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && IsWeb(uri)
        && _domains.Any(d => Host(uri) == d || Host(uri).EndsWith("." + d, StringComparison.Ordinal));

    static Uri? Parse(string? text)
    {
        text = text?.Trim() ?? "";
        if (text.Length == 0 || text.Any(char.IsWhiteSpace)) return null;
        if (!text.Contains("://")) text = "https://" + text;
        return Uri.TryCreate(text, UriKind.Absolute, out var uri) && IsWeb(uri) && uri.Host.Length > 0 ? uri : null;
    }

    static bool IsWeb(Uri uri) => uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;
    static string Host(Uri uri) => uri.IdnHost.TrimEnd('.').ToLowerInvariant();
    static string Domain(Uri uri) => Host(uri).StartsWith("www.") ? Host(uri)[4..] : Host(uri);
}
