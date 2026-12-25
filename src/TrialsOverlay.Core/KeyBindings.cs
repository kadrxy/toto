namespace TrialsOverlay.Core;

/// <summary>The three system-wide shortcuts.</summary>
public enum KeyAction
{
    Hide,
    Info,
    Quick,
}

/// <summary>The verdict on a chord picked for an action: Ok (save it), Same (already bound to this action), NeedsTwo, Reserved, InUse (another action has it) or Taken (another program has it).</summary>
public enum KeyVerdict
{
    Ok,
    Same,
    NeedsTwo,
    Reserved,
    InUse,
    Taken,
}

/// <summary>The chords of the three system-wide shortcuts: hide the island (Ctrl+Shift+H), toggle its info row (F2) and open quick entry (F1) by default.</summary>
public sealed record KeyBindings(KeyChord Hide, KeyChord Info, KeyChord Quick)
{
    public static KeyBindings Default { get; } = new(new KeyChord(0x48, KeyMods.Ctrl | KeyMods.Shift), new KeyChord(0x71, KeyMods.None), new KeyChord(0x70, KeyMods.None));

    public KeyChord this[KeyAction action] => action switch
    {
        KeyAction.Hide => Hide,
        KeyAction.Info => Info,
        _ => Quick,
    };

    /// <summary>These bindings with one action's chord replaced.</summary>
    public KeyBindings With(KeyAction action, KeyChord chord) => action switch
    {
        KeyAction.Hide => this with { Hide = chord },
        KeyAction.Info => this with { Info = chord },
        _ => this with { Quick = chord },
    };

    /// <summary>The other action bound to the chord, or null.</summary>
    public KeyAction? Holder(KeyChord chord, KeyAction except)
    {
        foreach (var action in new[] { KeyAction.Hide, KeyAction.Info, KeyAction.Quick })
            if (action != except && this[action] == chord) return action;
        return null;
    }

    /// <summary>Each chord that is not <see cref="KeyRule.Ok"/> becomes that action's default; then if any two chords are equal all three become the defaults.</summary>
    public KeyBindings Normalized()
    {
        var k = new KeyBindings(
            Hide.Check() == KeyRule.Ok ? Hide : Default.Hide,
            Info.Check() == KeyRule.Ok ? Info : Default.Info,
            Quick.Check() == KeyRule.Ok ? Quick : Default.Quick);
        return k.Hide == k.Info || k.Hide == k.Quick || k.Info == k.Quick ? Default : k;
    }

    /// <summary>Reads the three chord texts (one that does not parse takes its default), then <see cref="Normalized"/>.</summary>
    public static KeyBindings Read(string? hide, string? info, string? quick) => new KeyBindings(
        KeyChord.TryParse(hide, out var h) ? h : Default.Hide,
        KeyChord.TryParse(info, out var i) ? i : Default.Info,
        KeyChord.TryParse(quick, out var q) ? q : Default.Quick).Normalized();

    /// <summary>
    /// Whether a chord picked for an action can be saved: the chord's rule first, then Same (the action's own chord; nothing to save), InUse (another action has it,
    /// with that action), Taken (<paramref name="free"/> says another program has it) or Ok. <paramref name="free"/> is called only for a chord that would be saved.
    /// </summary>
    public static (KeyVerdict Verdict, KeyAction? Holder) Judge(KeyBindings current, KeyAction action, KeyChord chord, Func<KeyChord, bool> free)
    {
        switch (chord.Check())
        {
            case KeyRule.NeedsTwo: return (KeyVerdict.NeedsTwo, null);
            case KeyRule.Reserved: return (KeyVerdict.Reserved, null);
        }
        if (current[action] == chord) return (KeyVerdict.Same, null);
        if (current.Holder(chord, action) is { } holder) return (KeyVerdict.InUse, holder);
        return free(chord) ? (KeyVerdict.Ok, null) : (KeyVerdict.Taken, null);
    }
}
