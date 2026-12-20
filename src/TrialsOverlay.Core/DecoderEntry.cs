namespace TrialsOverlay.Core;

/// <summary>
/// The state of a Decoder entry: three digit slots per box over one <see cref="SlotCursor{T}"/>, the symbols the pick
/// stations hold, and the rules for growing, picking, loading and completing (spec 2026-12-08-trial-code-designs-design.md).
/// Every mutator returns true when anything changed. Pure: no UI.
/// </summary>
public sealed class DecoderEntry
{
    readonly string?[] picked;
    SlotCursor<int?> cursor;

    public DecoderEntry(DecoderTrial trial, int boxes)
    {
        Trial = trial;
        Boxes = Math.Clamp(boxes, trial.MinParts, trial.Stations.Count);
        picked = new string?[trial.Stations.Count];
        cursor = new SlotCursor<int?>(Boxes * 3);
        cursor.Select(trial.StartBox * 3);
    }

    public DecoderTrial Trial { get; }

    public int Boxes { get; private set; }

    public int ActiveBox => cursor.Active / 3;

    public int ActiveSlot => cursor.Active % 3;

    /// <summary>The fixed or the picked symbol of a box; null (shown as a question mark) when none is picked.</summary>
    public string? SymbolOf(int box) =>
        box < 0 || box >= Trial.Stations.Count ? null : Trial.Stations[box].Symbol ?? picked[box];

    public IReadOnlyList<int?> DigitsOf(int box)
    {
        var all = cursor.Values;
        return new[] { all[box * 3], all[box * 3 + 1], all[box * 3 + 2] };
    }

    /// <summary>The code when the entry is complete, else null.</summary>
    public string? Code
    {
        get
        {
            var parts = new List<DecoderPart>();
            for (var box = 0; box < Boxes; box++)
            {
                var digits = DigitsOf(box);
                var count = digits.Count(d => d is not null);
                var symbol = SymbolOf(box);
                var fixedBox = Trial.Stations[box].Symbol is not null;
                if (fixedBox ? count != 3 : (symbol is null) != (count == 0) || (count != 0 && count != 3)) return null;
                if (symbol is not null && count == 3)
                    parts.Add(new DecoderPart(symbol, string.Concat(digits.Select(d => (char)('0' + d!.Value)))));
            }
            return parts.Count < Trial.MinParts ? null : DecoderCode.Format(Trial, parts);
        }
    }

    /// <summary>The boxes in shown order as a draft text, null when nothing is entered.</summary>
    public string? Draft
    {
        get
        {
            var boxes = new DecoderBoxDraft[Boxes];
            for (var i = 0; i < Boxes; i++) boxes[i] = new DecoderBoxDraft(SymbolOf(i), DigitsOf(i));
            return CodeDraft.FormatDecoder(Trial.TrialId, boxes);
        }
    }

    /// <summary>The digits set in the active box when the trial dims used digits, else none.</summary>
    public IReadOnlySet<int> DimmedDigits =>
        Trial.DimsUsedDigits ? DigitsOf(ActiveBox).Where(d => d is not null).Select(d => d!.Value).ToHashSet() : new HashSet<int>();

    /// <summary>The box whose picked (not fixed) symbol this is.</summary>
    public int? HolderOf(string symbol)
    {
        for (var i = 0; i < picked.Length; i++)
            if (picked[i] == symbol) return i;
        return null;
    }

    /// <summary>Grows the box count (never shrinks) up to the station count, keeping every digit, pick and the active slot.</summary>
    public bool EnsureBoxes(int count)
    {
        count = Math.Min(count, Trial.Stations.Count);
        if (count <= Boxes) return false;
        var values = cursor.Values;
        var active = cursor.Active;
        cursor = new SlotCursor<int?>(count * 3);
        cursor.Load(values.Concat(new int?[(count - Boxes) * 3]).ToArray());
        cursor.Select(active);
        Boxes = count;
        return true;
    }

    public bool PutDigit(int digit)
    {
        if (digit is < 0 or > 9) return false;
        var before = cursor.Values[cursor.Active];
        var active = cursor.Active;
        cursor.Put(digit);
        return before != digit || cursor.Active != active;
    }

    /// <summary>
    /// SlotCursor's backspace rules in entry order (the start box first, then the boxes before it), stopping at the start
    /// box's first slot: clears the active slot when set, else the last filled slot before it, and makes it active.
    /// </summary>
    public bool Backspace()
    {
        var all = cursor.Values.ToArray();
        var count = all.Length;
        var start = Trial.StartBox * 3;
        var entry = (cursor.Active - start + count) % count;
        while (entry >= 0 && all[(start + entry) % count] is null) entry--;
        if (entry < 0) return false;
        var slot = (start + entry) % count;
        all[slot] = null;
        cursor.Load(all);
        cursor.Select(slot);
        return true;
    }

