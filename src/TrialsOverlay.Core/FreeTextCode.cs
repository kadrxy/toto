namespace TrialsOverlay.Core;

public static class FreeTextCode
{
    public const int MaxLength = 60;

    public static string? Normalize(string? text)
    {
        var t = text?.Trim();
        if (string.IsNullOrEmpty(t) || t.Length > MaxLength || t.Any(char.IsControl)) return null;
        return t;
    }
}
