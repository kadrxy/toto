namespace TrialsOverlay.Core;

/// <summary>What the modifier panel shows: the same source rule as the island's info row (<see cref="Source"/>).</summary>
public static class ModifierPanelView
{
    /// <summary>The one source rule: the active run with a trial id, else the last trial's state; null when neither exists.</summary>
    internal static TrialState? Source(TrialState state, LastTrial? last) =>
        state is { Active: true, TrialId: not null } ? state : last?.State;

    /// <summary>
    /// The modifiers of the run on screen (an active run with a trial id), else of the last trial; ids the game hides
    /// (<see cref="ModifierNames.IsHidden"/>) are left out, log order, <see cref="IslandModifier.Label"/> the game term of the
    /// active language. Neither source gives an empty list.
    /// </summary>
    public static IReadOnlyList<IslandModifier> For(TrialState state, LastTrial? last)
    {
        var source = Source(state, last);
        if (source is null) return Array.Empty<IslandModifier>();
        return source.Modifiers.Where(id => !ModifierNames.IsHidden(id)).Select(id => new IslandModifier(id, ModifierNames.Text(id))).ToArray();
    }

    /// <summary>What the panel says as one value: a new run says something new, also with the modifiers of the one before it; a language does not.</summary>
    public static (DateTime? Run, string Ids) Says(TrialState state, LastTrial? last) =>
        Source(state, last) is { } source ? (source.RunStart, string.Join('|', source.Modifiers.Where(id => !ModifierNames.IsHidden(id)))) : (null, "");
}
