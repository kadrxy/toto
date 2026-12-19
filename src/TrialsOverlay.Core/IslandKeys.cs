namespace TrialsOverlay.Core;

/// <summary>
/// The island's system-wide hotkeys: ids and keys. Ctrl+Shift+H hides the island, F1 opens quick entry, and while the mode is open
/// the format's keys are registered under <c>0x100 + virtual key</c>. Every quick key is plain (no modifier but no-repeat).
/// </summary>
public static class IslandKeys
{
    public const uint ModControl = 0x2;
    public const uint ModShift = 0x4;
    public const uint ModNoRepeat = 0x4000;

    /// <summary>Ctrl+Shift+H hides and shows the island while the game is in front.</summary>
    public const int HideId = 1;
    public const uint HideKey = 0x48;

    /// <summary>F1 opens and closes quick entry while the island shows a code to type.</summary>
    public const int OpenId = 2;
    public const uint OpenKey = 0x70;
    public const string OpenKeyName = "F1";

    public const uint Back = 0x08, Enter = 0x0D, Escape = 0x1B, Space = 0x20;

    const int ModeIdBase = 0x100;

    /// <summary>The id a mode key is registered under: never one of the fixed ids above.</summary>
    public static int IdOf(uint virtualKey) => ModeIdBase + (int)virtualKey;

    /// <summary>The virtual key a mode id stands for, or null for a fixed id.</summary>
    public static uint? KeyOf(int id) => id >= ModeIdBase ? (uint)(id - ModeIdBase) : null;

    /// <summary>
    /// The keys quick entry takes while it is open, each followed by Back, Enter and Esc: the format's own keys (a Murder or fixed-symbol Decoder
    /// code takes digits; Broadcast the letters A-O and the digits 1-5; free text letters, digits and Space) or, for a REF number, digits.
    /// A trial that needs clicks to finish a code (Beguile, Win the Truth, the no-code panel, a Decoder with a symbol pick) has none.
    /// </summary>
    public static IReadOnlyList<uint> ModeKeys(QuickKind kind, string trialId)
    {
        var keys = new List<uint>();
        if (kind == QuickKind.Ref) AddDigits(keys);
        else if (!QuickRules.TypesAlone(trialId)) return Array.Empty<uint>();
        else
            switch (PuzzleCatalog.For(trialId))
            {
                case PuzzleFormat.Murder or PuzzleFormat.Decoder:
                    AddDigits(keys);
                    break;
                case PuzzleFormat.Broadcast:
                    AddRange(keys, 0x41, 15);
                    AddRange(keys, 0x31, 5);
                    AddRange(keys, 0x61, 5);
                    break;
                case PuzzleFormat.FreeText:
                    AddRange(keys, 0x41, 26);
                    AddDigits(keys);
                    keys.Add(Space);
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
