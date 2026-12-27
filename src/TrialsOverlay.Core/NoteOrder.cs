namespace TrialsOverlay.Core;

/// <summary>The trials of the Not defteri page in the order of its list.</summary>
public static class NoteOrder
{
    /// <summary>
    /// The trials with a note first, the newest first, then the others in the game's order. A trial the app does not know has its place
    /// too: with its note, or before the others while it is being played (<paramref name="live"/>).
    /// </summary>
    /// <param name="game">Every known trial's id, in the game's order.</param>
    public static IReadOnlyList<string> Of(IReadOnlyList<string> game, NoteBook book, string? live)
    {
        var place = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < game.Count; i++) place.TryAdd(game[i], i);

        var listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>(game.Count + 1);
        void Add(string id)
        {
            if (listed.Add(id)) order.Add(place.TryGetValue(id, out var at) ? game[at] : id);
        }

        foreach (var id in book.Trials.OrderByDescending(id => book.SavedAt(id)).ThenBy(id => place.GetValueOrDefault(id, int.MaxValue)).ThenBy(id => id, StringComparer.Ordinal))
            Add(id);
        if (live is not null && NoteBook.IsTrialId(live) && !place.ContainsKey(live)) Add(live);
        foreach (var id in game) Add(id);
        return order;
    }
}
