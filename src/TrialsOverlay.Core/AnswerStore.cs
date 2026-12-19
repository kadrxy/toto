namespace TrialsOverlay.Core;

/// <summary>
/// The codes every view reads: <see cref="Table"/> is the community table with the person's own codes over it (own
/// wins). Saving and deleting change the own codes only, through the save function (answers.json). What the server says
/// about the community codes (release 1.3.0: who added a code, the votes, the contributors, the owner) comes with them.
/// </summary>
public sealed class AnswerStore
{
    readonly Func<AnswerTable, string?> _save;

    public AnswerStore(AnswerTable own, Func<AnswerTable, string?> save)
    {
        Own = own;
        Table = own;
        _save = save;
    }

    /// <summary>What every view reads: <see cref="Community"/> overlaid by <see cref="Own"/>.</summary>
    public AnswerTable Table { get; private set; }

    /// <summary>The person's own codes (answers.json): the Veriler list, export and delete.</summary>
    public AnswerTable Own { get; private set; }

    // The community codes with their metadata; an optimistic vote changes its metadata until the next sync.
    CommunityCodes _community = CommunityCodes.Empty;

    /// <summary>The community codes from the server (empty until set).</summary>
    public AnswerTable Community => _community.Table;

    /// <summary>Everyone with an added code, most codes first (empty until the server sent them).</summary>
    public IReadOnlyList<Contributor> Contributors => _community.Contributors;

    /// <summary>The app owner's card, or null.</summary>
    public PlayerCard? Owner => _community.Owner;

    // Plain accessors (single-threaded use): a field-like event would pull in System.Threading (Interlocked), which Core
    // may not reference.
    Action? _changed;
    Action? _communityChanged;
    Action<AnswerEntry>? _saved;
    Action<AnswerEntry>? _removed;
    Action? _cleared;

    /// <summary>Raised after <see cref="Table"/> changed (an own save or new community codes).</summary>
    public event Action? Changed { add => _changed += value; remove => _changed -= value; }

    /// <summary>Raised after the community metadata, <see cref="Contributors"/> or <see cref="Owner"/> may have changed:
    /// new community codes (after <see cref="Changed"/>), an optimistic vote (<see cref="ApplyVote"/>), the server's
    /// counts (<see cref="ApplyVoteCounts"/>) or a restored row (<see cref="RestoreMeta"/>). <see cref="MetaFor"/> and
    /// <see cref="ShowsCommunity"/> also change when the own codes change (a save, a merge, a delete), which raises only
    /// <see cref="Changed"/>: a view of the source line or the vote row listens to both.</summary>
    public event Action? CommunityChanged { add => _communityChanged += value; remove => _communityChanged -= value; }

    /// <summary>Raised after <see cref="Put"/> saved a code that is new for its key: no code was shown before, or (a seeded
    /// entry) a different one (case-insensitive). A seedless entry is new only when nothing is shown under its canonical
    /// key. For contributions.</summary>
    public event Action<AnswerEntry>? Saved { add => _saved += value; remove => _saved -= value; }

    public string? Put(AnswerEntry e)
    {
        var before = Table.Find(e);
        var error = Commit(Own.Put(KeepSpelling(e)));
        if (error is null && IsNew(before, e)) _saved?.Invoke(e);
        return error;
    }

    // A seedless code already own under its key keeps the stored spelling: that is the one contributed, so a later
    // withdrawal names the code the server holds.
    AnswerEntry KeepSpelling(AnswerEntry e) =>
        e.IsSeedless && Own.Find(e) is { } existing ? e with { Code = existing.Code } : e;

    // New for its key: nothing was shown before, or a different seeded code. A seedless key already is the code.
    static bool IsNew(AnswerEntry? before, AnswerEntry e) =>
        before is null || (!e.IsSeedless && !string.Equals(before.Code, e.Code, StringComparison.OrdinalIgnoreCase));

    /// <summary>Raised after <see cref="Remove"/> or <see cref="Replace"/> deleted an own entry and the save worked, with
    /// the removed own entry. For withdrawing the contribution.</summary>
    public event Action<AnswerEntry>? Removed { add => _removed += value; remove => _removed -= value; }

