namespace TrialsOverlay.Core;

/// <summary>The window's cursor: the game's hand (the default) or the Windows cursor.</summary>
public enum CursorChoice
{
    Game,
    System,
}

/// <summary>
/// The user's remembered settings: the design of the Canlı durum tab, the UI language (null means follow Windows),
/// the cursor, whether the floating island shows over the game (off by default) and whether it carries its info row (F2; off by default) and its design (Klasik by default).
/// </summary>
public sealed record AppSettings(DesignId Design, string? Language = null, CursorChoice Cursor = CursorChoice.Game, bool Island = false,
    bool IslandInfo = false, IslandDesign IslandDesign = IslandDesign.Classic)
{
    public static AppSettings Default { get; } = new(Designs.Default);
}
