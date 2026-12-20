namespace TrialsOverlay.Core;

/// <summary>Which pad a Decoder entry uses: the vault's keypad or the one-row pad.</summary>
public enum DecoderPad { Vault, Row }

/// <summary>
/// One box of a Decoder entry. A null <see cref="Symbol"/> is picked from <see cref="Choices"/>; <see cref="Place"/> is a
/// place key (or null).
/// </summary>
public sealed record DecoderBoxSpec(string? Place, string? Symbol, IReadOnlyList<string> Choices);

/// <summary>
/// A Decoder trial: its boxes (<see cref="Stations"/>, in the order every screen shows them), the fewest parts a code holds
/// (also the fewest boxes an entry shows), the canonical part order (<see cref="Order"/>: only the stored code text, the server's
/// and the archive's code, uses it; screens use <see cref="DecoderCode.DisplayParts"/>), the box the entry starts in and how the
/// pad behaves.
/// </summary>
public sealed record DecoderTrial(string TrialId, IReadOnlyList<DecoderBoxSpec> Stations, int MinParts, IReadOnlyList<string> Order,
    int StartBox, bool DimsUsedDigits, DecoderPad Pad, bool PicksInRow);

/// <summary>One part of a Decoder code: a symbol and exactly three ASCII digits, as typed.</summary>
public readonly record struct DecoderPart(string Symbol, string Digits);

/// <summary>A parsed Decoder code, the parts in canonical order.</summary>
public sealed record DecoderValue(IReadOnlyList<DecoderPart> Parts);

/// <summary>
/// The Decoder code format (spec 2026-12-08-trial-code-designs-design.md): <c>Symbol ddd</c> parts joined by
/// <c> · </c>, in the trial's canonical order. All comparisons are ordinal; nothing depends on the culture.
/// </summary>
public static class DecoderCode
{
    public const string Eye = "Eye", Triangle = "Triangle", Skull = "Skull", Spiral = "Spiral", Sun = "Sun", Star = "Star";

    const char Separator = '·';
    const string Joiner = " · ";

    public static IReadOnlyList<string> Symbols { get; } = new[] { Eye, Triangle, Skull, Spiral, Sun, Star };

    static readonly string[] Picks = { Spiral, Sun, Star };
    static readonly string[] AnySymbol = { Triangle, Skull, Spiral, Sun, Star };

    static readonly DecoderTrial[] Trials =
    {
        new("MHS_MT01",
            new[] { new DecoderBoxSpec("ShippingYard", Triangle, Array.Empty<string>()), new DecoderBoxSpec("ChemCo", Skull, Array.Empty<string>()),
                new DecoderBoxSpec("TrainDepot", null, Picks) },
            3, new[] { Triangle, Skull, Spiral, Sun, Star }, 0, true, DecoderPad.Vault, false),
        new("CHJ_MT02",
            new[] { Fixed(Spiral), Fixed(Skull), Fixed(Triangle), Fixed(Sun), Fixed(Star) },
            5, new[] { Skull, Spiral, Triangle, Star, Sun }, 2, true, DecoderPad.Row, false),
        new("MH_Trial",
            new[] { Fixed(Eye), Pick(), Pick(), Pick() },
            3, new[] { Eye, Triangle, Skull, Spiral, Sun, Star }, 0, false, DecoderPad.Vault, true),
    };

    static DecoderBoxSpec Fixed(string symbol) => new(null, symbol, Array.Empty<string>());
    static DecoderBoxSpec Pick() => new(null, null, AnySymbol);

    /// <summary>The symbol a token names (case-insensitive; Pentagram is the Star), else null.</summary>
    public static string? Symbol(string? token)
    {
        if (token is null) return null;
        if (token.Equals("Pentagram", StringComparison.OrdinalIgnoreCase)) return Star;
        foreach (var s in Symbols)
            if (s.Equals(token, StringComparison.OrdinalIgnoreCase)) return s;
        return null;
    }

