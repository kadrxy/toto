namespace TrialsOverlay.Core;

/// <summary>How a name from outside (the server, the game log) is made safe to show.</summary>
internal static class DisplayName
{
    /// <summary>Control (Cc) and format (Cf: bidi overrides, zero-width) characters removed, the rest trimmed, cut to
    /// <paramref name="max"/> characters (never through the middle of a surrogate pair) and trimmed at the end again.
    /// Idempotent. May be empty.</summary>
    public static string Clean(string name, int max)
    {
        var sb = new System.Text.StringBuilder(name.Length);
        foreach (var r in name.EnumerateRunes())
            if (System.Text.Rune.GetUnicodeCategory(r) is not (System.Globalization.UnicodeCategory.Control
                or System.Globalization.UnicodeCategory.Format)) sb.Append(r.ToString());
        var n = sb.ToString().Trim();
        if (n.Length > max) n = n[..(char.IsHighSurrogate(n[max - 1]) ? max - 1 : max)];
        return n.TrimEnd();
    }
}
