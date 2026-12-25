using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The one place the island's input is put together from the window's live facts (the host and the harness both use it).</summary>
public static class IslandModels
{
    /// <summary>
    /// The island's model for one tick's facts, the code section's snapshot, the saved card, the lobby's REF facts and quick entry's
    /// state (its mode, and the quick key's keycap while the key is held and the mode is closed).
    /// </summary>
    public static IslandModel? Build(LiveView live, AnswerStore store, IslandTimers timers, QuickEntry? quick, TrialState state,
        NetworkInfo network, LastTrial? last, DateTime now, bool showsStart, bool info = false)
    {
        var facts = live.RunFacts(last?.State.RunKey);
        var view = quick?.View;
        var input = new IslandInput(state, network, last, now, live.Snapshot, store.Table)
        {
            ShowsStart = showsStart,
            Saved = timers.SavedShown(now),
            LastRefSeed = facts.RefSeed,
            LastRunEntry = facts.Saved,
            Quick = view,
            OpenKey = quick is { OpenKeyHeld: true } && view is null ? quick.OpenChord.Text : null,
            Info = info,
        };
        var model = IslandView.For(input);
        // The Found and Candidates cards are short-lived: once their content has shown for IslandTimers.ExpandFor, the Compact pill
        // (with the code line or the count chip) takes over until the content changes.
        if (model is { ExpandKey: { } key } && !timers.Expanded(state.RunKey, key, now)) return IslandView.For(input with { Folded = true });
        return model;
    }

    /// <summary>
    /// The model the host draws: null while the island is not shown (<paramref name="shown"/>), and then not built at all, so the
    /// fold clock (<see cref="IslandTimers.Expanded"/>) of a content starts when the island first draws it.
    /// </summary>
    public static IslandModel? Drawn(bool shown, LiveView live, AnswerStore store, IslandTimers timers, QuickEntry? quick, TrialState state,
        NetworkInfo network, LastTrial? last, DateTime now, bool showsStart, bool info = false) =>
        shown ? Build(live, store, timers, quick, state, network, last, now, showsStart, info) : null;
}
