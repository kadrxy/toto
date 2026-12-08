namespace TrialsOverlay.Core;

/// <summary>One slot of the broadcast entry: a letter, a number, or both (never neither).</summary>
public readonly record struct BroadcastSlot(char? Letter, int? Number)
{
    public bool IsComplete => Letter is not null && Number is not null;
}

/// <summary>
/// The broadcast code entry as a notepad: up to three slots, filled with letters and numbers in any order as the
/// player finds them. A number joins the first slot whose letter is of its row, a letter the first slot whose number
/// is of its row. Every method that changes state returns true.
/// </summary>
public sealed class BroadcastNotes
{
    const int MaxSlots = 3;

    readonly List<BroadcastSlot> slots = new();
    // Each part entered that still exists, oldest first: (true, letter) or (false, number).
    readonly List<(bool IsLetter, int Value)> history = new();

    public IReadOnlyList<BroadcastSlot> Entries => slots;

    /// <summary>The code when there are three complete slots, else null.</summary>
    public string? Code => slots.Count == MaxSlots && slots.All(s => s.IsComplete)
        ? BroadcastCode.Format(slots.Select(s => new BroadcastPair(s.Letter!.Value, s.Number!.Value)).ToArray())
        : null;

    /// <summary>The slot the cursor bar sits on: the first incomplete one, else the next new slot, else -1.</summary>
    public int CursorSlot
    {
        get
        {
            for (var i = 0; i < slots.Count; i++) if (!slots[i].IsComplete) return i;
            return slots.Count < MaxSlots ? slots.Count : -1;
        }
    }

    public bool IsUsed(bool isLetter, int value) =>
        slots.Any(s => isLetter ? s.Letter == (char)value : s.Number == value);

    /// <summary>False only when pressing the key would do nothing.</summary>
    public bool CanPress(bool isLetter, int value) =>
        IsUsed(isLetter, value) || FindSlot(isLetter, value) >= 0 || slots.Count < MaxSlots;

    public bool PressLetter(char letter) => Press(true, letter);

    public bool PressNumber(int number) => Press(false, number);

    /// <summary>Column 1-5 of the most recently entered letter that has no number yet; false when there is none.</summary>
    public bool PressColumn(int column)
    {
        if (column < 1 || column > 5) return false;
        for (var h = history.Count - 1; h >= 0; h--)
        {
            if (!history[h].IsLetter) continue;
            var letter = (char)history[h].Value;
            var open = slots.Any(s => s.Letter == letter && s.Number is null);
            if (open) return PressNumber(BroadcastCode.RowOf(letter) * 10 + column);
        }
        return false;
    }

    /// <summary>Undoes the most recent part entered that still exists.</summary>
    public bool Backspace()
    {
        if (history.Count == 0) return false;
        var (isLetter, value) = history[^1];
        Remove(isLetter, value);
        return true;
    }

    /// <summary>The slots as a draft text (<see cref="CodeDraft.FormatBroadcast"/>), null when there is none.</summary>
    public string? Draft => CodeDraft.FormatBroadcast(slots);

    /// <summary>A code that parses gives three complete slots; anything else gives none.</summary>
    public bool Load(string? code) =>
        Replace(BroadcastCode.TryParse(code, out var parsed) ? parsed.Select(p => new BroadcastSlot(p.Letter, p.Number)).ToArray() : null);

    /// <summary>
    /// A draft text (<see cref="CodeDraft.TryParseBroadcast"/>) gives its slots in that order; anything else gives none.
    /// </summary>
    public bool LoadDraft(string? draft) => Replace(CodeDraft.TryParseBroadcast(draft, out var parsed) ? parsed : null);

    public bool Clear() => Load(null);

    // The undo history of loaded slots is each slot's letter, then its number, slot by slot.
    bool Replace(IReadOnlyList<BroadcastSlot>? loaded)
    {
        var before = Snapshot();
        slots.Clear();
        history.Clear();
        foreach (var slot in loaded ?? Array.Empty<BroadcastSlot>())
        {
            slots.Add(slot);
            if (slot.Letter is { } letter) history.Add((true, letter));
            if (slot.Number is { } number) history.Add((false, number));
        }
        return Snapshot() != before;
    }

    bool Press(bool isLetter, int value)
    {
        if (isLetter ? BroadcastCode.RowOf((char)value) < 0 : value < 1 || value > 25 || value % 10 is < 1 or > 5) return false;
        if (IsUsed(isLetter, value)) { Remove(isLetter, value); return true; }
        var index = FindSlot(isLetter, value);
        if (index >= 0)
        {
            var s = slots[index];
            slots[index] = isLetter ? s with { Letter = (char)value } : s with { Number = value };
        }
        else if (slots.Count < MaxSlots)
        {
            slots.Add(isLetter ? new BroadcastSlot((char)value, null) : new BroadcastSlot(null, value));
        }
        else return false;
        history.Add((isLetter, value));
        return true;
    }

    // The first slot the part can complete: a letter's slot has a number of its row and no letter, and mirrored.
    int FindSlot(bool isLetter, int value)
    {
        for (var i = 0; i < slots.Count; i++)
        {
            var s = slots[i];
            if (isLetter)
            {
                if (s.Letter is null && s.Number is { } n && n / 10 == BroadcastCode.RowOf((char)value)) return i;
            }
            else if (s.Number is null && s.Letter is { } l && BroadcastCode.RowOf(l) == value / 10) return i;
        }
        return -1;
    }

    void Remove(bool isLetter, int value)
    {
        var index = slots.FindIndex(s => isLetter ? s.Letter == (char)value : s.Number == value);
        var slot = slots[index];
        slot = isLetter ? slot with { Letter = null } : slot with { Number = null };
        if (slot.Letter is null && slot.Number is null) slots.RemoveAt(index);
        else slots[index] = slot;
        history.Remove((isLetter, value));
    }

    string Snapshot() =>
        string.Join('|', slots.Select(s => $"{s.Letter}{s.Number}")) + "#" + string.Join(',', history);
}
