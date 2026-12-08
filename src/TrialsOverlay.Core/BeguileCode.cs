namespace TrialsOverlay.Core;

public static class BeguileCode
{
    public static IReadOnlyList<string> Symbols { get; } =
        new[] { "crown", "heart", "club", "spades", "diamond", "star", "eye", "moon", "fire", "bunny" };

    public static bool TryParse(string? text, out string[] symbols)
    {
        symbols = Array.Empty<string>();
        if (text is null) return false;
        var tokens = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length != 4) return false;
        var result = new string[4];
        for (var i = 0; i < 4; i++)
        {
            var key = tokens[i].ToLowerInvariant();
            if (!Symbols.Contains(key)) return false;
            result[i] = key;
        }
        symbols = result;
        return true;
    }

    public static string Format(IReadOnlyList<string> symbols) => string.Join(' ', symbols);
}
