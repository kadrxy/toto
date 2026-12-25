using System.Text.RegularExpressions;

namespace TrialsOverlay.Core;

/// <summary>
/// The only shape of route a caller may hand to <c>ServiceClient.RouteAsync</c>: <c>api/&lt;word&gt;</c> with an optional
/// <c>?op=&lt;word&gt;</c> or <c>?op=&lt;word&gt;-&lt;word&gt;</c>, each word 2-24 lower-case ASCII letters. It is always
/// relative to the server.txt base (no scheme, no host, no leading slash, no dots, no other query or fragment), so a call
/// can only reach a route of the app's own server.
/// </summary>
public static class ServiceRoute
{
    static readonly Regex Pattern = new(@"^api/[a-z]{2,24}(\?op=[a-z]{2,24}(-[a-z]{2,24})?)?\z", RegexOptions.CultureInvariant);

    /// <summary>True only for a route of the fixed shape; null and anything else are false.</summary>
    public static bool IsValid(string? route) => route is not null && Pattern.IsMatch(route);
}
