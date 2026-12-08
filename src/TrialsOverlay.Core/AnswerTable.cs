using System.Collections.Immutable;

namespace TrialsOverlay.Core;

public sealed class AnswerTable
{
    readonly ImmutableDictionary<(string Trial, string Seed), AnswerEntry> _map;

    readonly Lazy<IReadOnlyList<AnswerEntry>> _entries;

    AnswerTable(ImmutableDictionary<(string Trial, string Seed), AnswerEntry> map)
    {
        _map = map;
        _entries = new Lazy<IReadOnlyList<AnswerEntry>>(() => map.Values
            .OrderByDescending(e => e.SavedAt)
            .ThenBy(e => e.Trial.ToUpperInvariant(), StringComparer.Ordinal)
            .ThenBy(e => e.Seed, StringComparer.Ordinal)
            .ToArray());
    }

    /// <summary>Builds a table in one pass; for duplicate keys the last entry wins.</summary>
    internal static AnswerTable FromEntries(IEnumerable<AnswerEntry> entries)
    {
        var builder = ImmutableDictionary.CreateBuilder<(string Trial, string Seed), AnswerEntry>();
        foreach (var e in entries) builder[KeyOf(e.Trial, e.Seed)] = e;
        return new AnswerTable(builder.ToImmutable());
    }

    public static AnswerTable Empty { get; } = new(ImmutableDictionary<(string Trial, string Seed), AnswerEntry>.Empty);

    public int Count => _map.Count;

    public IReadOnlyList<AnswerEntry> Entries => _entries.Value;

    /// <summary>The key of (trial, seed): the trial id case-insensitive, the seed as written.</summary>
    internal static (string Trial, string Seed) KeyOf(string trial, string seed) => (trial.ToUpperInvariant(), seed);

    public AnswerEntry? Find(string trial, string seed) => _map.TryGetValue(KeyOf(trial, seed), out var e) ? e : null;

    public AnswerTable Put(AnswerEntry e) => new(_map.SetItem(KeyOf(e.Trial, e.Seed), e));

    public AnswerTable Remove(string trial, string seed) => new(_map.Remove(KeyOf(trial, seed)));

    /// <summary>The community table with the own table over it (own wins on a key). An empty side gives the other
    /// table itself, so an unchanged view keeps the same instance.</summary>
    public static AnswerTable Overlay(AnswerTable community, AnswerTable own)
    {
        if (community.Count == 0) return own;
        if (own.Count == 0) return community;
        return new AnswerTable(community._map.SetItems(own._map));
    }

    public (AnswerTable Table, int Added, int Same, int Differing) Merge(IEnumerable<AnswerEntry> incoming)
    {
        var map = _map;
        var added = 0;
        var same = 0;
        var differing = 0;
        foreach (var e in incoming)
        {
            var key = KeyOf(e.Trial, e.Seed);
            if (map.TryGetValue(key, out var existing))
            {
                if (string.Equals(existing.Code, e.Code, StringComparison.OrdinalIgnoreCase)) same++; else differing++;
                continue;
            }
            map = map.SetItem(key, e);
            added++;
        }
        return (added == 0 ? this : new AnswerTable(map), added, same, differing);
    }
}
