using System.Globalization;

namespace TrialsOverlay.Core;

/// <summary>The log seed is a 3-digit number n written as n x 1001; the short form is n.</summary>
public static class SeedNumber
{
    public static int? Short(string? seed)
    {
        if (!long.TryParse(seed, NumberStyles.None, CultureInfo.InvariantCulture, out var value)) return null;
        if (value % 1001 != 0 || value / 1001 > 999) return null;
        return (int)(value / 1001);
    }

    /// <summary>The short form as the views write it, <c>#n</c>; null when the seed has none.</summary>
    public static string? ShortLabel(string? seed) =>
        Short(seed) is { } n ? string.Create(CultureInfo.InvariantCulture, $"#{n}") : null;

    public static string Label(string seed) => ShortLabel(seed) ?? seed;
}
