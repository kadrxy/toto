namespace TrialsOverlay.Core;

/// <summary>Text rules shared with the server's JavaScript.</summary>
internal static class JsText
{
    /// <summary>
    /// Trims the ends the way JavaScript's <c>String.prototype.trim</c> does (the server's rule): white space and line
    /// terminators, U+FEFF included, U+0085 not.
    /// </summary>
    internal static string Trim(string text)
    {
        var start = 0;
        var end = text.Length;
        while (start < end && TrimsAway(text[start])) start++;
        while (end > start && TrimsAway(text[end - 1])) end--;
        return text[start..end];
    }

    static bool TrimsAway(char c) => c == (char)0xFEFF || (char.IsWhiteSpace(c) && c != (char)0x85);
}
