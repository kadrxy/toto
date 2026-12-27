using System.Text;

namespace TrialsOverlay.Core;

/// <summary>How a note is read beside its field: the line a list shows, the way it flows and when its characters are counted.</summary>
public static class NoteText
{
    /// <summary>From this many characters on the field shows how many of <see cref="NoteBook.MaxLength"/> there are.</summary>
    public const int CountFrom = 3600;

    // More than the widest row shows; a note of one unbroken line is not measured whole.
    const int LineLength = 200;

    public static bool ShowsCount(int length) => length >= CountFrom;

    /// <summary>The text with every line end as the saved note has it: <c>\n</c>.</summary>
    public static string LineEnds(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    /// <summary>The first line that holds text, on one line and without the space around it; empty for an empty note.</summary>
    public static string FirstLine(string text)
    {
        foreach (var part in text.AsSpan().EnumerateLines())
        {
            var line = part.Trim();
            if (line.Length == 0) continue;
            if (line.Length > LineLength) line = line[..(char.IsHighSurrogate(line[LineLength - 1]) ? LineLength - 1 : LineLength)];
            return line.ToString().Replace('\t', ' ');
        }
        return "";
    }

    /// <summary>Whether the text flows right to left, by its first letter; null when it has none (digits, marks, emoji).</summary>
    public static bool? RightToLeft(string text)
    {
        foreach (var rune in text.EnumerateRunes())
            if (Rune.IsLetter(rune)) return IsRightToLeft(rune.Value);
        return null;
    }

    // Hebrew, Arabic and their neighbours, the presentation forms, and the right-to-left scripts of the supplementary plane.
    static bool IsRightToLeft(int c) => c is (>= 0x0590 and <= 0x08FF) or (>= 0xFB1D and <= 0xFDFF) or (>= 0xFE70 and <= 0xFEFF)
        or (>= 0x10800 and <= 0x10FFF) or (>= 0x1E800 and <= 0x1EFFF);
}
