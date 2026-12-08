namespace TrialsOverlay.Core;

/// <summary>The window's cursor: the game's hand (the default) or the Windows cursor.</summary>
public enum CursorChoice
{
    Game,
    System,
}

/// <summary>
/// The user's remembered settings: the design of the Canlı durum tab, the UI language (null means follow Windows)
/// and the cursor.
/// </summary>
public sealed record AppSettings(DesignId Design, string? Language = null, CursorChoice Cursor = CursorChoice.Game)
{
    public static AppSettings Default { get; } = new(Designs.Default);
}
