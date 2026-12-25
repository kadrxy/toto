namespace TrialsOverlay.Core;

/// <summary>
/// The last trial that stopped being the running one, frozen at that moment: <see cref="State"/> has its
/// <see cref="TrialState.EndedAt"/> set (so its time no longer runs), <see cref="Network"/> is the region and ping
/// known then. Lives in memory only.
/// </summary>
public sealed record LastTrial(TrialState State, NetworkInfo Network);

public static class LastTrialRules
{
    /// <summary>
    /// Called with the state <paramref name="before"/> <paramref name="e"/> is applied. Returns a new last trial when
    /// an active run stops being the running one, on exactly the paths where <see cref="TrialState.Apply"/> leaves it
    /// or starts a new run: a map load, the game exiting, a new stage info (always a new run, with or without a seed),
    /// or a stage ready for another trial. Otherwise returns <paramref name="last"/> unchanged.
    /// </summary>
    public static LastTrial? Capture(LastTrial? last, TrialState before, LogEvent e, NetworkInfo network)
    {
        if (!before.Active) return last;
        var ends = e switch
        {
            MapLoadEvent or GameExitEvent or StageInfoEvent => true,
            StageReadyEvent r => r.TrialId != before.TrialId,
            _ => false,
        };
        if (!ends) return last;
        // The trial's own end phase when it has one, else the moment the log left it, else its start.
        return new LastTrial(before with { EndedAt = before.EndedAt ?? e.Time ?? before.StartedAt, Ending = false }, network);
    }

    /// <summary>
    /// Called with the state <paramref name="before"/> a log rotation resets it. A run still active then was cut off
    /// without an exit line (the game crashed), so it ends like a game exit whose time is unknown: at its end phase
    /// when it has one, else at its start. Otherwise returns <paramref name="last"/> unchanged.
    /// </summary>
    public static LastTrial? CaptureAtRotation(LastTrial? last, TrialState before, NetworkInfo network) =>
        Capture(last, before, new GameExitEvent(null), network);
}

/// <summary>
/// The strip under the scene text: <c>{title} · Seed {label}</c> and the saved code line. When <see cref="Symbols"/> is
/// set (a Beguile code), <see cref="CodeLine"/> is the text before the icons and <see cref="SymbolsAfter"/> the text after.
/// Without a seed in the log: the title alone and no code line (<see cref="CodeLine"/> null), unless the run saved a code of
/// its own (<c>seedlessSaved</c>): then the title and that code's line, as for a seeded trial with a saved code.
/// </summary>
public sealed record LastTrialLine(string Summary, string? CodeLine, IReadOnlyList<string>? Symbols = null, string SymbolsAfter = "")
{
    // Value equality on the symbols (a Beguile code is parsed anew on every call): an unchanged strip must compare equal, or the
    // lobby redraws it and re-lends its button every second.
    public bool Equals(LastTrialLine? other) =>
        other is not null && Summary == other.Summary && CodeLine == other.CodeLine && SymbolsAfter == other.SymbolsAfter
        && (ReferenceEquals(Symbols, other.Symbols) || (Symbols is not null && other.Symbols is not null && Symbols.SequenceEqual(other.Symbols)));

    public override int GetHashCode()
    {
        var hash = HashCode.Combine(Summary, CodeLine, SymbolsAfter);
        if (Symbols is not null) foreach (var symbol in Symbols) hash = HashCode.Combine(hash, symbol);
        return hash;
    }

    public static LastTrialLine For(LastTrial last, AnswerTable table, DateTime now, AnswerEntry? seedlessSaved = null)
    {
        var trialId = last.State.TrialId!;
        var title = TrialCard.From(last.State, last.Network, now).Title;
        if (last.State.Seed is not { } seed)
            return seedlessSaved is { } own && !PuzzleCatalog.ShowsPanel(trialId, null, table) ? WithCode(title, trialId, own.Code) : new LastTrialLine(title, null);
        var summary = WindowText.LastTrialSummary(title, SeedNumber.Label(seed));
        // The panel's rule: a no-code trial, or a Soon trial without a stored code for the seed (with one, its code line as for any known code).
        if (PuzzleCatalog.ShowsPanel(trialId, seed, table)) return new LastTrialLine(summary, WindowText.LastTrialNothingToShare);
        if (table.Find(trialId, seed) is not { } saved) return new LastTrialLine(summary, WindowText.LastTrialNoCode);
        return WithCode(summary, trialId, saved.Code);
    }

    static LastTrialLine WithCode(string summary, string trialId, string savedCode)
    {
        var code = CodeSummary.For(trialId, savedCode);
        if (code.Symbols is null) return new LastTrialLine(summary, WindowText.LastTrialCode(code.Text!));
        var (before, after) = WindowText.LastTrialCodeAround();
        return new LastTrialLine(summary, before, code.Symbols, after);
    }
}
