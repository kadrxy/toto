using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>What a registered key press turned out to be.</summary>
public enum PressResult { NotOurs, Handled, Dropped }

/// <summary>
/// The island's rules for "is the game in front, and which keys does that hold", with no window in it (the host and the harness both
/// drive it): Ctrl+Shift+H, F2 (the info row), F1 and every mode key are held only while the island can show, which is a game window in front with the
/// log's scene not closed (<see cref="OverlayVisibility.ShouldShow"/>; <c>--preview</c>: always). A key that arrives after the game left
/// the front (the gap before the next tick) is dropped, whichever key it is, and every key goes back.
/// </summary>
public sealed class IslandPresence
{
    readonly IHotkeys keys;
    readonly bool preview;
    readonly Func<bool, string?>? saveInfo;
    bool wantsHideKey;

    /// <param name="info">The info row's setting at the start (F2 toggles it).</param>
    /// <param name="saveInfo">Saves the setting after F2 toggled it (its error is ignored: the pick stays for the run); null saves nothing.</param>
    public IslandPresence(IHotkeys keys, QuickEntry quick, bool preview, bool info = false, Func<bool, string?>? saveInfo = null)
    {
        this.keys = keys;
        Quick = quick;
        this.preview = preview;
        Info = info;
        this.saveInfo = saveInfo;
    }

    public QuickEntry Quick { get; }

    /// <summary>The island's info row is on (F2 toggles it).</summary>
    public bool Info { get; private set; }

    /// <summary>The kind of card the island draws now (null: nothing); the host sets it after each draw. F2 is blind, so does nothing, unless <see cref="IslandKeys.InfoRowVisible"/>.</summary>
    public IslandKind? Drawn { get; set; }

    /// <summary>The user hid the island with Ctrl+Shift+H.</summary>
    public bool UserHidden { get; private set; }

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
        if (id == IslandKeys.InfoId)
        {
            // Hidden by the user, nothing drawn, or quick entry open: no info row to see, so the setting must not flip (and save) blind.
            if (UserHidden || !IslandKeys.InfoRowVisible(Drawn)) return PressResult.Handled;
            Info = !Info;
            saveInfo?.Invoke(Info);
            return PressResult.Handled;
        }
        return Quick.Press(id, now, true) ? PressResult.Handled : PressResult.NotOurs;
    }

    /// <summary>Every key this island holds goes back (the hide key, F2 and quick entry's).</summary>
    public void ReleaseAll()
    {
        Quick.ReleaseAll();
        if (wantsHideKey)
        {
            keys.Unregister(IslandKeys.HideId);
            keys.Unregister(IslandKeys.InfoId);
        }
        wantsHideKey = false;
    }

    // Held while present, tried once per arrival, never in a loop. F2 has the hide key's life: a taken F2 does nothing and is not retried.
    void HoldHideKey(bool want)
    {
        if (want == wantsHideKey) return;
        wantsHideKey = want;
        if (want)
        {
            keys.Register(IslandKeys.HideId, IslandKeys.ModControl | IslandKeys.ModShift | IslandKeys.ModNoRepeat, IslandKeys.HideKey);
            keys.Register(IslandKeys.InfoId, IslandKeys.ModNoRepeat, IslandKeys.InfoKey);
        }
        else
        {
            keys.Unregister(IslandKeys.HideId);
            keys.Unregister(IslandKeys.InfoId);
        }
    }
}
