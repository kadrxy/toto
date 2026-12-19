using System.Windows.Input;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Quick entry (spec "Quick entry"): while the game is in front and the island shows a code to type (or a REF: the end screen of
/// a seedless run, or the lobby a seedless last trial), F1 opens a short mode that registers the format's keys as system-wide
/// hotkeys through <see cref="IHotkeys"/> and feeds each press into the same code-section path a window key takes. It reads no
/// keyboard state (every key goes in with no modifier), moves no focus and sends nothing to the game. Esc, a save, 8 seconds
/// without a key, a change of run or the island hiding close it, and every key the mode registered goes back at once. F1 itself
/// is held only while the mode could be opened.
/// </summary>
public sealed class QuickEntry : IDisposable
{
    readonly IHotkeys keys;
    readonly LiveView live;
    readonly List<int> modeIds = new();

    QuickContext? context;     // what F1 is held for (null: nothing to type)
    bool openHeld;
    bool openTried;            // F1 was tried in this context: a failed try is not repeated (R7)
    QuickContext? mode;        // the open mode's context (null: closed)
    bool keysTaken;
    DateTime lastKeyAt;

    public QuickEntry(IHotkeys keys, LiveView live)
    {
        this.keys = keys;
        this.live = live;
        live.CodeSaved += OnSaved;
    }

    /// <summary>What the island draws for the open mode; null while it is closed.</summary>
    public QuickView? View => mode is { } m ? new QuickView(m.Kind, keysTaken, live.Ref.Text, live.Ref.ShowsInvalid) : null;

    /// <summary>True while F1 is registered (the island then shows its keycap).</summary>
    public bool OpenKeyHeld => openHeld;

    /// <summary>Raised when what <see cref="View"/> shows changed without the code section saying so (a REF digit, the mode opening or closing).</summary>
    public event Action? Changed;

    /// <summary>
    /// One tick. <paramref name="islandShown"/> is true while the island is drawn (the game in front, not hidden by the user, the
    /// gate open). The mode closes when its context is gone or another, or after <see cref="QuickRules.Idle"/>; F1 follows the context.
    /// </summary>
    public void Update(bool islandShown, TrialState state, LastTrial? last, DateTime now)
    {
        var next = islandShown ? QuickRules.Eligible(state, live.Snapshot, last) : null;
        // A REF mode whose field the window closed (the end screen gave way to the lobby: the same run, now the last trial) is over.
        if (mode is not null && (next is null || next != mode || QuickRules.Expired(lastKeyAt, now) || (mode.Kind == QuickKind.Ref && !live.Ref.IsOpen))) Close();
        if (next != context)
        {
            ReleaseOpenKey();
            context = next;
            openTried = false;
        }
        if (context is not null && !openHeld && !openTried)
        {
            openTried = true;
            openHeld = keys.Register(IslandKeys.OpenId, IslandKeys.ModNoRepeat, IslandKeys.OpenKey);
        }
    }

    /// <summary>A registered key was pressed. True when it was this mode's (or F1's).</summary>
    public bool Press(int id, DateTime now, bool gameInFront)
    {
        // A press that arrives after the game left the front (the gap before the next tick) is not ours: the keys go back, the key is dropped.
        if (!gameInFront)
        {
            ReleaseAll();
            return false;
        }
        if (id == IslandKeys.OpenId)
        {
            if (!openHeld) return false;
            if (mode is not null) Close();
            else if (context is not null) Open(context, now);
            return true;
        }
        if (mode is null || IslandKeys.KeyOf(id) is not { } virtualKey || !modeIds.Contains(id)) return false;
        lastKeyAt = now;
        if (virtualKey == IslandKeys.Escape)
        {
            Close();
            return true;
        }
        var key = KeyInterop.KeyFromVirtualKey((int)virtualKey);
        if (mode.Kind == QuickKind.Ref)
        {
            live.Ref.HandleKey(key, ModifierKeys.None);
            if (!live.Ref.IsOpen) Close();
        }
        else live.HandleQuickKey(key);
        Changed?.Invoke();
        return true;
    }

    /// <summary>The island is going away (switch off, gate closed, app exit): the mode closes and F1 goes back.</summary>
    public void ReleaseAll()
    {
        Close();
        ReleaseOpenKey();
        context = null;
        openTried = false;
    }

    public void Dispose()
    {
        live.CodeSaved -= OnSaved;
        ReleaseAll();
    }

    void Open(QuickContext target, DateTime now)
    {
        if (target.Kind == QuickKind.Ref && !live.OpenRef()) return;
        // An unaccepted REF field of the window would take the code's keys while the island shows the code slots.
        if (target.Kind == QuickKind.Code && live.Ref.IsOpen) live.Ref.Close();
        mode = target;
        lastKeyAt = now;
        keysTaken = false;
        foreach (var virtualKey in IslandKeys.ModeKeys(target.Kind, target.TrialId))
        {
            var id = IslandKeys.IdOf(virtualKey);
            // A key another app holds is noted once; the rest stay registered and nothing retries.
            if (keys.Register(id, IslandKeys.ModNoRepeat, virtualKey)) modeIds.Add(id);
            else keysTaken = true;
        }
        Changed?.Invoke();
    }

    // Every mode key goes back at once; a REF field that was not accepted closes with the mode (the typed code draft stays).
    void Close()
    {
        if (mode is null) return;
        foreach (var id in modeIds) keys.Unregister(id);
        modeIds.Clear();
        var kind = mode.Kind;
        mode = null;
        keysTaken = false;
        if (kind == QuickKind.Ref && live.Ref.IsOpen) live.Ref.Close();
        Changed?.Invoke();
    }

    void ReleaseOpenKey()
    {
        if (!openHeld) return;
        keys.Unregister(IslandKeys.OpenId);
        openHeld = false;
    }

    void OnSaved(AnswerEntry entry) => Close();
}
