using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The settings side of the Kısayollar tab (the three bound chords), apart from the window so it can be checked.</summary>
public static class KeysPick
{
    /// <summary>
    /// The settings with the three chords, and the save error or null. <c>--preview</c> (<paramref name="preview"/>) saves nothing;
    /// <paramref name="save"/> is <c>DataFolder.SaveSettings</c>. Every other field stays as it was.
    /// </summary>
    public static (AppSettings Settings, string? Error) Apply(AppSettings current, KeyBindings keys, bool preview, Func<AppSettings, string?> save)
    {
        var next = current with { Keys = keys };
        return (next, preview ? null : save(next));
    }
}
