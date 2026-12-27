using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The settings side of an island design pick (Ayarlar > Tasarım), apart from the window so it can be checked.</summary>
public static class IslandDesignPick
{
    /// <summary>
    /// The settings with the pick, and the save error or null. <c>--preview</c> (<paramref name="preview"/>) saves nothing;
    /// <paramref name="save"/> is <c>DataFolder.SaveSettings</c>. Every other field stays as it was.
    /// </summary>
    public static (AppSettings Settings, string? Error) Apply(AppSettings current, IslandDesign design, bool preview, Func<AppSettings, string?> save)
    {
        var next = current with { IslandDesign = design };
        return (next, preview ? null : save(next));
    }
}
