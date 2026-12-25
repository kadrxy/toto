namespace TrialsOverlay.Core;

/// <summary>
/// The field rules of the notes (spec goal 8, G5), the same on the server and in the client parser
/// (<see cref="OnlineJson.Note"/>): the length limits in UTF-16 code units, the characters a field may hold and the most
/// notes of one kind.
/// </summary>
public static class NoteRules
{
    /// <summary>A roadmap title (<c>title</c>, <c>titleEn</c>).</summary>
    public const int MaxTitle = 120;

    /// <summary>A roadmap line (<c>text</c>, <c>textEn</c>; one line).</summary>
    public const int MaxRoadmapText = 600;

    /// <summary>A Murkoff statement (<c>text</c>, <c>textEn</c>; may hold line breaks).</summary>
    public const int MaxMurkoffText = 1000;

    /// <summary>Who said a Murkoff statement.</summary>
    public const int MaxWho = 80;

    /// <summary>A Murkoff statement's source line (a ticket number, a link).</summary>
    public const int MaxSource = 200;

    /// <summary>The most notes of one kind.</summary>
    public const int MaxPerKind = 100;

    /// <summary>
    /// True when <paramref name="text"/> is well-formed UTF-16 (no lone surrogate) and holds none of U+0000-U+0009,
    /// U+000B-U+001F, U+007F-U+009F, U+2028, U+2029, U+202A-U+202E and U+2066-U+2069; U+000A (a line break) only when
    /// <paramref name="multiLine"/>.
    /// </summary>
    public static bool IsClean(string text, bool multiLine)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsHighSurrogate(c))
            {
                if (i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    i++;
                    continue;
                }
                return false;
            }
            if (char.IsLowSurrogate(c)) return false;
            if (c == '\n')
            {
                if (!multiLine) return false;
                continue;
            }
            if (c <= (char)0x1F || (c >= (char)0x7F && c <= (char)0x9F) || c == (char)0x2028 || c == (char)0x2029
                || (c >= (char)0x202A && c <= (char)0x202E) || (c >= (char)0x2066 && c <= (char)0x2069)) return false;
        }
        return true;
    }

    /// <summary>
    /// A field as the rules check it: CRLF and CR become LF, then the ends are trimmed the way the server trims
    /// (JavaScript's <c>trim</c>: white space and line terminators, U+FEFF included, U+0085 not).
    /// </summary>
    internal static string Normalize(string text)
    {
        return JsText.Trim(text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n'));
    }
}
