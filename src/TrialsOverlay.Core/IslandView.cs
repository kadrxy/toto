namespace TrialsOverlay.Core;

/// <summary>
/// What the window's code section shows for one run, read-only: <see cref="Seed"/> is the section's seed (a REF seed included),
/// <see cref="Entry"/> says it is in entry mode, <see cref="Draft"/> is the input's draft text there, <see cref="KnownCode"/> the
/// code it shows as known, <see cref="Candidates"/> the archive codes that fit the draft.
/// </summary>
public sealed record CodeSnapshot(string? RunKey, string TrialId, string? Seed, bool Entry, string? Draft, string? KnownCode,
    CandidateSet? Candidates)
{
    /// <summary>The Decoder box the next digit goes into (the entry's active box, in box order); null for every other format and outside entry mode.</summary>
    public int? ActiveBox { get; init; }
}

public enum IslandKind { Compact, Start, Found, Candidates, Saved, Lobby, Entry, RefEntry }

/// <summary>One candidate row: the code, its compact seed label (or <see cref="WindowText.NoSeed"/>, then <see cref="LabelIsText"/>).</summary>
public sealed record IslandRow(string Code, string Label, bool LabelIsText);

/// <summary>One modifier of the info row: its id (the symbol follows it) and its label (the game term in the active language, upper case).</summary>
public sealed record IslandModifier(string Id, string Label);

/// <summary>
/// The info row under the island (F2): the trial's map and difficulty (null where the card above already draws them) and its
/// modifiers as the window's trial card labels them, and the end-of-trial result (grade and score; null before the game's scoring
/// block). Compares by value.
/// </summary>
public sealed record IslandInfo(string? MapName, DifficultyBadge? Difficulty, IReadOnlyList<IslandModifier> Modifiers, TrialResult? Result = null)
{
    public bool Equals(IslandInfo? other) =>
        other is not null && MapName == other.MapName && Equals(Difficulty, other.Difficulty) && Modifiers.SequenceEqual(other.Modifiers) && Equals(Result, other.Result);

    public override int GetHashCode() => HashCode.Combine(MapName, Modifiers.Count, Result);

    /// <summary>A score for the result chip: no group separator (a grouped "10,150" reads as 10.15 in Turkish), a minus stays a minus, the same in every language (like the other counts), no invisible format characters.</summary>
    public static string ScoreText(int score) =>
        Locales.WithoutFormatCharacters(score.ToString(System.Globalization.CultureInfo.InvariantCulture));
}

/// <summary>One island state and its texts. Equal models compare equal (the lists element by element), so an unchanged island is not redrawn.</summary>
public sealed record IslandModel(IslandKind Kind, string Title)
{
    public string? Time { get; init; }
    public bool Live { get; init; }
    public string? Chip { get; init; }
    public string? Heading { get; init; }
    public string? Photo { get; init; }
    public string? MapName { get; init; }
    public DifficultyBadge? Difficulty { get; init; }
    public string? Stamp { get; init; }
    public IReadOnlyList<IslandTile>? Tiles { get; init; }
    public string? CodeText { get; init; }
    public IReadOnlyList<string>? Symbols { get; init; }
    public string? RefLine { get; init; }
    public string? TrialId { get; init; }
    public string? Draft { get; init; }
    public IReadOnlyList<IslandRow>? Rows { get; init; }
    public string? Hint { get; init; }
    public string? NoSeedChip { get; init; }
    public string? SavedChip { get; init; }

    /// <summary>The one line under quick entry (the red REF line, or the amber taken-keys line).</summary>
    public string? Notice { get; init; }
    public bool NoticeIsError { get; init; }
    public string? RefText { get; init; }

    /// <summary>The name of the key that opens quick entry, drawn as a keycap; null when it is not held or the state has no room for it.</summary>
    public string? OpenKey { get; init; }

    /// <summary>What an expanded Found or Candidates card shows (the found code, or the candidate codes): the island folds a card for good once its content has been shown for <see cref="IslandTimers.ExpandFor"/>.</summary>
    public string? ExpandKey { get; init; }

    /// <summary>The Decoder box the next digit goes into, an index into <see cref="Tiles"/>; null when none is selected (every other format).</summary>
    public int? SelectedTile { get; init; }

