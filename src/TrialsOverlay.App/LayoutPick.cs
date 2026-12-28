using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The settings side of the Düzen tab (the two places, the panel's switch, the two sizes, per row and direction), apart from the window so it can be checked.</summary>
public static class LayoutPick
{
    /// <summary>
    /// The settings with both places, and the save error or null. <c>--preview</c> (<paramref name="preview"/>) saves nothing;
    /// <paramref name="save"/> is <c>DataFolder.SaveSettings</c>. Every other field stays as it was.
    /// </summary>
    public static (AppSettings Settings, string? Error) Places(AppSettings current, HudPlace island, HudPlace panel, bool preview,
        Func<AppSettings, string?> save) =>
        Saved(current with { IslandPlace = island, PanelPlace = panel }, preview, save);

    /// <summary>The settings with the panel's switch, and the save error or null; the same rules.</summary>
    public static (AppSettings Settings, string? Error) Panel(AppSettings current, bool on, bool preview, Func<AppSettings, string?> save) =>
        Saved(current with { Panel = on }, preview, save);

    /// <summary>The settings with the island's size step, and the save error or null; the same rules.</summary>
    public static (AppSettings Settings, string? Error) IslandSize(AppSettings current, int size, bool preview, Func<AppSettings, string?> save) =>
        Saved(current with { IslandSize = size }, preview, save);

    /// <summary>The settings with the panel's shape (size, per row, direction), and the save error or null; the same rules.</summary>
    public static (AppSettings Settings, string? Error) Shape(AppSettings current, PanelShape shape, bool preview, Func<AppSettings, string?> save) =>
        Saved(current with { PanelSize = shape.Size, PanelPerRow = shape.PerRow, PanelFlow = shape.Flow }, preview, save);

    /// <summary>The settings with the level panel's switch, and the save error or null; the same rules.</summary>
    public static (AppSettings Settings, string? Error) LevelShown(AppSettings current, bool on, bool preview, Func<AppSettings, string?> save) =>
        Saved(current with { LevelPanel = on }, preview, save);

    /// <summary>The settings with the level panel's look (Tasarım), and the save error or null; the same rules.</summary>
    public static (AppSettings Settings, string? Error) LevelLook(AppSettings current, LevelDesign design, bool preview, Func<AppSettings, string?> save) =>
        Saved(current with { LevelDesign = design }, preview, save);

    /// <summary>The settings with the level panel's place, and the save error or null; the same rules.</summary>
    public static (AppSettings Settings, string? Error) LevelPlace(AppSettings current, HudPlace place, bool preview, Func<AppSettings, string?> save) =>
        Saved(current with { LevelPlace = place }, preview, save);

    /// <summary>The settings with the level panel's size step, and the save error or null; the same rules.</summary>
    public static (AppSettings Settings, string? Error) LevelSize(AppSettings current, int size, bool preview, Func<AppSettings, string?> save) =>
        Saved(current with { LevelSize = size }, preview, save);

    static (AppSettings, string?) Saved(AppSettings next, bool preview, Func<AppSettings, string?> save) => (next, preview ? null : save(next));
}
