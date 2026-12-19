using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>What a registered key press turned out to be.</summary>
public enum PressResult { NotOurs, Handled, Dropped }

/// <summary>
/// The island's rules for "is the game in front, and which keys does that hold", with no window in it (the host and the harness both
/// drive it): Ctrl+Shift+H, F1 and every mode key are held only while the island can show, which is a game window in front with the
/// log's scene not closed (<see cref="OverlayVisibility.ShouldShow"/>; <c>--preview</c>: always). A key that arrives after the game left
/// the front (the gap before the next tick) is dropped, whichever key it is, and every key goes back.
/// </summary>
public sealed class IslandPresence
{
    readonly IHotkeys keys;
    readonly bool preview;
    bool wantsHideKey;

    public IslandPresence(IHotkeys keys, QuickEntry quick, bool preview)
    {
        this.keys = keys;
        Quick = quick;
        this.preview = preview;
    }

    public QuickEntry Quick { get; }

    /// <summary>The user hid the island with Ctrl+Shift+H.</summary>
    public bool UserHidden { get; private set; }

    public void ShowAgain() => UserHidden = false;

    /// <summary>
    /// One tick: whether a game window is in front (<c>GameInFront</c>), whether the island is present at all (also in --preview) and
    /// whether it is shown (present and not hidden by the user); holds or releases the keys to match, quick entry included.
    /// </summary>
    public (bool GameInFront, bool Present, bool Shown) Update(string? foregroundClass, GameScene scene, TrialState state, LastTrial? last, DateTime now)
    {
        var gameInFront = OverlayVisibility.ShouldShow(foregroundClass, scene);
        var present = gameInFront || preview;
        HoldHideKey(present);
        var shown = present && !UserHidden;
        Quick.Update(shown, state, last, now);
        return (gameInFront, present, shown);
    }

    /// <summary>A registered key was pressed while <paramref name="foregroundClass"/> was in front.</summary>
    public PressResult Press(int id, DateTime now, string? foregroundClass, GameScene scene)
    {
        if (!preview && !OverlayVisibility.ShouldShow(foregroundClass, scene))
        {
            ReleaseAll();
            return PressResult.Dropped;
        }
        if (id == IslandKeys.HideId)
        {
            UserHidden = !UserHidden;
            return PressResult.Handled;
        }
        return Quick.Press(id, now, true) ? PressResult.Handled : PressResult.NotOurs;
    }

    /// <summary>Every key this island holds goes back (the hide key and quick entry's).</summary>
    public void ReleaseAll()
    {
        Quick.ReleaseAll();
        if (wantsHideKey) keys.Unregister(IslandKeys.HideId);
        wantsHideKey = false;
    }

    // Held while present, tried once per arrival, never in a loop.
    void HoldHideKey(bool want)
    {
        if (want == wantsHideKey) return;
        wantsHideKey = want;
        if (want) keys.Register(IslandKeys.HideId, IslandKeys.ModControl | IslandKeys.ModShift | IslandKeys.ModNoRepeat, IslandKeys.HideKey);
        else keys.Unregister(IslandKeys.HideId);
    }
}