    /// <summary>The info row under the content (F2); null when it is off or there is nothing to show. Never set on Entry and RefEntry.</summary>
    public IslandInfo? Info { get; init; }

    /// <summary>How the trial ended, on the Compact pill once the run has ended and on the Lobby (the last trial's); None everywhere else.</summary>
    public TrialOutcome Outcome { get; init; }

    public bool Equals(IslandModel? other) =>
        other is not null && Kind == other.Kind && Title == other.Title && Time == other.Time && Live == other.Live
        && Chip == other.Chip && Heading == other.Heading && Photo == other.Photo && MapName == other.MapName
        && Equals(Difficulty, other.Difficulty) && Stamp == other.Stamp
        && Same(Tiles, other.Tiles) && CodeText == other.CodeText && Same(Symbols, other.Symbols) && RefLine == other.RefLine
        && TrialId == other.TrialId && Draft == other.Draft && Same(Rows, other.Rows) && Hint == other.Hint
        && NoSeedChip == other.NoSeedChip && SavedChip == other.SavedChip && Notice == other.Notice && NoticeIsError == other.NoticeIsError
        && RefText == other.RefText && OpenKey == other.OpenKey && ExpandKey == other.ExpandKey
        && SelectedTile == other.SelectedTile && Equals(Info, other.Info) && Outcome == other.Outcome;

    public override int GetHashCode() => HashCode.Combine(Kind, Title);

    static bool Same<T>(IReadOnlyList<T>? a, IReadOnlyList<T>? b) =>
        ReferenceEquals(a, b) || (a is not null && b is not null && a.SequenceEqual(b));
}

/// <summary>
/// Everything <see cref="IslandView.For"/> reads. <see cref="ShowsStart"/> and <see cref="Saved"/> come from
/// <see cref="IslandTimers"/>; <see cref="LastRefSeed"/> is the seed the last (seedless) run's REF bound it to and
/// <see cref="LastRunEntry"/> the own code that run saved.
/// </summary>
public sealed record IslandInput(TrialState State, NetworkInfo Network, LastTrial? Last, DateTime Now, CodeSnapshot? Code,
    AnswerTable Table)
{
    public bool ShowsStart { get; init; }
    public AnswerEntry? Saved { get; init; }
    public string? LastRefSeed { get; init; }
    public AnswerEntry? LastRunEntry { get; init; }

    /// <summary>The open quick-entry mode, if any; ignored when it does not fit the state (the mode closes itself on the next tick).</summary>
    public QuickView? Quick { get; init; }

    /// <summary>The open key's name while it is held and the mode is closed.</summary>
    public string? OpenKey { get; init; }

    /// <summary>True when the Found or Candidates card has been shown long enough: the island draws the Compact pill instead (with the code line or the count chip).</summary>
    public bool Folded { get; init; }

    /// <summary>The info row is on (F2).</summary>
    public bool Info { get; init; }
}

public static class IslandView
{
    /// <summary>The island's state and texts, or null when there is nothing to show.</summary>
    public static IslandModel? For(IslandInput input)
    {
        var model = Build(input);
        if (model is { Kind: IslandKind.Compact or IslandKind.Found or IslandKind.Candidates or IslandKind.Lobby })
            model = model with { OpenKey = input.OpenKey };
        if (model is not null && input.Info && model.Kind is not (IslandKind.Entry or IslandKind.RefEntry))
            model = model with { Info = InfoOf(input, model) };
        return model is null ? null : model with { Outcome = OutcomeOf(input, model) };
    }

    // The outcome shows on the ended run's Compact pill and on the Lobby (the last trial's).
    static TrialOutcome OutcomeOf(IslandInput input, IslandModel model) => model.Kind switch
    {
        IslandKind.Compact when input.State is { Active: true, EndedAt: not null } => input.State.Outcome,
        IslandKind.Lobby => input.Last?.State.Outcome ?? TrialOutcome.None,
        _ => TrialOutcome.None,
    };

