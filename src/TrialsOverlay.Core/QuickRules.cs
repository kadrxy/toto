namespace TrialsOverlay.Core;

/// <summary>What quick entry types: the trial's code, or the REF number of the seedless last trial.</summary>
public enum QuickKind { Code, Ref }

/// <summary>The one thing quick entry may be opened for now: its kind, the trial and the run (a new run is another context).</summary>
public sealed record QuickContext(QuickKind Kind, string TrialId, string RunKey);

/// <summary>What the island draws for an open mode: <see cref="KeysTaken"/> when another app holds a key, the REF field's text and its red line.</summary>
public sealed record QuickView(QuickKind Kind, bool KeysTaken, string RefText, bool RefInvalid);

/// <summary>When quick entry may open and when it closes by itself.</summary>
public static class QuickRules
{
    /// <summary>The mode closes after this long without a key.</summary>
    public static readonly TimeSpan Idle = TimeSpan.FromSeconds(8);

    /// <summary>
    /// A code to type: an active run that types alone (<see cref="TypesAlone"/>: Murder, Broadcast, a Decoder with every symbol fixed) whose code section (of this run) is in entry mode.
    /// A REF number to type: the end screen of a run that takes a REF (still active, <see cref="TrialState.EndedAt"/> set; the game
    /// shows the REF there), or no run and a last trial that takes one. Anything else (a known code, Beguile, Win the Truth, the
    /// no-code panel, a Decoder that needs a symbol pick, a snapshot of another run) is not eligible: those finish with clicks and keep the window.
    /// </summary>
    public static QuickContext? Eligible(TrialState state, CodeSnapshot? code, LastTrial? last)
    {
        if (state.Active)
        {
            if (state.TrialId is not { } trialId || state.RunKey is not { } runKey) return null;
            if (state.EndedAt is not null && TrialCard.TakesRef(state)) return new QuickContext(QuickKind.Ref, trialId, runKey);
            if (!TypesAlone(trialId)) return null;
            if (code is not { Entry: true } || code.RunKey != runKey || !string.Equals(code.TrialId, trialId, StringComparison.OrdinalIgnoreCase)) return null;
            return new QuickContext(QuickKind.Code, trialId, runKey);
        }
        if (last is { } l && TrialCard.TakesRef(l.State) && l.State.TrialId is { } lastId && l.State.RunKey is { } lastKey)
            return new QuickContext(QuickKind.Ref, lastId, lastKey);
        return null;
    }

    /// <summary>
    /// True when a code of this trial can be finished with typed keys: Murder, Broadcast, and a Decoder whose boxes all have
    /// their symbol fixed. A Decoder that needs a symbol pick (it is a click) cannot be finished, so it gets no quick entry (R2). A trial
    /// without a code entry (<see cref="PuzzleCatalog.HasEntry"/>), its read-only code included, never types.
    /// </summary>
    public static bool TypesAlone(string trialId) => PuzzleCatalog.HasEntry(trialId) && PuzzleCatalog.For(trialId) switch
    {
        PuzzleFormat.Murder or PuzzleFormat.Broadcast => true,
        PuzzleFormat.Decoder => DecoderCode.For(trialId) is { } t && t.Stations.Take(t.MinParts).All(s => s.Symbol is not null),
        _ => false,
    };

    public static bool Expired(DateTime lastKeyAt, DateTime now) => now - lastKeyAt >= Idle;
}
