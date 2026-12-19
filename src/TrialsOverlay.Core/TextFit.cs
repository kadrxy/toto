using System.Globalization;

namespace TrialsOverlay.Core;

/// <summary>The text to draw and whether it was cut.</summary>
public readonly record struct TailFit(string Text, bool Trimmed);

/// <summary>Fits a typed text into a width the way the island needs it: the end (where the caret is) stays, the start is cut.</summary>
public static class TextFit
{
    public const string Ellipsis = "…";

    /// <summary>
    /// <paramref name="text"/> when <paramref name="measure"/> says it fits <paramref name="budget"/>; else the ellipsis and the longest
    /// end of the text that fits, cut between text elements (a surrogate pair or a combining sequence is never split). When not even
    /// one element fits, the last element is kept anyway: the caret never stands after nothing.
    /// </summary>
    public static TailFit Tail(string text, double budget, Func<string, double> measure)
    {
        if (text.Length == 0 || measure(text) <= budget) return new TailFit(text, false);
        var starts = StringInfo.ParseCombiningCharacters(text);
        var best = starts.Length - 1;
        for (var i = starts.Length - 1; i >= 0; i--)
        {
            if (measure(Ellipsis + text[starts[i]..]) > budget) break;
            best = i;
        }
        return new TailFit(Ellipsis + text[starts[Math.Max(best, 0)]..], true);
    }
}
