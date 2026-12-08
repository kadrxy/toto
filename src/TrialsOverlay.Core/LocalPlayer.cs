using System.Text.RegularExpressions;

namespace TrialsOverlay.Core;

/// <summary>
/// The person playing on this PC as the game log names them (spec D, the <c>[local] Player Init Replicated</c> line): the
/// game profile id (a lowercase GUID with dashes) and the in-game name. Kept in memory only; the profile id is the one
/// thing from the log that leaves the PC (the session check's <c>X-Profile</c> header).
/// </summary>
public sealed record LocalPlayer(string ProfileId, string Name)
{
    public const int MaxName = 64;

    static readonly Regex ProfilePattern = new(@"^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\z", RegexOptions.CultureInvariant);

    const string Nil = "00000000-0000-0000-0000-000000000000";

    /// <summary>True for a lowercase GUID with dashes (8-4-4-4-12 hex digits), never the all-zero one.</summary>
    public static bool IsProfileId(string? text) => text is not null && ProfilePattern.IsMatch(text) && text != Nil;
}
