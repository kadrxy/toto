namespace TrialsOverlay.Core;

public readonly record struct BroadcastPair(char Letter, int Number);

public static class BroadcastCode
{
    public static int RowOf(char letter) => letter switch
    {
        >= 'A' and <= 'E' => 0,
        >= 'F' and <= 'J' => 1,
        >= 'K' and <= 'O' => 2,
        _ => -1,
    };

    public static bool IsValid(BroadcastPair p)
    {
        var row = RowOf(p.Letter);
        return row >= 0 && p.Number >= row * 10 + 1 && p.Number <= row * 10 + 5;
    }

    public static bool TryParse(string? text, out BroadcastPair[] pairs)
    {
        pairs = Array.Empty<BroadcastPair>();
        if (text is null) return false;
        var tokens = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length != 3) return false;
        var result = new BroadcastPair[3];
        for (var i = 0; i < 3; i++)
        {
            var tok = tokens[i];
            if (tok.Length != 3 || tok[1] < '0' || tok[1] > '9' || tok[2] < '0' || tok[2] > '9') return false;
            var pair = new BroadcastPair(char.ToUpperInvariant(tok[0]), (tok[1] - '0') * 10 + (tok[2] - '0'));
            if (!IsValid(pair)) return false;
            result[i] = pair;
        }
        pairs = result;
        return true;
    }

    public static string Format(IReadOnlyList<BroadcastPair> pairs) =>
        string.Join(' ', pairs.Select(p => p.Letter + p.Number.ToString("00", System.Globalization.CultureInfo.InvariantCulture)));
}

/// <summary>
/// The keys of the 30-button panel a stored broadcast code lights (spec A): its three letters and its three numbers, drawn
/// in the pressed red; every other key keeps its entry look. The row of a key gives the pairing, so nothing else is shown.
/// </summary>
public sealed class BroadcastLights
{
    readonly HashSet<char> letters;
    readonly HashSet<int> numbers;

    BroadcastLights(IReadOnlyList<BroadcastPair> pairs)
    {
        letters = pairs.Select(p => p.Letter).ToHashSet();
        numbers = pairs.Select(p => p.Number).ToHashSet();
    }

    /// <summary>The keys <paramref name="code"/> lights; null when it does not parse (the panel then shows nothing).</summary>
    public static BroadcastLights? Of(string? code) =>
        BroadcastCode.TryParse(code, out var pairs) ? new BroadcastLights(pairs) : null;

    /// <summary>
    /// True for a key of the code: a letter key (<paramref name="isLetter"/>, the letter as its char code) or a number key
    /// (01-05, 11-15, 21-25), the same key convention as <see cref="BroadcastNotes.IsUsed"/>.
    /// </summary>
    public bool IsLit(bool isLetter, int value) => isLetter ? letters.Contains((char)value) : numbers.Contains(value);
}
