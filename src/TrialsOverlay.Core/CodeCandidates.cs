namespace TrialsOverlay.Core;

/// <summary>One distinct code of the archive and every seed it is stored under (seed order: short seed, unknown last, then ordinal);
/// a seedless code adds no seed, so a code held only seedless has none.</summary>
public sealed record CodeCandidate(string Code, IReadOnlyList<string> Seeds)
{
    /// <summary>True when the code is stored under at least one seed.</summary>
    public bool HasSeed => Seeds.Count > 0;

    /// <summary>
    /// The seeds as the views write them (<see cref="SeedNumber.Label"/>): one seed its label; two joined by <c> / </c>;
    /// more: the first two and <c> +N</c> for the N left (<c>#12 / #371 +7</c>). Plain data, no language text.
    /// </summary>
    public string SeedLabel => Seeds.Count <= 2
        ? string.Join(" / ", Seeds.Select(SeedNumber.Label))
        : string.Join(" / ", Seeds.Take(2).Select(SeedNumber.Label)) + " +" + (Seeds.Count - 2).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// The short form for crowded rows (the candidate list, the trial card's seed row): the first seed's label, then
    /// <c> +N</c> for the N others (<c>#371 +1</c>); one seed just its label.
    /// </summary>
    public string CompactLabel => Seeds.Count <= 1
        ? string.Join(" / ", Seeds.Select(SeedNumber.Label))
        : SeedNumber.Label(Seeds[0]) + " +" + (Seeds.Count - 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>The distinct archive codes that fit the pieces entered so far, ordered by their first seed.</summary>
public sealed class CandidateSet
{
    internal CandidateSet(IReadOnlyList<CodeCandidate> candidates) => Candidates = candidates;

    public IReadOnlyList<CodeCandidate> Candidates { get; }

    /// <summary>The number of distinct codes.</summary>
    public int Count => Candidates.Count;

    /// <summary>The candidate when <see cref="Count"/> is 1, else null.</summary>
    public CodeCandidate? Single => Candidates.Count == 1 ? Candidates[0] : null;
}

/// <summary>
/// Seedless narrowing (spec 2026-12-18-piece-candidates-design.md): the entries of the table whose code fits the
/// pieces the player has entered. Pure; nothing is saved, sent or fetched.
/// </summary>
public static class CodeCandidates
{
    /// <summary>True for the formats the archive narrows: Murder, Broadcast, Beguile, Decoder.</summary>
    public static bool Supports(string trialId) =>
        PuzzleCatalog.For(trialId) is PuzzleFormat.Murder or PuzzleFormat.Broadcast or PuzzleFormat.Beguile or PuzzleFormat.Decoder;

    /// <summary>
    /// The trial's entries (trial id compared without case) whose code parses in the trial's format and fits the draft
    /// (<see cref="CodeDraft"/> text; null means nothing entered, so every code fits). Null when the format is not
    /// supported. A draft that does not parse counts as nothing entered.
    /// </summary>
    public static CandidateSet? Match(string trialId, string? draft, AnswerTable table) =>
        Supports(trialId) ? Narrow(trialId, draft, Held(trialId, table)) : null;

    /// <summary>
    /// What a notepad's candidates card shows: <see cref="Match"/>, but null (no card) when the archive holds no code of
    /// the trial at all, so a trial nobody has added yet keeps the plain notepad (a permanent 0 would be noise; spec ruling
    /// 2026-12-18). A trial with archive codes gives an empty set once the pieces fit none of them.
    /// </summary>
    public static CandidateSet? ForNotepad(string trialId, string? draft, AnswerTable table)
    {
        if (!Supports(trialId)) return null;
        var held = Held(trialId, table);
        return held.Count == 0 ? null : Narrow(trialId, draft, held);
    }

    // The trial's entries whose code parses in its format.
    static List<AnswerEntry> Held(string trialId, AnswerTable table) =>
        table.Entries.Where(e => string.Equals(e.Trial, trialId, StringComparison.OrdinalIgnoreCase) && PuzzleCatalog.Parses(trialId, e.Code)).ToList();

    static CandidateSet Narrow(string trialId, string? draft, IEnumerable<AnswerEntry> held)
    {
        var fits = Fit(PuzzleCatalog.For(trialId), trialId, draft);
        var fitting = held.Where(e => fits(e.Code)).ToList();
        // Seeded entries first, in seed order; then the seedless ones by canonical code, so a code held only seedless comes
        // after every seeded group.
        var ordered = fitting.Where(e => !e.IsSeedless)
            .OrderBy(e => SeedNumber.Short(e.Seed) ?? int.MaxValue)
            .ThenBy(e => e.Seed, StringComparer.Ordinal)
            .Concat(fitting.Where(e => e.IsSeedless).OrderBy(e => PuzzleCatalog.Canonical(trialId, e.Code), StringComparer.Ordinal));
        // One candidate per distinct code: the entries sharing a canonical key, in that order (the first one's code is kept).
        // A seedless entry joins its group without adding a seed.
        var groups = new List<(string Code, List<string> Seeds)>();
        var at = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var e in ordered)
        {
            var key = PuzzleCatalog.Canonical(trialId, e.Code);
            if (!at.TryGetValue(key, out var i))
            {
                i = groups.Count;
                at[key] = i;
                groups.Add((e.Code, new List<string>()));
            }
            if (!e.IsSeedless) groups[i].Seeds.Add(e.Seed);
        }
        return new CandidateSet(groups.Select(g => new CodeCandidate(g.Code, g.Seeds)).ToArray());
    }

    /// <summary>
    /// The code as the candidate card writes it: Broadcast and Murder as stored, Decoder its digits in display order
    /// (<see cref="DecoderCode.DisplayParts"/>) joined by single spaces, Beguile as stored. The code as given when it does not parse.
    /// </summary>
    public static string Short(string trialId, string code) =>
        PuzzleCatalog.For(trialId) == PuzzleFormat.Decoder && DecoderCode.For(trialId) is { } trial && DecoderCode.TryParse(trialId, code, out var value)
            ? string.Join(' ', DecoderCode.DisplayParts(trial, value.Parts).Select(p => p.Digits))
            : code;

    /// <summary>
    /// Which box of <paramref name="draft"/> holds each part of the Decoder <paramref name="code"/> (in the code's part
    /// order): the box of the part's symbol, or the box without a symbol whose digits the matching gives that part; null
    /// for a part no box holds. Null when the code does not parse or does not fit the draft. A draft that does not parse
    /// counts as nothing entered.
    /// </summary>
    public static int?[]? DecoderBoxes(string trialId, string? draft, string code)
    {
        if (DecoderCode.For(trialId) is not { } trial || !DecoderCode.TryParse(trialId, code, out var value)) return null;
        var boxes = CodeDraft.TryParseDecoder(trialId, draft, out var parsed) ? parsed : Array.Empty<DecoderBoxDraft>();
        var picked = boxes.Where(b => b.Symbol is not null).Select(b => b.Symbol!).ToHashSet(StringComparer.Ordinal);
        var held = new int?[value.Parts.Count];
        var open = new List<int>();
        for (var i = 0; i < boxes.Length; i++)
        {
            if (boxes[i].Symbol is { } symbol)
            {
                var part = FindPart(value, symbol);
                if (part < 0 || !DigitsFit(boxes[i].Digits, value.Parts[part].Digits)) return null;
                held[part] = i;
            }
            else if (boxes[i].Digits.Any(d => d is not null)) open.Add(i);
        }
        var partOf = new int[open.Count];
        if (!AssignBoxes(trial, boxes, picked, value, open, 0, 0, partOf)) return null;
        for (var k = 0; k < open.Count; k++) held[partOf[k]] = open[k];
        return held;
    }

    static int FindPart(DecoderValue value, string symbol)
    {
        for (var p = 0; p < value.Parts.Count; p++)
            if (value.Parts[p].Symbol == symbol) return p;
        return -1;
    }

    static Func<string, bool> Fit(PuzzleFormat format, string trialId, string? draft)
    {
        switch (format)
        {
            case PuzzleFormat.Murder when CodeDraft.TryParseMurder(draft, out var given):
                return code => MurderCode.TryParse(code, out var d) && Enumerable.Range(0, 3).All(i => given[i] is not { } g || g == d[i]);
            case PuzzleFormat.Beguile when CodeDraft.TryParseBeguile(draft, out var given):
                return code => BeguileCode.TryParse(code, out var s) && Enumerable.Range(0, 4).All(i => given[i] is not { } g || g == s[i]);
            case PuzzleFormat.Broadcast when CodeDraft.TryParseBroadcast(draft, out var slots):
                return code => BroadcastCode.TryParse(code, out var pairs) && AssignSlots(slots, pairs, 0, 0);
            case PuzzleFormat.Decoder when CodeDraft.TryParseDecoder(trialId, draft, out var boxes):
            {
                var trial = DecoderCode.For(trialId)!;
                var picked = boxes.Where(b => b.Symbol is not null).Select(b => b.Symbol!).ToHashSet(StringComparer.Ordinal);
                return code => DecoderCode.TryParse(trialId, code, out var value) && FitsDecoder(trial, boxes, picked, value);
            }
            default:
                return _ => true;
        }
    }

    // Every slot needs its own pair of the code (a bit mask of the pairs taken so far).
    static bool AssignSlots(BroadcastSlot[] slots, BroadcastPair[] pairs, int slot, int taken)
    {
        if (slot == slots.Length) return true;
        for (var p = 0; p < pairs.Length; p++)
        {
            if ((taken & (1 << p)) != 0) continue;
            var s = slots[slot];
            if (s.Letter is { } l && l != pairs[p].Letter) continue;
            if (s.Number is { } n && n != pairs[p].Number) continue;
            if (AssignSlots(slots, pairs, slot + 1, taken | (1 << p))) return true;
        }
        return false;
    }

    // <picked>: the symbols the draft's boxes have.
    static bool FitsDecoder(DecoderTrial trial, DecoderBoxDraft[] boxes, IReadOnlySet<string> picked, DecoderValue value)
    {
        var open = new List<int>();
        for (var i = 0; i < boxes.Length; i++)
        {
            var box = boxes[i];
            if (box.Symbol is { } symbol)
            {
                var part = FindPart(value, symbol);
                if (part < 0 || !DigitsFit(box.Digits, value.Parts[part].Digits)) return false;
            }
            else if (box.Digits.Any(d => d is not null)) open.Add(i);
        }
        return AssignBoxes(trial, boxes, picked, value, open, 0, 0, new int[open.Count]);
    }

    // Every box with digits but no symbol yet needs its own part of the code (a bit mask of the parts taken so far): one of
    // a symbol the box may pick and no box has, whose digits match. <partOf> receives the part each open box takes.
    static bool AssignBoxes(DecoderTrial trial, DecoderBoxDraft[] boxes, IReadOnlySet<string> picked, DecoderValue value,
        List<int> open, int at, int taken, int[] partOf)
    {
        if (at == open.Count) return true;
        var box = open[at];
        var choices = trial.Stations[box].Choices;
        for (var p = 0; p < value.Parts.Count; p++)
        {
            if ((taken & (1 << p)) != 0) continue;
            var part = value.Parts[p];
            if (!choices.Contains(part.Symbol, StringComparer.Ordinal) || picked.Contains(part.Symbol)
                || !DigitsFit(boxes[box].Digits, part.Digits)) continue;
            partOf[at] = p;
            if (AssignBoxes(trial, boxes, picked, value, open, at + 1, taken | (1 << p), partOf)) return true;
        }
        return false;
    }

    static bool DigitsFit(IReadOnlyList<int?> given, string digits)
    {
        for (var i = 0; i < 3; i++)
            if (given[i] is { } g && g != digits[i] - '0') return false;
        return true;
    }
}

public enum KeyHint { None, Found, Impossible, Distinguishing, Filled }

/// <summary>The hint of each Broadcast panel key for a draft and its candidates (spec "Goals").</summary>
public sealed class BroadcastHints
{
    public const int DistinguishMax = 6;

