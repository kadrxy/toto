using System.Collections.Immutable;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>Made-up trials for the --preview window and the pictures of the Tasarım and Düzen pages. Nothing here touches the disk or the log.</summary>
public static class PreviewData
{
    /// <summary>Seconds each state of <see cref="Cycle"/> stays on screen.</summary>
    public const int SecondsPerState = 5;

    /// <summary>Seconds the --preview window spends in the lobby (with <see cref="Last"/>) before each trial cycle.</summary>
    public const int LobbySeconds = 30;

    public static readonly NetworkInfo Network = new("eu-central-1", 56);

    static readonly ImmutableList<string> Modifiers =
        ImmutableList.Create("BurningBarrelSecondaryObjective", "TrappedDoors", "ExitRush");

    /// <summary>Sample notes for two of the trials of <see cref="Cycle"/>.</summary>
    public static IReadOnlyList<TrialNote> Notes { get; } = new[]
    {
        new TrialNote("RES_MT01", "Basement first, then the archive.\nThe second generator is behind the stairs.", new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero)),
        new TrialNote("FPI_MT01", "Keep a brick for the hallway.", new DateTimeOffset(2026, 12, 7, 20, 5, 0, TimeSpan.Zero)),
    };

    /// <summary>A running trial for the preview, its run started when it did.</summary>
    public static TrialState Trial(string id, string difficulty, DateTime startedAt) =>
        new(true, id, difficulty, startedAt, null, Modifiers) { RunStart = startedAt };

    /// <summary>
    /// The cycle of the --preview window: a trial the catalog does not know (NEW_MT01), then trials with a photo of their own, one of
    /// them with four players.
    /// </summary>
    public static TrialState[] Cycle(DateTime startedAt) => new[]
    {
        Trial("NEW_MT01", "Easy", startedAt),
        Trial("RES_MT01", "Insane", startedAt),
        Trial("TSR_MT01", "Normal", startedAt),
        Trial("FPI_MT01", "Normal", startedAt),
        Trial("FPI_MT02", "Easy", startedAt) with { Players = 4 },
        Trial("ORS_MT01", "Hard", startedAt),
        Trial("MHS_MT01", "Hard", startedAt),
        Trial("CHJ_MT02", "Hard", startedAt),
        Trial("MH_Trial", "Normal", startedAt) with { Players = 4 },
        Trial("SR_Trial", "Normal", startedAt),
    };

    /// <summary>
    /// The state to show <paramref name="elapsed"/> after the preview started: first the lobby (no trial running, so
    /// the scene text with the last trial's strip) for <see cref="LobbySeconds"/>, then <see cref="Cycle"/>, repeated.
    /// </summary>
    public static TrialState At(DateTime startedAt, TimeSpan elapsed)
    {
        var cycle = Cycle(startedAt);
        var period = LobbySeconds + cycle.Length * SecondsPerState;
        var second = (((int)elapsed.TotalSeconds % period) + period) % period;
        return second < LobbySeconds ? TrialState.Inactive : cycle[(second - LobbySeconds) / SecondsPerState];
    }

    /// <summary>A last trial for the lobby: RES_MT01, Easy, ended after 4:05, region and ping of <see cref="Network"/>.</summary>
    public static LastTrial Last()
    {
        var started = new DateTime(2026, 12, 6, 13, 50, 0);
        return new LastTrial(Trial("RES_MT01", "Easy", started) with { EndedAt = started + TimeSpan.FromSeconds(245) }, Network);
    }

    /// <summary>Made-up counts of the lobby's online line.</summary>
    public static OnlineCounts Online { get; } = new(10414, 7);

    /// <summary>
    /// A made-up match of <see cref="Last"/>'s trial for the lobby's summary: two Hunt teams of four with both rounds, the local player
    /// in team 2, or (<paramref name="teams"/> false) one team of four. <paramref name="name"/> gives the names, else Player1 and on.
    /// </summary>
    public static MatchSummary Summary(bool teams = true, Func<int, string>? name = null)
    {
        string[] grades = { "A+", "B-", "C", "F" };
        RigId[][] rigs = { new[] { RigId.Stun, RigId.Heal }, new[] { RigId.Blind }, new[] { RigId.Barricade, RigId.Jammer, RigId.XRay }, Array.Empty<RigId>() };
        // The Imposter's tools, in a Hunt only; the third player has as many icons as the card shows.
        RigId[][] tools =
        {
            new[] { RigId.Stim, RigId.SteelTrap }, new[] { RigId.SteelTrap, RigId.MotionSensor }, new[] { RigId.Stim, RigId.Disguise, RigId.Lure }, Array.Empty<RigId>(),
        };
        var players = Enumerable.Range(0, teams ? 8 : 4).Select(i =>
        {
            var team = teams ? i / 4 + 1 : 1;
            var rounds = teams
                ? new[]
                {
                    new SummaryRound(1, team == 1 ? HuntRole.Reagent : HuntRole.Imposter, grades[i % 4]),
                    new SummaryRound(2, team == 1 ? HuntRole.Imposter : HuntRole.Reagent, grades[(i + 1) % 4]),
                }
                : Array.Empty<SummaryRound>();
            return new SummaryPlayer(name?.Invoke(i) ?? "Player" + (i + 1), team, grades[i % 4], 12400 - i % 4 * 3100, rounds, teams ? rigs[i % 4].Concat(tools[i % 4]).ToArray() : rigs[i % 4],
                IsLocal: i == (teams ? 5 : 1));
        }).ToArray();
        return new MatchSummary("RES_MT01", teams ? "Hunt" : "Standard", players);
    }

    /// <summary>Everything one picture of a design shows.</summary>
    public sealed record MiniatureData(LiveContent Content, TrialState State, NetworkInfo Network, DateTime Now, NoteBook Notes);

    /// <summary>The fixed sample for a design's picture: RES_MT01, Easy, ap-southeast-1, ping 60, 3:12 elapsed, with its sample note. Nothing is saved.</summary>
    public static MiniatureData Miniature()
    {
        var now = new DateTime(2026, 12, 6, 14, 3, 12);
        var state = Trial("RES_MT01", "Easy", now - TimeSpan.FromSeconds(192));
        return new MiniatureData(LiveScreen.For(true, true, GameScene.Lobby, state), state, new NetworkInfo("ap-southeast-1", 60), now,
            new NoteBook(Notes, _ => null));
    }

    /// <summary>
    /// What every island-design miniature in Ayarlar > Tasarım draws: an ended CHJ_MT02 run (2:59, A- 10200, success) with the info row on
    /// (map, difficulty, result). Built fresh so it speaks the active language.
    /// </summary>
    public static IslandModel IslandSample()
    {
        var started = new DateTime(2026, 12, 6, 14, 0, 0);
        var ended = started + TimeSpan.FromSeconds(179);
        var state = Trial("CHJ_MT02", "Easy", started) with
        {
            EndedAt = ended,
            Modifiers = ImmutableList.Create("EasyMode", "LargeGiftsSecondaryObj"),
            Result = new TrialResult("A-", 10200),
            Outcome = TrialOutcome.Success,
        };
        return IslandView.For(new IslandInput(state, Network, null, ended + TimeSpan.FromSeconds(3)) { Info = true })
            ?? throw new InvalidOperationException("the island sample has no model.");
    }

    /// <summary>
    /// What the modifier panel's miniature draws: five modifiers with the game's art (a level 2 one among them) and
    /// <c>LimitedIntel</c>, which has no art (the fallback cell), labels in the active language.
    /// </summary>
    public static IReadOnlyList<IslandModifier> PanelSample() =>
        new[] { "BadTrip1", "ColdMines", "PrimeTime", "NoPlaceToHide2", "LimitedIntel", "CollectGifts" }
            .Select(id => new IslandModifier(id, ModifierNames.Text(id))).ToArray();

    /// <summary>What the level panel's miniatures draw: a trial just gave its XP, two are left to the goal.</summary>
    public static LevelView LevelSample(bool counter = true) =>
        new(17, 97, 3085, 3950, 2575, 1, false, false, counter ? new LevelGoal(XpRules.MaxLevel, 2, 0, 0, false) : null);
}
