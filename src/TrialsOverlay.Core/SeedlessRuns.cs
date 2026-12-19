namespace TrialsOverlay.Core;

/// <summary>
/// What each seedless run (keyed by <see cref="TrialState.RunKey"/>) remembers, in memory only: the own code it saved (a
/// seedless entry has no seed to find it by, so this is how the run's section shows it as Known again after a view change)
/// and the seed its typed REF number bound it to (spec 2026-12-18-seedless-codes, R13: never written to disk). At most
/// <see cref="Capacity"/> runs; beyond that the one set longest ago goes.
/// </summary>
public sealed class SeedlessRuns
{
    public const int Capacity = 20;

    readonly List<(string Key, AnswerEntry? Entry, string? Seed)> _runs = new(); // oldest first

    (string Key, AnswerEntry? Entry, string? Seed)? Find(string? runKey)
    {
        if (runKey is null) return null;
        foreach (var run in _runs)
            if (run.Key == runKey) return run;
        return null;
    }

    /// <summary>The entry the run saved, or null (also for a null key).</summary>
    public AnswerEntry? SavedFor(string? runKey) => Find(runKey)?.Entry;

    /// <summary>The seed the run's REF number gave (<see cref="RefNumber.Seed"/>), or null (also for a null key).</summary>
    public string? SeedFor(string? runKey) => Find(runKey)?.Seed;

    /// <summary>Remembers (or, with a null entry, forgets) the run's saved entry; the run's REF seed stays. A null key does nothing.</summary>
    public void SetSaved(string? runKey, AnswerEntry? entry)
    {
        if (runKey is null) return;
        Set(runKey, entry, Find(runKey)?.Seed);
    }

    /// <summary>Remembers the run's REF number as its seed; the run's saved entry stays. A null key does nothing.</summary>
    public void SetRef(string? runKey, int refNumber)
    {
        if (runKey is null) return;
        Set(runKey, Find(runKey)?.Entry, RefNumber.Seed(refNumber));
    }

    void Set(string key, AnswerEntry? entry, string? seed)
    {
        _runs.RemoveAll(r => r.Key == key);
        if (entry is null && seed is null) return;
        _runs.Add((key, entry, seed));
        if (_runs.Count > Capacity) _runs.RemoveAt(0);
    }

    /// <summary>
    /// The entry a REF move puts in place of <paramref name="saved"/> (the run's seedless or earlier REF entry): the same code
    /// under <paramref name="seed"/>, saved <paramref name="now"/>. Null when the table already shows the same code (compared
    /// canonically) for that seed: the run's own entry is then not kept (spec: kept as own only if it differs).
    /// </summary>
    public static AnswerEntry? MoveTarget(AnswerEntry saved, string seed, AnswerTable table, DateTimeOffset now) =>
        table.Find(saved.Trial, seed) is { } shown
        && PuzzleCatalog.Canonical(saved.Trial, shown.Code) == PuzzleCatalog.Canonical(saved.Trial, saved.Code)
            ? null
            : saved with { Seed = seed, SavedAt = now };

    /// <summary>
    /// Whether a REF to <paramref name="seed"/> leaves the run's <paramref name="saved"/> entry where it is (final review I1):
    /// it already sits under that seed, or that seed shows a different code of the player's own (an own entry, or a community
    /// code the server marks as theirs). Moving onto it would overwrite it, and a later REF change would withdraw it from the
    /// server. Düzelt stays the explicit way to replace it.
    /// </summary>
    public static bool StaysPut(AnswerEntry saved, string seed, AnswerStore store)
    {
        if (saved.Seed == seed) return true;
        var ownHere = store.Own.Find(saved.Trial, seed) is not null || store.MetaFor(saved.Trial, seed)?.Own == true;
        return ownHere && store.Table.Find(saved.Trial, seed) is { } shown
            && PuzzleCatalog.Canonical(saved.Trial, shown.Code) != PuzzleCatalog.Canonical(saved.Trial, saved.Code);
    }
}
