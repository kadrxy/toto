namespace TrialsOverlay.Core;

/// <summary>Where the code shown under a known (trial, seed) comes from.</summary>
public enum SourceKind
{
    /// <summary>The player's own record: no community code, or an own code that differs from it.</summary>
    Own,

    /// <summary>A community code a player added (the server names them).</summary>
    Added,

    /// <summary>A community code from the base archive, or one the server sent no metadata for (a 1.2.0 cache).</summary>
    Archive,
}

/// <summary>
/// The source line and the vote row under a known code (spec B, D): <see cref="By"/> is the player who added it (the
/// badge and the name), <see cref="Votes"/> is what the vote row shows, or null when it is hidden. Two sources for the same
/// state are equal, so a view can redraw only when the source changes.
/// </summary>
public sealed record CodeSource(SourceKind Kind, PlayerCard? By, CodeMeta? Votes)
{
    static readonly CodeSource OwnRecord = new(SourceKind.Own, null, null);

    /// <summary>
    /// The source of the code <paramref name="store"/> shows for (trial, seed): its own record unless the store shows the
    /// community code (<see cref="AnswerStore.ShowsCommunity"/>); a community code with <c>by</c> is
    /// <see cref="SourceKind.Added"/>, without it (or without metadata) <see cref="SourceKind.Archive"/>. The vote row shows
    /// only under a community code with metadata that the caller did not contribute (<see cref="CodeMeta.Own"/>), while
    /// <paramref name="votesShow"/> (the gate is open and the session is a contributor, <see cref="OnlineFlow.ShowsVotes"/>)
    /// and for a real seed (<see cref="OnlineFlow.MayVote"/>).
    /// </summary>
    public static CodeSource For(AnswerStore store, string trial, string seed, bool votesShow)
    {
        if (!store.ShowsCommunity(trial, seed)) return OwnRecord;
        var meta = store.MetaFor(trial, seed);
        var votes = votesShow && OnlineFlow.MayVote(seed) && meta is { Own: false } ? meta : null;
        return meta?.By is { } by ? new CodeSource(SourceKind.Added, by, votes) : new CodeSource(SourceKind.Archive, null, votes);
    }

    /// <summary>The line's text in the active language for the code <paramref name="shown"/>: <c>Senin kaydın · …</c>,
    /// <c>Ekleyen: {name}</c> or <c>Topluluk arşivi</c>.</summary>
    public string Line(AnswerEntry shown) => Kind switch
    {
        SourceKind.Added when By is { } by => WindowText.SourceAdded(by.Name),
        SourceKind.Added or SourceKind.Archive => WindowText.SourceArchive,
        _ => WindowText.OwnEntry(shown.Difficulty, shown.SavedAt),
    };
}