    // The info row of the run on screen, else of the last trial (the lobby). The start card already draws the map and the
    // difficulty, so it takes only the modifiers; nothing to show gives no row.
    static IslandInfo? InfoOf(IslandInput input, IslandModel model)
    {
        var source = input.State is { Active: true, TrialId: not null } ? input.State : input.Last?.State;
        if (source?.TrialId is not { } trialId) return null;
        if (model.Kind == IslandKind.Saved && input.Saved is { } saved && !string.Equals(saved.Trial, trialId, StringComparison.OrdinalIgnoreCase)) return null;
        var modifiers = source.Modifiers.Where(id => !ModifierNames.IsHidden(id)).Select(id => new IslandModifier(id, ModifierNames.Text(id))).ToArray();
        var info = model.Kind == IslandKind.Start
            ? new IslandInfo(null, null, modifiers, source.Result)
            : new IslandInfo(MapNames.For(trialId), DifficultyBadge.For(source.Difficulty), modifiers, source.Result);
        return info.MapName is null && info.Difficulty is null && modifiers.Length == 0 && info.Result is null ? null : info;
    }

    static IslandModel? Build(IslandInput input)
    {
        var state = input.State;
        if (!state.Active || state.TrialId is not { } trialId)
            return input.Saved is { } s ? SavedModel(s, null)
                : input.Last is { } last ? (input.Quick is { Kind: QuickKind.Ref } refMode ? RefEntry(input, last.State, last.Network, refMode) : Lobby(input, last)) : null;

        var card = TrialCard.From(state, input.Network, input.Now);
        var live = state.StartedAt is not null && state.EndedAt is null;
        var code = Counts(input.Code, state) ? input.Code : null;

        if (input.Saved is { } saved) return SavedModel(saved, card) with { Live = live };
        if (input.Quick is { Kind: QuickKind.Ref } endRef) return RefEntry(input, state, input.Network, endRef);
        var model = new IslandModel(IslandKind.Compact, card.Title) { Time = card.TimeText, Live = live };

        if (input.Quick is { Kind: QuickKind.Code } quick && code is { Entry: true })
            return Entry(model, trialId, code, quick);

        if (input.ShowsStart)
            return model with
            {
                Time = null,
                Kind = IslandKind.Start, Photo = card.Photo, MapName = card.MapName, Difficulty = card.Difficulty,
            };

        if (code?.KnownCode is { } known)
            return input.Folded ? FoldedFound(model, trialId, known) : Found(model, trialId, known) with { ExpandKey = "found|" + known };

        var set = code?.Candidates;
        if (set?.Single is { } single)
            return input.Folded
                ? FoldedFound(model, trialId, single.Code) with { Chip = WindowText.Candidates(1) }
                : Found(model, trialId, single.Code) with
                {
                    Chip = WindowText.Candidates(1),
                    RefLine = code!.Seed is null && single.HasSeed ? WindowText.CandidatesRef(single.SeedLabel) : null,
                    ExpandKey = "found|" + single.Code,
                };

        if (set is { Count: >= 2 and <= 3 })
        {
            if (input.Folded) return model with { Chip = WindowText.Candidates(set.Count) };
            var broadcast = PuzzleCatalog.For(trialId) == PuzzleFormat.Broadcast && BroadcastHints.Of(code!.Draft, set).AnyDistinguishing;
            return model with
            {
                Kind = IslandKind.Candidates,
                Rows = set.Candidates.Select(c => new IslandRow(c.Code, c.HasSeed ? c.CompactLabel : WindowText.NoSeed, !c.HasSeed)).ToArray(),
                Chip = WindowText.Candidates(set.Count),
                Hint = broadcast ? WindowText.CandidatesPickAmber : WindowText.CandidatesMore,
                TrialId = trialId,
                Draft = code!.Draft,
                ExpandKey = "cand|" + string.Join("|", set.Candidates.Select(c => c.Code)),
            };
        }

        return set is { Count: > 3 } ? model with { Chip = WindowText.Candidates(set.Count) } : model;
    }

    // A snapshot of another run, or of another trial, is as good as none (a new run before the section shows it again).
    static bool Counts(CodeSnapshot? code, TrialState state) =>
        code is not null && code.RunKey is not null && code.RunKey == state.RunKey
        && string.Equals(code.TrialId, state.TrialId, StringComparison.OrdinalIgnoreCase);

