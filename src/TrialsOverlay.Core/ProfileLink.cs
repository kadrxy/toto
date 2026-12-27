using System.Text.RegularExpressions;

namespace TrialsOverlay.Core;

/// <summary>
/// A player's outlasttrialsstats.com profile link (spec goal 7): <c>@&lt;slug&gt;</c> (1-64 of <c>[A-Za-z0-9._-]</c>) or
/// <c>profile/&lt;guid&gt;</c> on that host over https, with an optional trailing slash. The server reads it by the same rule
/// (its <c>parseProfileLink</c>) and both test suites share the same vectors. The app never opens the link; it only shows
/// it and sends it to the app's own server.
/// </summary>
public static class ProfileLink
{
    /// <summary>The longest input read at all (characters, before trimming).</summary>
    public const int MaxInput = 256;

    // The site's address; built from the scheme parts like ServerConfig's prefix (src holds no literal address).
    static readonly string Site = Uri.UriSchemeHttps + Uri.SchemeDelimiter + "outlasttrialsstats.com/";

    static readonly Regex Pattern = new(
        "^" + Regex.Escape(Site) + @"(?:@([A-Za-z0-9._-]{1,64})|profile/([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}))/?\z",
        RegexOptions.CultureInvariant);

    /// <summary>
    /// The link in its one stored form, or null when <paramref name="text"/> is not a profile link: trimmed, the trailing
    /// slash dropped (trimmed as JavaScript trims, like the server), <c>@&lt;slug&gt;</c> as written (case kept), <c>profile/&lt;guid&gt;</c> with the GUID in lower case.
    /// Null, more than <see cref="MaxInput"/> characters, another host, scheme, path, a query or a fragment give null.
    /// </summary>
    public static string? Normalize(string? text)
    {
        if (text is null || text.Length > MaxInput) return null;
        var match = Pattern.Match(JsText.Trim(text));
        if (!match.Success) return null;
        return match.Groups[1].Success
            ? Site + "@" + match.Groups[1].Value
            : Site + "profile/" + match.Groups[2].Value.ToLowerInvariant();
    }
}
