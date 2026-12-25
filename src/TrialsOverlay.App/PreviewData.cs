using System.Collections.Immutable;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>Fake data for the --preview window and for RenderPreview. Nothing here touches disk or the log.</summary>
public static class PreviewData
{
    /// <summary>Seconds each state of <see cref="Cycle"/> stays on screen.</summary>
    public const int SecondsPerState = 5;

    /// <summary>Seconds the --preview window spends in the lobby (with <see cref="Last"/>) before each trial cycle.</summary>
    public const int LobbySeconds = 30;

    public static readonly NetworkInfo Network = new("eu-central-1", 56);

    /// <summary>
    /// An in-memory store with one saved code per format and one for NEW_MT01 (an id the catalog does not know, so Soon: its code
    /// shows read-only, with no entry), and Win the Truth also partly saved (seed 808808, round 3
    /// unknown) and with two devices (seed 809809). <paramref name="save"/> defaults to success. Invented codes (none of
    /// them real) give a seedless notepad its piece candidates (<see cref="CodeCandidates"/>): Solve The Murder 16_ leaves
    /// two and 4__ three; Broadcast _02 M__ seven, _02 M23 two, G13 then one, _05 K__ none; Beguile moon star one;
    /// Decoder Skull 736 · Spiral 48_ two.
    /// </summary>
    public static AnswerStore CreateStore(Func<AnswerTable, string?>? save = null)
    {
        var at = new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero);
        var table = AnswerTable.Empty
            .Put(new AnswerEntry("NEW_MT01", "396396", "Taç 1, Kupa 5", "Easy", at))
            .Put(new AnswerEntry("RES_MT01", "978978", "266", "Easy", at))
            .Put(new AnswerEntry("TSR_MT01", "215215", "C01 I14 L25", "Normal", at))
            .Put(new AnswerEntry("FPI_MT01", "77077", "moon spades heart moon", "Normal", at))
            .Put(new AnswerEntry("FPI_MT02", "807807", "4|IllusionCube.sharing.4 Library.water.7 RabbitBedroom.book.2 QueenThrone.apple.9|Showroom.brushteeth.3 KitchenStorage.water.6 UpsideChurch.sharing.5 ChildDorm.book.1|WallOfEyes.dumbbells.8 CarrotStorage.sleep.2 SpaceStation.washhands.7 Storm.cleaning.4", "Easy", at))
            .Put(new AnswerEntry("FPI_MT02", "808808", "4|IllusionCube.sharing.4 Library.water.7 RabbitBedroom.book.2 QueenThrone.apple.9|Showroom.brushteeth.3 KitchenStorage.water.6 UpsideChurch.sharing.5 ChildDorm.book.1|", "Easy", at))
            .Put(new AnswerEntry("FPI_MT02", "809809", "2|IllusionCube.sharing.4 Library.water.7|Showroom.brushteeth.3 KitchenStorage.water.6|WallOfEyes.dumbbells.8 CarrotStorage.sleep.2", "Easy", at))
            .Put(new AnswerEntry("MHS_MT01", "282282", "Triangle 438 · Skull 345 · Sun 574", "Normal", at))
            .Put(new AnswerEntry("CHJ_MT02", "713713", "Skull 736 · Spiral 486 · Triangle 139 · Star 861 · Sun 470", "Hard", at))
            .Put(new AnswerEntry("MH_Trial", "418418", "Eye 615 · Skull 482 · Spiral 207 · Sun 931", "Normal", at));
        foreach (var (trial, seed, code) in CandidateCodes)
            table = table.Put(new AnswerEntry(trial, seed, code, "Normal", at));
        return new AnswerStore(table, save ?? (_ => null));
    }

    // Invented archive codes for the piece candidates (seeds n×1001, so each has its short form).
    static readonly (string Trial, string Seed, string Code)[] CandidateCodes =
    {
        ("RES_MT01", "104104", "162"),
        ("RES_MT01", "337337", "169"),
        ("RES_MT01", "561561", "405"),
        ("RES_MT01", "602602", "418"),
        ("RES_MT01", "845845", "471"),
        ("RES_MT01", "918918", "733"),
        ("TSR_MT01", "112112", "A02 G13 M23"),
        ("TSR_MT01", "245245", "B02 H11 M24"),
        ("TSR_MT01", "389389", "D02 F15 M21"),
        ("TSR_MT01", "403403", "A02 J12 M22"),
        ("TSR_MT01", "556556", "C02 G14 M25"),
        ("TSR_MT01", "678678", "E02 I13 M23"),
        ("TSR_MT01", "791791", "B02 F11 M22"),
        ("TSR_MT01", "834834", "D05 H12 N24"),
        ("TSR_MT01", "967967", "A03 I15 K21"),
        ("FPI_MT01", "131131", "moon star fire crown"),
        ("FPI_MT01", "424424", "moon eye fire bunny"),
        ("FPI_MT01", "707707", "diamond star club eye"),
        ("CHJ_MT02", "250250", "Skull 736 · Spiral 482 · Triangle 905 · Star 317 · Sun 268"),
        ("CHJ_MT02", "493493", "Skull 736 · Spiral 159 · Triangle 640 · Star 823 · Sun 094"),
        ("CHJ_MT02", "816816", "Skull 211 · Spiral 486 · Triangle 377 · Star 552 · Sun 618"),
    };

    /// <summary>
    /// Community codes with what the server says about them (release 1.3.0), for the views that draw the source line and
    /// the vote row: five of <see cref="CreateStore"/>'s known codes, so over that store they are the codes it shows (the
    /// equal own copies drop out). Solve The Murder (RES_MT01 978978) added by a player with a full card and up-voted by
    /// the caller; TSR_MT01 215215 from the base archive (no <c>by</c>) and down-voted by the caller; Beguile (FPI_MT01
    /// 77077) added by a player without a stats profile; NEW_MT01 396396 by a player at prestige 0 (the level only). With
    /// <paramref name="contributors"/> of <see cref="Contributors"/> (0: none).
    /// </summary>
    public static CommunityCodes Community(int contributors = 30)
    {
        var at = new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero);
        return CommunityCodes.Create("preview", new (AnswerEntry, CodeMeta?)[]
        {
            (new AnswerEntry("RES_MT01", "978978", "266", null, at), new CodeMeta(new PlayerCard("Kadrxy 620km/h", 38, 12, 45), 3, 0, CodeVote.Up)),
            (new AnswerEntry("TSR_MT01", "215215", "C01 I14 L25", null, at), new CodeMeta(null, 1, 2, CodeVote.Down)),
            (new AnswerEntry("FPI_MT01", "77077", "moon spades heart moon", null, at), new CodeMeta(new PlayerCard("Moth", null, null, null), 0, 0, CodeVote.None)),
            (new AnswerEntry("NEW_MT01", "396396", "Taç 1, Kupa 5", null, at), new CodeMeta(new PlayerCard("Rook", 5, 0, 23), 2, 1, CodeVote.None)),
            (new AnswerEntry("CHJ_MT02", "713713", "Skull 736 · Spiral 486 · Triangle 139 · Star 861 · Sun 470", null, at), new CodeMeta(new PlayerCard("Nightshift", 17, 7, 14), 4, 1, CodeVote.None)),
        }, Contributors(contributors));
    }

    /// <summary>An in-memory draft store for the --preview window and RenderPreview: it starts empty and never writes.</summary>
    public static DraftStore CreateDrafts(DraftTable? initial = null) => new(initial ?? DraftTable.Empty, _ => null);

    static readonly ImmutableList<string> Modifiers =
        ImmutableList.Create("BurningBarrelSecondaryObjective", "TrappedDoors", "ExitRush");

    /// <summary>A running trial for the preview (<paramref name="seed"/> null: no seed in the log).</summary>
    public static TrialState Trial(string id, string difficulty, string? seed, DateTime startedAt) =>
        new(true, id, difficulty, seed, startedAt, null, Modifiers);

    /// <summary>
    /// The cycle of the --preview window: NEW_MT01 (an id the catalog does not know) with a stored code (shown read-only) and
    /// without (the soon panel), RES known and entry, TSR known and entry, FPI_MT01 (Beguile) known and entry, FPI_MT02 (Win the Truth, four
    /// players) known and entry, RES without a seed in the log (the notepad, its run started at <paramref name="startedAt"/>),
    /// ORS_MT01 (no code), ... and last a seedless
    /// Broadcast run (its notepad narrows the store's invented codes). New states go at the end, so the existing indices
    /// (and the renders that use them) stay.
    /// </summary>
    public static TrialState[] Cycle(DateTime startedAt) => new[]
    {
        Trial("NEW_MT01", "Easy", "396396", startedAt),
        Trial("NEW_MT01", "Easy", "35035", startedAt),
        Trial("RES_MT01", "Easy", "978978", startedAt),
        Trial("RES_MT01", "Insane", "412412", startedAt),
        Trial("TSR_MT01", "Normal", "215215", startedAt),
        Trial("TSR_MT01", "Normal", "123123", startedAt),
        Trial("FPI_MT01", "Normal", "77077", startedAt),
        Trial("FPI_MT01", "Normal", "88088", startedAt),
        Trial("FPI_MT02", "Easy", "807807", startedAt) with { Players = 4 },
        Trial("FPI_MT02", "Easy", "810810", startedAt) with { Players = 4 },
        Trial("RES_MT01", "Easy", null, startedAt) with { RunStart = startedAt },
        Trial("ORS_MT01", "Hard", "512512", startedAt),
        Trial("MHS_MT01", "Normal", "282282", startedAt),
        Trial("MHS_MT01", "Hard", "771771", startedAt),
        Trial("CHJ_MT02", "Hard", "713713", startedAt),
        Trial("CHJ_MT02", "Hard", "714714", startedAt),
        Trial("MH_Trial", "Normal", "418418", startedAt) with { Players = 4 },
        Trial("MH_Trial", "Normal", "419419", startedAt) with { Players = 4 },
        Trial("SR_Trial", "Normal", "396396", startedAt),
        Trial("TSR_MT01", "Normal", null, startedAt) with { RunStart = startedAt },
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

    /// <summary>
    /// A last trial for the lobby: Solve The Murder (RES_MT01), Easy, ended after 4:05, region and ping of
    /// <see cref="Network"/>. With seed 978978 the preview store has its code (266); with 296296 it has none; with null
    /// the log had no seed (its run started when the trial did).
    /// </summary>
    public static LastTrial Last(string? seed)
    {
        var started = new DateTime(2026, 12, 6, 13, 50, 0);
        var state = new TrialState(true, "RES_MT01", "Easy", seed, started, started + TimeSpan.FromSeconds(245), Modifiers);
        return new LastTrial(seed is null ? state with { RunStart = started } : state, Network);
    }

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

    /// <summary>A made-up Hunt in round 1, seen by <c>Player1</c>: <c>--preview</c> shows its rival panel during the trial cycle.</summary>
    public static MatchRoster Match() => new(
        Enumerable.Range(1, 8)
            .Select(n => new MatchPlayer("11111111-1111-4111-8111-0000000000" + n.ToString("00"), "Player" + n, n - 1, n == 1))
            .ToImmutableList(),
        "programHunt", 1);

    /// <summary>What the rival panel's miniature draws: two made-up names, round 1.</summary>
    public static RivalPanelModel RivalSample() => new(new[] { "Player5", "Player6" }, 1, HuntRole.Imposter);

    /// <summary>Everything one picker miniature renders.</summary>
    public sealed record MiniatureData(LiveContent Content, TrialState State, NetworkInfo Network, DateTime Now, AnswerStore Store);

    /// <summary>
    /// The fixed sample for a picker miniature: Solve The Murder (RES_MT01), seed 978978, Easy, Asya (Singapur), ping 60,
    /// 3:12 elapsed, known code 266. A fresh in-memory store (save is a no-op) per call.
    /// </summary>
    public static MiniatureData Miniature()
    {
        var now = new DateTime(2026, 12, 6, 14, 3, 12);
        var state = Trial("RES_MT01", "Easy", "978978", now - TimeSpan.FromSeconds(192));
        var at = new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero);
        var table = AnswerTable.Empty.Put(new AnswerEntry("RES_MT01", "978978", "266", "Easy", at));
        return new MiniatureData(
            LiveScreen.For(true, true, GameScene.Lobby, state),
            state,
            new NetworkInfo("ap-southeast-1", 60),
            now,
            new AnswerStore(table, _ => null));
    }

    /// <summary>
    /// What every island-design miniature in Ayarlar > Tasarım draws: an ended Sentence the Prosecuted run (CHJ_MT02, Davalıyı Cezalandır; Adliye, Giriş; 2:59, A- 10200, success)
    /// with the info row on (map, difficulty, result). The run keeps its two modifiers (Easy Mode, Large Gifts), which the island no longer
    /// draws. Built fresh so it speaks the active language.
    /// </summary>
    public static IslandModel IslandSample()
    {
        var started = new DateTime(2026, 12, 6, 14, 0, 0);
        var ended = started + TimeSpan.FromSeconds(179);
        var state = Trial("CHJ_MT02", "Easy", null, started) with
        {
            EndedAt = ended,
            Modifiers = ImmutableList.Create("EasyMode", "LargeGiftsSecondaryObj"),
            Result = new TrialResult("A-", 10200),
            Outcome = TrialOutcome.Success,
            RunStart = started,
        };
        var input = new IslandInput(state, Network, null, ended + TimeSpan.FromSeconds(3), null, AnswerTable.Empty) { Info = true };
        return IslandView.For(input) ?? throw new InvalidOperationException("the island sample has no model.");
    }

    /// <summary>
    /// What the modifier panel's miniature and the harness draw: five modifiers with the game's art (a level 2 one among them) and
    /// <c>LimitedIntel</c>, which has no art (the fallback cell), labels in the active language.
    /// </summary>
    public static IReadOnlyList<IslandModifier> PanelSample() =>
        new[] { "BadTrip1", "ColdMines", "PrimeTime", "NoPlaceToHide2", "LimitedIntel", "CollectGifts" }
            .Select(id => new IslandModifier(id, ModifierNames.Text(id))).ToArray();

    // The contributors sample (mockup D): name, codes, icon, prestige, level. Null icon: the generic avatar; prestige 0:
    // the level alone; an icon outside 00-76 (90) also draws the generic avatar.
    static readonly (string Name, int Count, int? Icon, int? Prestige, int? Level)[] Sample =
    {
        ("Kadrxy 620km/h", 41, 38, 12, 45), ("Nightshift", 27, 17, 7, 14), ("Pinewood", 19, 47, 14, 27),
        ("Sola", 12, 2, 5, 40), ("Kestrel", 11, 32, 12, 53), ("Vanta", 9, 62, 3, 6), ("Ruby", 9, 11, 10, 19),
        ("Glitch", 8, null, null, null), ("Hollow", 7, 5, 8, 45), ("Marrow", 7, 23, 15, 58), ("Static Moth", 6, 74, 6, 11),
        ("Wren", 6, 0, 13, 24), ("Cinder", 5, 41, 4, 37), ("Ashgrove", 5, 56, 11, 50), ("Lantern", 5, 68, 2, 3),
        ("Ozzy", 4, null, null, null), ("Tamsin", 4, 29, 0, 29), ("Rook", 4, 8, 7, 42), ("Velvet", 3, 53, 14, 55),
        ("Saltwater", 3, 14, 5, 8), ("Juniper", 3, 35, 12, 21), ("Ember", 3, 76, 3, 34), ("Quill", 2, 20, 10, 47),
        ("Nox", 2, 90, 0, 12), ("Briar", 2, 44, 8, 13), ("Moss", 2, 59, 15, 26), ("Pixel", 1, 26, 0, 39),
        ("Sable", 1, 65, 13, 52), ("Thistle", 1, 3, 4, 5), ("Indigo", 1, 71, 11, 18),
    };

    static readonly string[] NameStarts = { "Grim", "Quiet", "Rusty", "Pale", "Lucky", "Hollow", "Neon", "Feral", "Velvet", "Cold" };
    static readonly string[] NameEnds = { "Fox", "Wick", "Static", "Moth", "Patient", "Ward", "Rabbit", "Needle", "Crow", "Tape" };

    /// <summary>
    /// Fake contributors, most codes first: the mockup's 30 people, then generated names with one code each, mixed avatars
    /// (00-76, a few generic ones) and mixed prestige (0 and above).
    /// </summary>
    public static IReadOnlyList<Contributor> Contributors(int count = 30)
    {
        var list = new List<Contributor>();
        for (var i = 0; i < count; i++)
        {
            if (i < Sample.Length)
            {
                var (name, codes, icon, prestige, level) = Sample[i];
                list.Add(new Contributor(new PlayerCard(name, icon, prestige, level), codes));
                continue;
            }
            var n = i - Sample.Length;
            var generated = NameStarts[n % NameStarts.Length] + " " + NameEnds[(n / NameStarts.Length + n) % NameEnds.Length]
                + (n >= NameStarts.Length * NameEnds.Length ? " " + (n / (NameStarts.Length * NameEnds.Length) + 1) : "");
            int? avatar = n % 9 == 4 ? null : (n * 7 + 3) % 77;
            list.Add(new Contributor(new PlayerCard(generated, avatar, n % 4 == 0 ? 0 : n % 16, 1 + (n * 13) % 60), 1));
        }
        return list;
    }
}
