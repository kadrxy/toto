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
/// the cursor, whether the floating island shows over the game (off by default), whether it carries its info row (F2; off by default), its design (Klasik by default), where the island and the modifier panel sit (null: their defaults), the theme (Modern), the UI scale (Auto), the font (Inter), the ambient light (on), the island and panel sizes in percent (100), how many modifiers the panel shows per row (4) and its flow (rows), the two system-wide shortcuts (null: the defaults; read through <see cref="BoundKeys"/>), whether the app keeps running in the background with a tray icon (off) and whether it starts with Windows (off), and the level panel (it shows once a level was entered): its design (Panel), its place (null: the default) and its size in percent (100).
/// </summary>
public sealed record AppSettings(DesignId Design, string? Language = null, CursorChoice Cursor = CursorChoice.Game, bool Island = false,
    bool IslandInfo = false, IslandDesign IslandDesign = IslandDesign.Classic, HudPlace? IslandPlace = null, HudPlace? PanelPlace = null,
    AppTheme Theme = AppTheme.Modern, UiScale Scale = UiScale.Auto, FontChoice Font = FontChoice.Inter, bool Ambient = true,
    int IslandSize = 100, int PanelSize = 100, int PanelPerRow = 4, PanelFlow PanelFlow = PanelFlow.Rows,
    KeyBindings? Keys = null, bool Background = false, bool StartWithWindows = false,
    LevelDesign LevelDesign = LevelDesign.Plate, HudPlace? LevelPlace = null, int LevelSize = 100)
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

    /// <summary>When each piece shows over the game (Ayarlar > Düzen; always by default), and how much of the game shows through it (in percent, 100: nothing).</summary>
    public HudWhen IslandWhen { get; init; } = HudWhen.Always;
    public HudWhen PanelWhen { get; init; } = HudWhen.Always;
    public HudWhen LevelWhen { get; init; } = HudWhen.Always;
    public HudWhen GoalWhen { get; init; } = HudWhen.Always;
    public int IslandOpacity { get; init; } = HudSize.Opaque;
    public int PanelOpacity { get; init; } = HudSize.Opaque;
    public int LevelOpacity { get; init; } = HudSize.Opaque;
    public int GoalOpacity { get; init; } = HudSize.Opaque;

    /// <summary>What the island and the level panel say (everything by default), and whether the modifiers have their names under them (they do).</summary>
    public IslandParts IslandParts { get; init; } = IslandParts.All;
    public LevelParts LevelParts { get; init; } = LevelParts.All;
    public bool PanelNames { get; init; } = true;

    /// <summary>Where the Kapsül island hangs its line with the map, and where the goal counter sits on the level panel, or off it at its own place (null: the default) and size.</summary>
    public HudSide MapSide { get; init; } = HudSide.Below;
    public HudSide GoalSide { get; init; } = HudSide.Below;
    public HudPlace? GoalPlace { get; init; }
    public int GoalSize { get; init; } = HudSize.Default;

    /// <summary>The announcement closed last (0: none): it does not show again.</summary>
    public long ClosedAnnouncement { get; init; }

    /// <summary>Everything Düzen sets, every value a valid one.</summary>
    public HudSetup Hud => new HudSetup(
        new IslandSetup(IslandDesign, IslandAt, IslandSize, IslandOpacity, IslandWhen, IslandInfo, IslandParts, MapSide),
        new PanelSetup(PanelAt, PanelShape.Of(this), PanelOpacity, PanelWhen, PanelNames),
        new LevelSetup(LevelDesign, LevelAt, LevelSize, LevelOpacity, LevelWhen, LevelParts),
        new GoalSetup(GoalSide, GoalPlace ?? HudPlace.GoalDefault, GoalSize, GoalOpacity, GoalWhen))
        .Valid();

    /// <summary>The settings with <paramref name="hud"/> for everything Düzen sets; a piece at its default place keeps following the default.</summary>
    public AppSettings With(HudSetup hud) => this with
    {
        IslandDesign = hud.Island.Design, IslandPlace = Moved(hud.Island.Place, HudPlace.IslandDefault), IslandSize = hud.Island.Size, IslandOpacity = hud.Island.Opacity,
        IslandWhen = hud.Island.When, IslandInfo = hud.Island.Info, IslandParts = hud.Island.Parts, MapSide = hud.Island.MapSide,
        PanelPlace = Moved(hud.Panel.Place, HudPlace.PanelDefault), PanelSize = hud.Panel.Shape.Size, PanelPerRow = hud.Panel.Shape.PerRow, PanelFlow = hud.Panel.Shape.Flow,
        PanelOpacity = hud.Panel.Opacity, PanelWhen = hud.Panel.When, PanelNames = hud.Panel.Names,
        LevelDesign = hud.Level.Design, LevelPlace = Moved(hud.Level.Place, HudPlace.LevelDefault), LevelSize = hud.Level.Size, LevelOpacity = hud.Level.Opacity,
        LevelWhen = hud.Level.When, LevelParts = hud.Level.Parts,
        GoalSide = hud.Goal.Side, GoalPlace = Moved(hud.Goal.Place, HudPlace.GoalDefault), GoalSize = hud.Goal.Size, GoalOpacity = hud.Goal.Opacity, GoalWhen = hud.Goal.When,
    };

    static HudPlace? Moved(HudPlace place, HudPlace stands) => place == stands ? null : place;

    /// <summary>Where the level panel sits: the saved place, else its default (right, over the bottom edge).</summary>
    public HudPlace LevelAt => LevelPlace ?? HudPlace.LevelDefault;
}
