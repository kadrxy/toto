namespace TrialsOverlay.Core;

/// <summary>Which texts must be drawn as one run rather than one block per character.</summary>
public static class TextScript
{
    // Joined or ideographic scripts, as UTF-16 code unit ranges (inclusive). General Punctuation (0x2000-0x206F) and
    // Cyrillic are not listed: their characters stand alone, so letter spacing keeps working for them.
    static readonly (int First, int Last)[] WholeRunRanges =
    {
        (0x0590, 0x08FF), // Hebrew, Arabic, Syriac, Arabic Supplement, Thaana, NKo and the Arabic extensions
        (0xFB1D, 0xFDFF), // Hebrew and Arabic presentation forms A
        (0xFE70, 0xFEFF), // Arabic presentation forms B
        (0x2E80, 0x9FFF), // CJK radicals, punctuation, kana, Hangul compatibility, CJK ideographs
        (0xF900, 0xFAFF), // CJK compatibility ideographs
        (0xFF00, 0xFFEF), // half-width and full-width forms
    };

    /// <summary>
    /// True when <paramref name="text"/> holds a character that letter spacing would break: a surrogate (a character
    /// above 0xFFFF, mostly CJK) or one of a joined script (Arabic, Hebrew...) or of CJK. Split into one block per
    /// character, Arabic letters lose their joined forms and CJK falls back badly, so such text is drawn as one run.
    /// </summary>
    public static bool NeedsWholeRun(string text)
    {
        foreach (var c in text)
        {
            if (char.IsSurrogate(c)) return true;
            foreach (var (first, last) in WholeRunRanges)
                if (c >= first && c <= last) return true;
        }
        return false;
    }

    // The Arabic blocks, as UTF-16 code unit ranges (inclusive): Arabic, Arabic Supplement, Arabic Extended-B and -A, and the two
    // presentation form blocks.
    static readonly (int First, int Last)[] ArabicRanges =
    {
        (0x0600, 0x06FF), (0x0750, 0x077F), (0x0870, 0x08FF), (0xFB50, 0xFDFF), (0xFE70, 0xFEFF),
    };

    /// <summary>
    /// True when <paramref name="text"/> holds a letter of the Arabic script (not an Arabic digit or punctuation mark). A text without
    /// one, such as an English fallback name in the Arabic language, reads left to right.
    /// </summary>
    public static bool HasArabicLetter(string text)
    {
        foreach (var c in text)
        {
            if (!char.IsLetter(c)) continue;
            foreach (var (first, last) in ArabicRanges)
                if (c >= first && c <= last) return true;
        }
        return false;
    }
}