    /// <summary>Raised after <see cref="Clear"/> deleted at least one own entry and the save worked.</summary>
    public event Action? Cleared { add => _cleared += value; remove => _cleared -= value; }

    /// <summary>Deletes the own entry under the key of <paramref name="like"/> (a seedless one by canonical code).</summary>
    public string? Remove(AnswerEntry like)
    {
        var had = Own.Find(like);
        var error = Commit(Own.Remove(like));
        if (error is null && had is not null) _removed?.Invoke(had);
        return error;
    }

    /// <summary>
    /// One commit: deletes the own entry under <paramref name="old"/>'s key and puts <paramref name="next"/> (null: only
    /// deletes). <see cref="Removed"/> follows when <paramref name="old"/> was an own entry and <paramref name="next"/> is
    /// null or under another key (nothing is withdrawn when the same key is put again); then <see cref="Saved"/> by
    /// <see cref="Put"/>'s rule. A failed save changes nothing and raises nothing.
    /// </summary>
    public string? Replace(AnswerEntry old, AnswerEntry? next)
    {
        var had = Own.Find(old);
        var before = next is null ? null : Table.Find(next);
        var kept = next is null ? null : KeepSpelling(next);
        var table = Own.Remove(old);
        if (kept is not null) table = table.Put(kept);
        var error = Commit(table);
        if (error is not null) return error;
        if (had is not null && (next is null || AnswerTable.KeyOf(next) != AnswerTable.KeyOf(old))) _removed?.Invoke(had);
        if (next is not null && IsNew(before, next)) _saved?.Invoke(next);
        return null;
    }

    public string? Clear()
    {
        var had = Own.Count > 0;
        var error = Commit(AnswerTable.Empty);
        if (error is null && had) _cleared?.Invoke();
        return error;
    }

    /// <summary>Imports entries into the own codes. Each is compared with <see cref="Table"/>: an equal code is same, a
    /// different one is differing (neither is added); only keys with no code yet are added.</summary>
    public (string? Error, int Added, int Same, int Differing) Merge(IEnumerable<AnswerEntry> incoming)
    {
        var (merged, added, same, differing) = Table.Merge(incoming);
        if (added == 0) return (null, 0, same, differing);
        var next = Own;
        foreach (var e in merged.Entries)
            if (Table.Find(e) is null) next = next.Put(e);
        var error = Commit(next);
        return error is null ? (null, added, same, differing) : (error, 0, same, differing);
    }

    /// <summary>New community codes without metadata (see <see cref="SetCommunity(CommunityCodes)"/>).</summary>
    public void SetCommunity(AnswerTable community) => SetCommunity(new CommunityCodes("", community));

    /// <summary>
    /// Shows new community codes (their metadata, contributors and owner replace the old ones, an optimistic vote
    /// included). The own codes are never touched or saved, even one equal to the community code (it stays in
    /// <see cref="Own"/>; <see cref="ShowsCommunity"/> still shows the community source for it). Raises
    /// <see cref="Changed"/>, then <see cref="CommunityChanged"/>.
    /// </summary>
    public void SetCommunity(CommunityCodes codes)
    {
        _community = codes;
        Table = AnswerTable.Overlay(Community, Own);
        _changed?.Invoke();
        _communityChanged?.Invoke();
    }

    /// <summary>True when the code <see cref="Table"/> shows for (trial, seed) is the community one: there is a community
    /// code and no own code, or an own code equal to it (case-insensitive).</summary>
    public bool ShowsCommunity(string trial, string seed) =>
        Community.Find(trial, seed) is { } community
        && (Own.Find(trial, seed) is not { } own || string.Equals(own.Code, community.Code, StringComparison.OrdinalIgnoreCase));

    /// <summary>What the server says about the code shown for (trial, seed): only when it is the community code (see
    /// <see cref="ShowsCommunity"/>) and the server sent metadata for it, else null.</summary>
    public CodeMeta? MetaFor(string trial, string seed) => ShowsCommunity(trial, seed) ? _community.MetaFor(trial, seed) : null;

