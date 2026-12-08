namespace TrialsOverlay.Core;

/// <summary>
/// server.txt next to the exe: one https base address, host only (spec "Online access"). Anything else (another scheme,
/// a user name, a path, a query, a fragment, a port that is not 443, an IP address, a second line) gives no server.
/// </summary>
public static class ServerConfig
{
    public const string FileName = "server.txt";

    /// <summary>The most bytes the app reads from server.txt.</summary>
    public const int MaxBytes = 4096;

    const int MaxLength = 2048;

    /// <summary>The server's contact path: it redirects to Kadrxy's Discord profile (the Veriler page's import row).</summary>
    public const string ContactPath = "contact";

    /// <summary>The contact address on the server (<c>contact</c> under the base), or null without a server.</summary>
    public static Uri? Contact(Uri? serverBase) => serverBase is null ? null : new Uri(serverBase, ContactPath);

    /// <summary>The base address (<c>https</c>, the host, a trailing slash), or null when the text is not exactly that.</summary>
    public static Uri? Parse(string? text)
    {
        if (text is null || text.Length > MaxLength) return null;
        var trimmed = text.Trim().TrimStart((char)0xFEFF).Trim();
        if (trimmed.Length == 0 || trimmed.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c == (char)92)) return null;
        if (!trimmed.StartsWith(Uri.UriSchemeHttps + Uri.SchemeDelimiter, StringComparison.OrdinalIgnoreCase)) return null;
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)) return null;
        if (uri.Scheme != Uri.UriSchemeHttps || uri.HostNameType != UriHostNameType.Dns || uri.Host.Length == 0) return null;
        if (uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 || !uri.IsDefaultPort) return null;
        if (uri.AbsolutePath != "/") return null;
        return new Uri(uri.GetLeftPart(UriPartial.Authority) + "/");
    }

    /// <summary>
    /// Whether the app may open <paramref name="url"/> in the browser: an absolute https address on the default port,
    /// with no user name, whose host is exactly the server's host (<paramref name="serverBase"/> must be https too).
    /// </summary>
    public static bool MayOpen(Uri? url, Uri? serverBase) =>
        url is { IsAbsoluteUri: true } && serverBase is { IsAbsoluteUri: true }
        && url.Scheme == Uri.UriSchemeHttps && serverBase.Scheme == Uri.UriSchemeHttps
        && url.IsDefaultPort && url.UserInfo.Length == 0 && url.HostNameType == UriHostNameType.Dns
        && string.Equals(url.Host, serverBase.Host, StringComparison.OrdinalIgnoreCase);
}
