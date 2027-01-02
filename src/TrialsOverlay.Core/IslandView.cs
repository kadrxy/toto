namespace TrialsOverlay.Core;

public enum IslandKind { Compact, Start, Lobby }

/// <summary>One modifier of the trial: its id (the symbol follows it) and its label (the game term in the active language, upper case).</summary>
public sealed record IslandModifier(string Id, string Label);

/// <summary>
/// The info row under the island (the info key): the trial's map and difficulty and the end-of-trial result (grade and score; null before the
/// game's scoring block). The modifiers are not part of it: they have their own panel. Compares by value. <see cref="NewLevel"/> is the level
/// that trial reached, null when it stayed where it was. The map's line starts with <see cref="Stage"/>, the trial's place in an Escalation run,
/// which Şerit shows alone while the trial runs: its bar has no room for the map.
/// </summary>
public sealed record IslandInfo(string? MapName, DifficultyBadge? Difficulty, TrialResult? Result = null, int? NewLevel = null)
{
    public int? Stage { get; init; }

    /// <summary>A score for the result chip: no group separator (a grouped "10,150" reads as 10.15 in Turkish), a minus stays a minus, the same in every language (like the other counts), no invisible format characters.</summary>
    public static string ScoreText(int score) =>
        Locales.WithoutFormatCharacters(score.ToString(System.Globalization.CultureInfo.InvariantCulture));
}

/// <summary>One island state and its texts. Equal models compare equal, so an unchanged island is not redrawn.</summary>
public sealed record IslandModel(IslandKind Kind, string Title)
{
    public string? Time { get; init; }
    public bool Live { get; init; }
    public string? Heading { get; init; }
    public string? Photo { get; init; }
    public string? MapName { get; init; }
    public DifficultyBadge? Difficulty { get; init; }

    /// <summary>The info row under the content (the info key); null when it is off or there is nothing to show. Never set on Start.</summary>
    public IslandInfo? Info { get; init; }

    /// <summary>How the trial ended, on the Compact pill once the run has ended and on the Lobby (the last trial's); None everywhere else.</summary>
    public TrialOutcome Outcome { get; init; }
}

/// <summary>Everything <see cref="IslandView.For"/> reads. <see cref="ShowsStart"/> comes from <see cref="IslandTimers"/>.</summary>
public sealed record IslandInput(TrialState State, NetworkInfo Network, LastTrial? Last, DateTime Now)
{
    public bool ShowsStart { get; init; }

    /// <summary>The info row is on (the info key).</summary>
    public bool Info { get; init; }

    /// <summary>The level the trial counted last reached, with that trial's run start (<see cref="ProgressStore.LevelUp"/>); null when it stayed.</summary>
    public (DateTime Run, int Level)? LevelUp { get; init; }
}

public static class IslandView
{
    /// <summary>The island's state and texts, or null when there is nothing to show.</summary>
    public static IslandModel? For(IslandInput input)
    {
        if (Build(input) is not { } model) return null;
        // The row is drawn exactly where the info key has one to show or hide.
        if (input.Info && IslandKeys.InfoRowVisible(model.Kind)) model = model with { Info = InfoOf(input) };
        return model with { Outcome = OutcomeOf(input, model) };
    }

    // The outcome shows on the ended run's Compact pill and on the Lobby (the last trial's).
    static TrialOutcome OutcomeOf(IslandInput input, IslandModel model) => model.Kind switch
    {
        IslandKind.Compact when input.State is { Active: true, EndedAt: not null } => input.State.Outcome,
        IslandKind.Lobby => input.Last?.State.Outcome ?? TrialOutcome.None,
        _ => TrialOutcome.None,
    };

    // The info row of the run on screen, else of the last trial (the lobby); nothing to show gives no row. (The start card has none: it
    // already draws the map and the difficulty.)
    static IslandInfo? InfoOf(IslandInput input)
    {
        var source = ModifierPanelView.Source(input.State, input.Last);
        if (source?.TrialId is not { } trialId) return null;
        var info = new IslandInfo(MapNames.Line(trialId, source.EscalationStage), DifficultyBadge.For(source.Difficulty), source.Result,
            source.Result is not null && input.LevelUp is var (run, level) && run == source.RunStart ? level : null) { Stage = source.EscalationStage };
        return info.MapName is null && info.Difficulty is null && info.Result is null ? null : info;
    }

    static IslandModel? Build(IslandInput input)
    {
        var state = input.State;
        if (!state.Active || state.TrialId is null) return input.Last is { } last ? Lobby(input, last) : null;

        var card = TrialCard.From(state, input.Network, input.Now);
        if (input.ShowsStart)
            return new IslandModel(IslandKind.Start, card.Title) { Photo = card.Photo, MapName = card.MapName, Difficulty = card.Difficulty };
        return new IslandModel(IslandKind.Compact, card.Title) { Time = card.TimeText, Live = state.StartedAt is not null && state.EndedAt is null };
    }

    static IslandModel Lobby(IslandInput input, LastTrial last)
    {
        var card = TrialCard.From(last.State, last.Network, input.Now);
        return new IslandModel(IslandKind.Lobby, card.Title) { Heading = WindowText.LastTrialLabel, Time = card.TimeText };
    }
}
