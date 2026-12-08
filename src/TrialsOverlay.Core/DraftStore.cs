namespace TrialsOverlay.Core;

/// <summary>
/// The drafts of the session (spec "Drafts"): the table always changes first, then <c>save</c> runs with the new
/// table; a save error is ignored (the draft stays in memory for the session). A call that changes nothing does not
/// save. <c>--preview</c> and the render harness give a <c>save</c> that writes nothing.
/// </summary>
public sealed class DraftStore
{
    readonly Func<DraftTable, string?> save;

    public DraftStore(DraftTable initial, Func<DraftTable, string?> save)
    {
        Table = initial;
        this.save = save;
    }

    public DraftTable Table { get; private set; }

    public string? Find(string? key) => Table.Find(key);

    /// <summary>A null or blank <paramref name="draft"/> removes the key's draft; a null key never has one.</summary>
    public void Put(string? key, string? draft, DateTimeOffset at) => Commit(Table.Put(key, draft, at));

    public void Remove(string? key) => Commit(Table.Remove(key));

    public void Clear() => Commit(DraftTable.Empty);

    void Commit(DraftTable next)
    {
        if (ReferenceEquals(next, Table)) return;
        Table = next;
        _ = save(next);
    }
}