    // Quick entry's code state: the typed pieces as slots (or the typed text), the candidates that still fit, the taken-keys line.
    static IslandModel Entry(IslandModel model, string trialId, CodeSnapshot code, QuickView quick)
    {
        var set = code.Candidates;
        var rows = set is { Count: >= 1 and <= 3 }
            ? set.Candidates.Select(c => new IslandRow(c.Code, c.HasSeed ? c.CompactLabel : WindowText.NoSeed, !c.HasSeed)).ToArray()
            : null;
        var tiles = IslandTiles.ForDraft(trialId, code.Draft);
        return model with
        {
            Kind = IslandKind.Entry,
            Tiles = tiles,
            SelectedTile = PuzzleCatalog.For(trialId) == PuzzleFormat.Decoder && code.ActiveBox is { } box && tiles is not null && box >= 0 && box < tiles.Count ? box : null,
            CodeText = tiles is null ? code.Draft ?? "" : null,
            Rows = rows,
            Chip = set is { Count: >= 1 } ? WindowText.Candidates(set.Count) : null,
            TrialId = trialId,
            Draft = code.Draft,
            Notice = quick.KeysTaken ? WindowText.QuickKeysTaken : null,
        };
    }

    // Quick entry's REF state (the lobby's last trial, or the run on its end screen): the trial's name, the typed digits, the red
    // line for a number outside 1 to 999.
    static IslandModel RefEntry(IslandInput input, TrialState trial, NetworkInfo network, QuickView quick)
    {
        var card = TrialCard.From(trial, network, input.Now);
        var notice = quick.RefInvalid ? WindowText.RefInvalid : quick.KeysTaken ? WindowText.QuickKeysTaken : null;
        return new IslandModel(IslandKind.RefEntry, card.Title)
        {
            Heading = WindowText.LastTrialLabel, Time = card.TimeText, RefText = quick.RefText,
            Notice = notice, NoticeIsError = quick.RefInvalid,
        };
    }

    // The folded Found card: the Compact pill with the code on one line, as the Saved card draws it.
    static IslandModel FoldedFound(IslandModel model, string trialId, string code)
    {
        var line = IslandTiles.Line(trialId, code);
        return model with { CodeText = line.Text, Symbols = line.Symbols };
    }

    static IslandModel Found(IslandModel model, string trialId, string code)
    {
        var c = IslandTiles.For(trialId, code);
        return model with
        {
            Kind = IslandKind.Found, Stamp = WindowText.CandidatesFound.ToUpper(Strings.Current.Culture),
            Tiles = c.Tiles, CodeText = c.Text, Symbols = c.Symbols,
        };
    }

    static IslandModel SavedModel(AnswerEntry saved, TrialCard? card)
    {
        var c = IslandTiles.Line(saved.Trial, saved.Code);
        return new IslandModel(IslandKind.Saved, TrialCatalog.TrialName(saved.Trial))
        {
            Heading = WindowText.IslandSaved, CodeText = c.Text, Symbols = c.Symbols,
            NoSeedChip = saved.IsSeedless ? WindowText.NoSeed : null,
            Time = card?.TimeText,
        };
    }

    static IslandModel Lobby(IslandInput input, LastTrial last)
    {
        var card = TrialCard.From(last.State, last.Network, input.Now);
        return new IslandModel(IslandKind.Lobby, card.Title)
        {
            Heading = WindowText.LastTrialLabel, Time = card.TimeText,
            SavedChip = LastIsSaved(input, last) ? WindowText.IslandSavedChip : null,
        };
    }

    // The chip follows the Son imtihan strip: a seeded last trial when its seed has a code, a seedless one when its REF seed
    // has a code or the run's own saved entry is in the table. A trial with no code panel never has one.
    static bool LastIsSaved(IslandInput input, LastTrial last)
    {
        var trialId = last.State.TrialId!;
        if (PuzzleCatalog.ShowsPanel(PuzzleCatalog.For(trialId))) return false;
        if (last.State.Seed is { } seed) return input.Table.Find(trialId, seed) is not null;
        if (input.LastRefSeed is { } refSeed && input.Table.Find(trialId, refSeed) is not null) return true;
        return input.LastRunEntry is { } own && input.Table.Find(own) is not null;
    }
}
