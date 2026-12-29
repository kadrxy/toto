using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The settings side of the Düzen tab (the pieces over the game), apart from the window so it can be checked.</summary>
public static class LayoutPick
{
    /// <summary>
    /// The settings with everything Düzen sets, and the save error or null. <c>--preview</c> (<paramref name="preview"/>) saves nothing;
    /// <paramref name="save"/> is <c>DataFolder.SaveSettings</c>. Every other field stays as it was.
    /// </summary>
    public static (AppSettings Settings, string? Error) Hud(AppSettings current, HudSetup hud, bool preview, Func<AppSettings, string?> save) =>
        Saved(current.With(hud), preview, save);

    static (AppSettings, string?) Saved(AppSettings next, bool preview, Func<AppSettings, string?> save) => (next, preview ? null : save(next));
}
