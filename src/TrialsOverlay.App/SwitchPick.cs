using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The settings side of the Genel page's switches (Kapatınca arka planda çalışsın, Windows açılınca başlasın), apart from the window so it can
/// be checked.
/// </summary>
public static class SwitchPick
{
    /// <summary>
    /// The settings with the background switch, and the save error or null. <c>--preview</c> (<paramref name="preview"/>) saves nothing;
    /// <paramref name="save"/> is <c>DataFolder.SaveSettings</c>. Every other field stays as it was.
    /// </summary>
    public static (AppSettings Settings, string? Error) Background(AppSettings current, bool on, bool preview, Func<AppSettings, string?> save) =>
        Saved(current with { Background = on }, preview, save);

    /// <summary>
    /// The settings with the start with Windows switch, saved by <see cref="Background"/>'s rule; after a save that worked (never in
    /// <c>--preview</c>) the Run value is brought in line: <paramref name="apply"/> (<c>StartupEntry.Apply</c> on the running exe) gets the
    /// switch. A failed save leaves the Run value alone. The save error, else the Run value's, or null.
    /// </summary>
    public static (AppSettings Settings, string? Error) Startup(AppSettings current, bool on, bool preview, Func<AppSettings, string?> save,
        Func<bool, string?> apply)
    {
        var (next, error) = Saved(current with { StartWithWindows = on }, preview, save);
        return (next, preview || error is not null ? error : apply(on));
    }

    static (AppSettings, string?) Saved(AppSettings next, bool preview, Func<AppSettings, string?> save) => (next, preview ? null : save(next));
}