    /// <summary>
    /// Makes the next box in box order active (its first empty slot, else its first slot, as <see cref="SelectBox"/>), wrapping from
    /// the last box to the first. True when the active slot changed.
    /// </summary>
    public bool NextBox()
    {
        var before = cursor.Active;
        SelectBox((ActiveBox + 1) % Boxes);
        return cursor.Active != before;
    }

    public void SelectSlot(int box, int slot)
    {
        if (box >= 0 && box < Boxes && slot is >= 0 and <= 2) cursor.Select(box * 3 + slot);
    }

    /// <summary>Selects the first empty slot of the box, else its first slot.</summary>
    public void SelectBox(int box)
    {
        if (box < 0 || box >= Boxes) return;
        var digits = DigitsOf(box);
        var slot = Array.FindIndex(digits.ToArray(), d => d is null);
        cursor.Select(box * 3 + (slot < 0 ? 0 : slot));
    }

    public bool PickSymbol(string symbol)
    {
        var stations = Trial.Stations;
        if (!stations.Any(s => s.Symbol is null && s.Choices.Contains(symbol, StringComparer.Ordinal))) return false;
        int target;
        if (!Trial.PicksInRow)
        {
            target = Array.FindIndex(stations.ToArray(), s => s.Symbol is null && s.Choices.Contains(symbol, StringComparer.Ordinal));
            if (target >= Boxes) return false;
        }
        else if (stations[ActiveBox].Symbol is null) target = ActiveBox;
        else
        {
            target = -1;
            for (var i = 0; i < Boxes; i++)
                if (stations[i].Symbol is null && picked[i] is null) { target = i; break; }
            if (target < 0) return false;
        }
        if (!stations[target].Choices.Contains(symbol, StringComparer.Ordinal) || picked[target] == symbol) return false;
        for (var i = 0; i < picked.Length; i++)
            if (picked[i] == symbol) picked[i] = null;
        picked[target] = symbol;
        if (target != ActiveBox || !Trial.PicksInRow) SelectBox(target);
        return true;
    }

    public bool Load(string? code)
    {
        var before = Snapshot();
        if (code is null || !DecoderCode.TryParse(Trial.TrialId, code, out var value)) EmptyAll();
        else
        {
            EnsureBoxes(value.Parts.Count);
            EmptyAll();
            var pickBoxes = Enumerable.Range(0, Trial.Stations.Count).Where(i => Trial.Stations[i].Symbol is null).ToList();
            var next = 0;
            foreach (var part in value.Parts)
            {
                var box = Array.FindIndex(Trial.Stations.ToArray(), s => s.Symbol == part.Symbol);
                if (box < 0)
                {
                    if (next >= pickBoxes.Count) continue;
                    box = pickBoxes[next++];
                    picked[box] = part.Symbol;
                }
                SetDigits(box, part.Digits.Select(c => (int?)(c - '0')).ToArray());
            }
        }
        SelectFirstIncomplete();
        return Snapshot() != before;
    }

    public bool LoadDraft(string? draft)
    {
        var before = Snapshot();
        if (draft is null || !CodeDraft.TryParseDecoder(Trial.TrialId, draft, out var boxes)) EmptyAll();
        else
        {
            EnsureBoxes(boxes.Length);
            EmptyAll();
            for (var i = 0; i < boxes.Length; i++)
            {
                if (Trial.Stations[i].Symbol is null) picked[i] = boxes[i].Symbol;
                SetDigits(i, boxes[i].Digits);
            }
        }
        SelectFirstIncomplete();
        return Snapshot() != before;
    }

    /// <summary>Empties every digit and pick, keeps the box count and goes back to the start box.</summary>
    public bool Clear()
    {
        var before = Snapshot();
        EmptyAll();
        cursor.Select(Trial.StartBox * 3);
        return Snapshot() != before;
    }

    string Snapshot() => Boxes + "|" + cursor.Active + "|" + string.Join(",", picked) + "|" + string.Join(",", cursor.Values);

    void EmptyAll()
    {
        cursor.Load(null);
        Array.Clear(picked);
    }

    void SetDigits(int box, IReadOnlyList<int?> digits)
    {
        var all = cursor.Values.ToArray();
        for (var d = 0; d < 3; d++) all[box * 3 + d] = digits[d];
        cursor.Load(all);
    }

    void SelectFirstIncomplete()
    {
        var all = cursor.Values;
        var start = Trial.StartBox * 3;
        for (var k = 0; k < all.Count; k++)
        {
            var index = (start + k) % all.Count;
            if (all[index] is null) { cursor.Select(index); return; }
        }
        cursor.Select(start);
    }
}
