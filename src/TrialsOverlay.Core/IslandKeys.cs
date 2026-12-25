namespace TrialsOverlay.Core;

/// <summary>
/// The island's system-wide hotkey ids and modifier flags. The three bound chords (hide the island, toggle its info row, open quick entry) live in
/// <see cref="KeyBindings"/>; while the quick mode is open the format's keys are registered under <c>0x100 + virtual key</c>.
/// Every mode key is plain (no modifier but no-repeat).
/// </summary>
public static class IslandKeys
{
    public const uint ModAlt = 0x1;
    public const uint ModControl = 0x2;
    public const uint ModShift = 0x4;
    public const uint ModNoRepeat = 0x4000;

    /// <summary>The hide key's id: it hides and shows the island while the game is in front.</summary>
    public const int HideId = 1;

    /// <summary>The quick key's id: it opens and closes quick entry while the island shows a code to type.</summary>
    public const int OpenId = 2;

    /// <summary>The info key's id: it shows and hides the island's info row (the trial's map, difficulty and result); held exactly while <see cref="HideId"/> is.</summary>
    public const int InfoId = 3;

    /// <summary>The id the Kısayollar page's probe registers under, on the main window's handle.</summary>
    public const int ProbeId = 4;

    /// <summary>
    /// Whether the info key has a row to show or hide: only while the island draws a card that carries one (not with no model, not Entry or
    /// RefEntry, not the Start card, which already draws the map and the difficulty).
    /// </summary>
    public static bool InfoRowVisible(IslandKind? drawn) => drawn is not null and not (IslandKind.Entry or IslandKind.RefEntry or IslandKind.Start);

    public const uint Back = 0x08, Tab = 0x09, Enter = 0x0D, Escape = 0x1B, Space = 0x20;

    const int ModeIdBase = 0x100;

    /// <summary>The id a mode key is registered under: never one of the fixed ids above.</summary>
    public static int IdOf(uint virtualKey) => ModeIdBase + (int)virtualKey;

    /// <summary>The virtual key a mode id stands for, or null for a fixed id.</summary>
    public static uint? KeyOf(int id) => id >= ModeIdBase ? (uint)(id - ModeIdBase) : null;

    /// <summary>
    /// The keys quick entry takes while it is open, each followed by Back, Enter and Esc: the format's own keys (a Murder or fixed-symbol Decoder
    /// code takes digits, a Decoder also Tab; Broadcast the letters A-O and the digits 1-5) or, for a REF number, digits.
    /// A trial that needs clicks to finish a code (Beguile, Win the Truth, the no-code and soon panels, a Decoder with a symbol pick) has none.
    /// </summary>
    public static IReadOnlyList<uint> ModeKeys(QuickKind kind, string trialId)
    {
        var keys = new List<uint>();
        if (kind == QuickKind.Ref) AddDigits(keys);
        else if (!QuickRules.TypesAlone(trialId)) return Array.Empty<uint>();
        else
            switch (PuzzleCatalog.For(trialId))
            {
                case PuzzleFormat.Murder:
                    AddDigits(keys);
                    break;
                case PuzzleFormat.Decoder:
                    // Tab moves to the next box (the entry's own cursor move).
                    AddDigits(keys);
                    keys.Add(Tab);
                    break;
                case PuzzleFormat.Broadcast:
                    AddRange(keys, 0x41, 15);
                    AddRange(keys, 0x31, 5);
                    AddRange(keys, 0x61, 5);
                    break;
                default:
                    return Array.Empty<uint>();
            }
        keys.Add(Back);
        keys.Add(Enter);
        keys.Add(Escape);
        return keys;
    }

    static void AddDigits(List<uint> keys)
    {
        AddRange(keys, 0x30, 10);
        AddRange(keys, 0x60, 10);
    }

    static void AddRange(List<uint> keys, uint first, int count)
    {
        for (var i = 0; i < count; i++) keys.Add(first + (uint)i);
    }
}
