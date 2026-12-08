namespace TrialsOverlay.Core;

/// <summary>
/// Tells the view whether the live code key (the run key: trial and seed, or without a seed trial and run start) is a
/// new one. Only a new key may reset the code entry;
/// the 250 ms tick re-renders with the same key all the time and must never touch what the player typed.
/// </summary>
public sealed class CodeKeyGate
{
    string? _last;

    /// <summary>
    /// A poll that could not read the log (transient IO error, read cap) yields <see cref="LiveKind.Empty"/>.
    /// While anything is shown (the trial view or a scene text) that must change nothing: no reset, no blink,
    /// no lost half-typed code. With nothing shown, nothing stays shown.
    /// </summary>
    public static bool HoldsView(bool somethingShown, LiveKind kind) => somethingShown && kind == LiveKind.Empty;

    /// <summary>True when <paramref name="key"/> is non-null and differs from the previous key.</summary>
    public bool Changed(string? key)
    {
        if (key is null || string.Equals(key, _last, StringComparison.Ordinal)) return false;
        _last = key;
        return true;
    }

    /// <summary>Forgets the key, so the same key counts as new again (the trial view was left and is shown anew).</summary>
    public void Reset() => _last = null;
}
