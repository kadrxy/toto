using System.Collections.Immutable;

namespace TrialsOverlay.Core;

/// <summary>One draft: the run key (<see cref="TrialState.RunKey"/>), the draft text (<see cref="CodeDraft"/>) and when it was last put.</summary>
public sealed record DraftEntry(string Key, string Draft, DateTimeOffset At);

/// <summary>
/// The unsaved entries kept per run (spec "Drafts"), newest first, at most <see cref="Max"/>. Immutable: every change
/// gives a new table, and a call that changes nothing gives the same instance. Keys compare ordinally; a null or blank
/// key never has a draft.
/// </summary>
public sealed class DraftTable
{
    public const int Max = 20;

    readonly ImmutableList<DraftEntry> entries;

    DraftTable(ImmutableList<DraftEntry> entries) => this.entries = entries;

    public static DraftTable Empty { get; } = new(ImmutableList<DraftEntry>.Empty);

    /// <summary>Newest first.</summary>
    public IReadOnlyList<DraftEntry> Entries => entries;

    public string? Find(string? key) => IndexOf(key) is var i and >= 0 ? entries[i].Draft : null;

    /// <summary>
    /// Puts <paramref name="draft"/> for <paramref name="key"/> at the front (the newest); a null or blank draft
    /// removes the key instead. Above <see cref="Max"/> the oldest is dropped. A key already at the front with the same
    /// draft changes nothing (its time stays).
    /// </summary>
    public DraftTable Put(string? key, string? draft, DateTimeOffset at)
    {
        if (string.IsNullOrWhiteSpace(draft)) return Remove(key);
        if (string.IsNullOrWhiteSpace(key)) return this;
        var index = IndexOf(key);
        if (index == 0 && entries[0].Draft == draft) return this;
        var next = (index >= 0 ? entries.RemoveAt(index) : entries).Insert(0, new DraftEntry(key, draft, at));
        if (next.Count > Max) next = next.RemoveRange(Max, next.Count - Max);
        return new DraftTable(next);
    }

    public DraftTable Remove(string? key)
    {
        var index = IndexOf(key);
        if (index < 0) return this;
        var next = entries.RemoveAt(index);
        return next.IsEmpty ? Empty : new DraftTable(next);
    }

    /// <summary>
    /// A table from entries in any order: the newest by <see cref="DraftEntry.At"/> first (ties keep their order), a key
    /// seen again is skipped (its newest draft wins), at most <see cref="Max"/> kept.
    /// </summary>
    internal static DraftTable FromEntries(IEnumerable<DraftEntry> found)
    {
        var kept = ImmutableList.CreateBuilder<DraftEntry>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in found.OrderByDescending(e => e.At))
        {
            if (kept.Count == Max) break;
            if (keys.Add(entry.Key)) kept.Add(entry);
        }
        return kept.Count == 0 ? Empty : new DraftTable(kept.ToImmutable());
    }

    int IndexOf(string? key)
    {
        if (key is null) return -1;
        for (var i = 0; i < entries.Count; i++)
            if (string.Equals(entries[i].Key, key, StringComparison.Ordinal)) return i;
        return -1;
    }
}
