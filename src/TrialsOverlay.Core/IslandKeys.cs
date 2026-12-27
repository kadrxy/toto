namespace TrialsOverlay.Core;

/// <summary>
/// The island's system-wide hotkey ids and modifier flags. The two bound chords (hide the island, toggle its info row) live in
/// <see cref="KeyBindings"/>.
/// </summary>
public static class IslandKeys
{
    public const uint ModAlt = 0x1;
    public const uint ModControl = 0x2;
    public const uint ModShift = 0x4;
    public const uint ModNoRepeat = 0x4000;

    /// <summary>The hide key's id: it hides and shows the island while the game is in front.</summary>
    public const int HideId = 1;

    /// <summary>The info key's id: it shows and hides the island's info row (the trial's map, difficulty and result); held exactly while <see cref="HideId"/> is.</summary>
    public const int InfoId = 3;

    /// <summary>The id the Kısayollar page's probe registers under, on the main window's handle.</summary>
    public const int ProbeId = 4;

    /// <summary>
    /// Whether the info key has a row to show or hide: only while the island draws a card that carries one (not with no model, not the
    /// Start card, which already draws the map and the difficulty).
    /// </summary>
    public static bool InfoRowVisible(IslandKind? drawn) => drawn is not null and not IslandKind.Start;
}