    readonly HashSet<char> foundLetters = new();
    readonly HashSet<int> foundNumbers = new();
    // How many distinct codes hold each key.
    readonly Dictionary<char, int> letterCounts = new();
    readonly Dictionary<int, int> numberCounts = new();
    readonly int count;

    BroadcastHints(string? draft, CandidateSet candidates)
    {
        count = candidates.Count;
        if (CodeDraft.TryParseBroadcast(draft, out var slots))
            foreach (var s in slots)
            {
                if (s.Letter is { } l) foundLetters.Add(l);
                if (s.Number is { } n) foundNumbers.Add(n);
            }
        foreach (var entry in candidates.Candidates)
        {
            if (!BroadcastCode.TryParse(entry.Code, out var pairs)) continue;
            foreach (var l in pairs.Select(p => p.Letter).Distinct()) letterCounts[l] = letterCounts.GetValueOrDefault(l) + 1;
            foreach (var n in pairs.Select(p => p.Number).Distinct()) numberCounts[n] = numberCounts.GetValueOrDefault(n) + 1;
        }
        for (var i = 0; i < 15 && !AnyDistinguishing; i++)
            AnyDistinguishing = Hint(true, 'A' + i) == KeyHint.Distinguishing;
        for (var row = 0; row < 3 && !AnyDistinguishing; row++)
            for (var col = 1; col <= 5 && !AnyDistinguishing; col++)
                AnyDistinguishing = Hint(false, row * 10 + col) == KeyHint.Distinguishing;
    }

    public static BroadcastHints Of(string? draft, CandidateSet candidates) => new(draft, candidates);

    /// <summary>
    /// <paramref name="isLetter"/>: a letter A-O as its char code; else a number 1-25 (01-05, 11-15, 21-25), the
    /// <c>BroadcastPanel</c> convention.
    /// </summary>
    public KeyHint Hint(bool isLetter, int value)
    {
        if (isLetter ? foundLetters.Contains((char)value) : foundNumbers.Contains(value)) return KeyHint.Found;
        if (count == 0) return KeyHint.None;
        var have = isLetter ? letterCounts.GetValueOrDefault((char)value) : numberCounts.GetValueOrDefault(value);
        if (have == 0) return KeyHint.Impossible;
        if (count == 1) return KeyHint.Filled;
        if (count <= DistinguishMax && have < count) return KeyHint.Distinguishing;
        return KeyHint.None;
    }

    /// <summary>True when at least one key is <see cref="KeyHint.Distinguishing"/> (the card's amber hint line).</summary>
    public bool AnyDistinguishing { get; private set; }
}