    public static DecoderTrial? For(string trialId)
    {
        foreach (var t in Trials)
            if (t.TrialId.Equals(trialId, StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    /// <summary>True when no station of <paramref name="trial"/> has <paramref name="symbol"/> fixed: the player picks it at a
    /// station, so a code's part of that symbol needs its symbol shown beside its digits.</summary>
    public static bool IsPick(DecoderTrial trial, string symbol) => !trial.Stations.Any(s => s.Symbol == symbol);

    /// <summary>The boxes a pick-in-row trial shows for a player count: 1 or 2 players give 3, anything else 4.</summary>
    public static int BoxesFor(int? players) => players is 1 or 2 ? 3 : 4;

    public static int EntryBoxes(DecoderTrial trial, int? players, DecoderValue? editing)
    {
        if (trial.MinParts == trial.Stations.Count) return trial.Stations.Count;
        return Math.Clamp(Math.Max(BoxesFor(players), editing?.Parts.Count ?? 0), trial.MinParts, trial.Stations.Count);
    }

    public static bool TryParse(string trialId, string? text, out DecoderValue value)
    {
        value = null!;
        if (For(trialId) is not { } trial || text is null || text.Trim().Length == 0) return false;
        var raw = text.Split(Separator);
        if (raw.Length < trial.MinParts || raw.Length > trial.Stations.Count) return false;
        var parts = new List<DecoderPart>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var piece in raw)
        {
            var tokens = piece.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length != 2) return false;
            if (Symbol(tokens[0]) is not { } symbol || !seen.Add(symbol)) return false;
            var digits = tokens[1];
            if (digits.Length != 3 || !digits.All(c => c is >= '0' and <= '9')) return false;
            parts.Add(new DecoderPart(symbol, digits));
        }
        foreach (var station in trial.Stations)
            if (station.Symbol is { } fixedSymbol && !seen.Contains(fixedSymbol)) return false;
        foreach (var part in parts)
        {
            var known = trial.Stations.Any(s => s.Symbol == part.Symbol || s.Choices.Contains(part.Symbol, StringComparer.Ordinal));
            if (!known) return false;
        }
        value = new DecoderValue(parts.OrderBy(p => IndexOf(trial, p.Symbol)).ToArray());
        return true;
    }

    /// <summary>
    /// The parts in the order the screens show them: the order of the trial's stations (a part of a symbol no station fixes
    /// goes where the first pick station is), the canonical order breaking ties. The stored code text keeps its canonical order
    /// (<see cref="Format"/>); everything that draws a code uses this.
    /// </summary>
    public static IReadOnlyList<DecoderPart> DisplayParts(DecoderTrial trial, IEnumerable<DecoderPart> parts) =>
        parts.OrderBy(p => StationOf(trial, p.Symbol)).ThenBy(p => IndexOf(trial, p.Symbol)).ToArray();

    /// <summary>The code as the screens write it: its parts in display order joined by <c> · </c>; the text as given when it does not parse.</summary>
    public static string DisplayText(string trialId, string code) =>
        For(trialId) is { } trial && TryParse(trialId, code, out var value)
            ? string.Join(Joiner, DisplayParts(trial, value.Parts).Select(p => p.Symbol + " " + p.Digits))
            : code;

    static int StationOf(DecoderTrial trial, string symbol)
    {
        var pick = trial.Stations.Count;
        for (var i = 0; i < trial.Stations.Count; i++)
        {
            if (trial.Stations[i].Symbol == symbol) return i;
            if (trial.Stations[i].Symbol is null && pick == trial.Stations.Count) pick = i;
        }
        return pick;
    }

    public static string Format(DecoderTrial trial, IEnumerable<DecoderPart> parts) =>
        string.Join(Joiner, parts.OrderBy(p => IndexOf(trial, p.Symbol)).Select(p => p.Symbol + " " + p.Digits));

    static int IndexOf(DecoderTrial trial, string symbol)
    {
        for (var i = 0; i < trial.Order.Count; i++)
            if (trial.Order[i] == symbol) return i;
        return trial.Order.Count;
    }
}
