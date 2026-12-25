using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>What a registered key press turned out to be.</summary>
public enum PressResult { NotOurs, Handled, Dropped }

/// <summary>
/// The island's rules for "is the game in front, and which keys does that hold", with no window in it (the host and the harness both
/// drive it): the hide key, the info key, the quick key and every mode key are held only while the island can show, which is a game window in front with the
/// log's scene not closed (<see cref="OverlayVisibility.ShouldShow"/>; <c>--preview</c>: always). A key that arrives after the game left
/// the front (the gap before the next tick) is dropped, whichever key it is, and every key goes back.
/// </summary>
public sealed class IslandPresence
{
    readonly IHotkeys keys;
    readonly bool preview;
    readonly Func<bool, string?>? saveInfo;
    bool wantsHideKey;
    bool paused;
    KeyBindings bound = KeyBindings.Default;

    /// <param name="info">The info row's setting at the start (the info key toggles it).</param>
    /// <param name="saveInfo">Saves the setting after the info key toggled it (its error is ignored: the pick stays for the run); null saves nothing.</param>
    public IslandPresence(IHotkeys keys, QuickEntry quick, bool preview, bool info = false, Func<bool, string?>? saveInfo = null)
    {
        this.keys = keys;
        Quick = quick;
        this.preview = preview;
        Info = info;
        this.saveInfo = saveInfo;
    }

    public QuickEntry Quick { get; }

    /// <summary>The bound chords; <see cref="KeyBindings.Default"/> until <see cref="SetKeys"/>.</summary>
    public KeyBindings Keys => bound;

    /// <summary>
    /// True while a shortcut is being captured: every key goes back at once; while paused <see cref="Update"/> holds nothing and <see cref="Press"/> returns
    /// <see cref="PressResult.Dropped"/> (a press already queued must not toggle the island). The returned <c>Shown</c> is unchanged: a paused island still draws.
    /// </summary>
    public bool Paused
    {
        get => paused;
        set
        {
            if (paused == value) return;
            paused = value;
            if (value) ReleaseAll();
        }
    }

    /// <summary>
    /// The three chords change. Every held hide or info key whose chord changed goes back first, then quick entry takes its new chord, then the changed hide and info
    /// chords are registered, each once (a refused one is not retried until that key is next held). The order matters: a chord may move between ids, and the system
    /// refuses a keystroke another id still holds.
    /// </summary>
    public void SetKeys(KeyBindings value)
    {
        var old = bound;
        bound = value;
        var hide = wantsHideKey && old.Hide != value.Hide;
        var info = wantsHideKey && old.Info != value.Info;
        if (hide) keys.Unregister(IslandKeys.HideId);
        if (info) keys.Unregister(IslandKeys.InfoId);
        Quick.SetOpenKey(value.Quick);
        if (hide) Hold(IslandKeys.HideId, value.Hide);
        if (info) Hold(IslandKeys.InfoId, value.Info);
    }

    /// <summary>The island's info row is on (the info key toggles it).</summary>
    public bool Info { get; private set; }

    /// <summary>The kind of card the island draws now (null: nothing); the host sets it after each draw. The info key is blind, so does nothing, unless <see cref="IslandKeys.InfoRowVisible"/>.</summary>
    public IslandKind? Drawn { get; set; }

    /// <summary>The user hid the island with the hide key.</summary>
    public bool UserHidden { get; private set; }

    /// <summary>
    /// One tick: whether a game window is in front (<c>GameInFront</c>), whether the island is present at all (also in --preview) and
    /// whether it is shown (present and not hidden by the user); holds or releases the keys to match, quick entry included.
    /// </summary>
    public (bool GameInFront, bool Present, bool Shown) Update(string? foregroundClass, GameScene scene, TrialState state, LastTrial? last, DateTime now)
    {
        var gameInFront = OverlayVisibility.ShouldShow(foregroundClass, scene);
        var present = gameInFront || preview;
        HoldHideKey(present && !Paused);
        var shown = present && !UserHidden;
        Quick.Update(shown && !Paused, state, last, now);
        return (gameInFront, present, shown);
    }

    /// <summary>A registered key was pressed while <paramref name="foregroundClass"/> was in front.</summary>
    public PressResult Press(int id, DateTime now, string? foregroundClass, GameScene scene)
    {
        if (Paused) return PressResult.Dropped;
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
            // Hidden by the user, nothing drawn, quick entry open or the start card: no info row to see, so the setting must not flip (and save) blind.
            if (UserHidden || !IslandKeys.InfoRowVisible(Drawn)) return PressResult.Handled;
            Info = !Info;
            saveInfo?.Invoke(Info);
            return PressResult.Handled;
        }
        return Quick.Press(id, now, true) ? PressResult.Handled : PressResult.NotOurs;
    }

    /// <summary>Every key this island holds goes back (the hide key, the info key and quick entry's).</summary>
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

    /// <summary>Registers a chord under an id (tried once; a refused one is the caller's to leave).</summary>
    void Hold(int id, KeyChord chord) => keys.Register(id, chord.Modifiers, chord.Key);

    // Held while present, tried once per arrival, never in a loop. The info key has the hide key's life: a taken one does nothing and is not retried.
    void HoldHideKey(bool want)
    {
        if (want == wantsHideKey) return;
        wantsHideKey = want;
        if (want)
        {
            Hold(IslandKeys.HideId, bound.Hide);
            Hold(IslandKeys.InfoId, bound.Info);
        }
        else
        {
            keys.Unregister(IslandKeys.HideId);
            keys.Unregister(IslandKeys.InfoId);
        }
    }
}