    /// <summary>
    /// The optimistic vote (spec B): <paramref name="pressed"/> on the code shown for (trial, seed) changes its counts and
    /// the caller's vote at once (pressing the selected vote, or <see cref="CodeVote.None"/>, clears it; counts never go
    /// below 0) and raises <see cref="CommunityChanged"/>. Returns the vote to send, or null when nothing changed (no
    /// metadata for a shown community code, or nothing to clear). The next <see cref="SetCommunity(CommunityCodes)"/>
    /// replaces it.
    /// </summary>
    public CodeVote? ApplyVote(string trial, string seed, CodeVote pressed)
    {
        if (MetaFor(trial, seed) is not { } meta) return null;
        var next = pressed == meta.Mine ? CodeVote.None : pressed;
        if (next == meta.Mine) return null;
        var (up, down) = (meta.Up, meta.Down);
        if (meta.Mine == CodeVote.Up) up = Math.Max(0, up - 1);
        if (meta.Mine == CodeVote.Down) down = Math.Max(0, down - 1);
        if (next == CodeVote.Up && up < int.MaxValue) up++;
        if (next == CodeVote.Down && down < int.MaxValue) down++;
        _community = _community.WithMeta(trial, seed, meta with { Up = up, Down = down, Mine = next });
        _communityChanged?.Invoke();
        return next;
    }

    /// <summary>
    /// The server's counts after a counted vote (spec B): they replace the shown counts at once, the caller's vote stays as
    /// pressed. Only while (trial, seed) still shows the community code <paramref name="code"/> (any case) and the
    /// caller's vote is still <paramref name="vote"/> (a later press waits for its own answer). Counts below 0 count as 0.
    /// Returns true when the row took the answer (<see cref="CommunityChanged"/> is raised only when the counts changed);
    /// false when it refused it: another code, another vote (a codes sync replaced the optimistic row), no metadata, or
    /// an own code hiding the community one. A refused answer calls for a codes sync (final review M2).
    /// </summary>
    public bool ApplyVoteCounts(string trial, string seed, string code, CodeVote vote, int up, int down)
    {
        if (MetaFor(trial, seed) is not { } meta || meta.Mine != vote) return false;
        if (Community.Find(trial, seed) is not { } shown || !string.Equals(shown.Code, code, StringComparison.OrdinalIgnoreCase)) return false;
        var (newUp, newDown) = (Math.Max(0, up), Math.Max(0, down));
        if (meta.Up == newUp && meta.Down == newDown) return true;
        _community = _community.WithMeta(trial, seed, meta with { Up = newUp, Down = newDown });
        _communityChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Puts back the caller's vote and the counts of the community code shown for (trial, seed) after a vote the server did
    /// not count (review M3; the adder stays as the server sent it last). Only while (trial, seed) still shows the
    /// community code <paramref name="code"/> (any case) with metadata. Counts below 0 count as 0. Returns true when the row
    /// changed (and <see cref="CommunityChanged"/> was raised).
    /// </summary>
    public bool RestoreMeta(string trial, string seed, string code, CodeMeta meta)
    {
        if (MetaFor(trial, seed) is not { } shownMeta) return false;
        if (Community.Find(trial, seed) is not { } shown || !string.Equals(shown.Code, code, StringComparison.OrdinalIgnoreCase)) return false;
        var next = shownMeta with { Up = Math.Max(0, meta.Up), Down = Math.Max(0, meta.Down), Mine = meta.Mine };
        if (next == shownMeta) return false;
        _community = _community.WithMeta(trial, seed, next);
        _communityChanged?.Invoke();
        return true;
    }

    string? Commit(AnswerTable nextOwn)
    {
        var error = _save(nextOwn);
        if (error is not null) return error;
        Own = nextOwn;
        Table = AnswerTable.Overlay(Community, Own);
        _changed?.Invoke();
        return null;
    }
}
