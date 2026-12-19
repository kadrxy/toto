using System.Globalization;

namespace TrialsOverlay.Core;

/// <summary>
/// The REF number on the trial's end screen (spec 2026-12-18-seedless-codes): 1 to 999, typed by the player to bind a seedless
/// run to its seed, which is the REF times 1001.
/// </summary>
public static class RefNumber
{
    public const int Max = 999;

    /// <summary>Trimmed, one optional leading <c>#</c>, then 1 to 3 ASCII digits whose value is 1 to 999.</summary>
    public static bool TryParse(string? text, out int refNumber)
    {
        refNumber = 0;
        if (text is null) return false;
        var s = text.Trim();
        if (s.StartsWith('#')) s = s[1..];
        if (s.Length is < 1 or > 3) return false;
        var value = 0;
        foreach (var c in s)
        {
            if (c is < '0' or > '9') return false;
            value = value * 10 + (c - '0');
        }
        if (value is < 1 or > Max) return false;
        refNumber = value;
        return true;
    }

    /// <summary>The seed text of a REF number: the number times 1001, in invariant digits.</summary>
    public static string Seed(int refNumber) => (refNumber * 1001).ToString(CultureInfo.InvariantCulture);
}
