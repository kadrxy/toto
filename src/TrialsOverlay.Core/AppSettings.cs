namespace TrialsOverlay.Core;

/// <summary>The window's cursor: the game's hand (the default) or the Windows cursor.</summary>
public enum CursorChoice
{
    Game,
    System,
}

/// <summary>The look of the window: Modern (the default) or the Outlast look.</summary>
public enum AppTheme
{
    Modern,
    Outlast,
}

/// <summary>The UI scale: Auto (fits the screen) or a fixed percent.</summary>
public enum UiScale
{
    Auto,
    Percent50,
    Percent75,
    Percent100,
    Percent125,
    Percent150,
}

/// <summary>The UI font.</summary>
public enum FontChoice
{
    Inter,
    SegoeUi,
    Oswald,
    CourierPrime,
    SpecialElite,
}

/// <summary>How the modifier panel fills its grid: row by row or column by column.</summary>
public enum PanelFlow
{
    Rows,
    Columns,
}

/// <summary>
/// The user's remembered settings: the design of the Canlı durum tab, the UI language (null means follow Windows),
/// the cursor, whether the floating island shows over the game (off by default), whether it carries its info row (F2; off by default), its design (Klasik by default), where the island and the modifier panel sit (null: their defaults) and whether the panel shows (on by default), the theme (Modern), the UI scale (Auto), the font (Inter), the ambient light (on), the island and panel sizes in percent (100), how many modifiers the panel shows per row (4) and its flow (rows), the two system-wide shortcuts (null: the defaults; read through <see cref="BoundKeys"/>), whether the app keeps running in the background with a tray icon (off) and whether it starts with Windows (off), and the level panel: whether it shows (on; only once a level was entered), its design (Panel), its place (null: the default) and its size in percent (100).
/// </summary>
public sealed record AppSettings(DesignId Design, string? Language = null, CursorChoice Cursor = CursorChoice.Game, bool Island = false,
    bool IslandInfo = false, IslandDesign IslandDesign = IslandDesign.Classic, HudPlace? IslandPlace = null, HudPlace? PanelPlace = null,
    bool Panel = true, AppTheme Theme = AppTheme.Modern, UiScale Scale = UiScale.Auto, FontChoice Font = FontChoice.Inter, bool Ambient = true,
    int IslandSize = 100, int PanelSize = 100, int PanelPerRow = 4, PanelFlow PanelFlow = PanelFlow.Rows,
    KeyBindings? Keys = null, bool Background = false, bool StartWithWindows = false,
    bool LevelPanel = true, LevelDesign LevelDesign = LevelDesign.Plate, HudPlace? LevelPlace = null, int LevelSize = 100)
{
    public static AppSettings Default { get; } = new(Designs.Default);

    /// <summary>The valid island and panel sizes, in percent.</summary>
    public static IReadOnlyList<int> Sizes { get; } = Array.AsReadOnly([50, 75, 100, 125, 150]);

    public static bool IsSize(int percent) => Sizes.Contains(percent);

    /// <summary>The panel shows one to eight modifiers per row.</summary>
    public static bool IsPerRow(int count) => count is >= 1 and <= 8;

    /// <summary>The system-wide shortcuts: the saved ones, else <see cref="KeyBindings.Default"/>.</summary>
    public KeyBindings BoundKeys => Keys ?? KeyBindings.Default;

    /// <summary>Where the island sits: the saved place, else its default (top centre).</summary>
    public HudPlace IslandAt => IslandPlace ?? HudPlace.IslandDefault;

    /// <summary>Where the modifier panel sits: the saved place, else its default (bottom left).</summary>
    public HudPlace PanelAt => PanelPlace ?? HudPlace.PanelDefault;

    /// <summary>Where the level panel sits: the saved place, else its default (right, over the bottom edge).</summary>
    public HudPlace LevelAt => LevelPlace ?? HudPlace.LevelDefault;
}
