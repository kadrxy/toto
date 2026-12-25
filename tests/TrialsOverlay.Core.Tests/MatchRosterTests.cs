namespace TrialsOverlay.Core.Tests;

// The players of the match, from "Player Init Replicated" (game info panels, task 1). Names and ids are made up. A name is
// text from a stranger: it may hold anything, the game's own markers included.
public sealed class MatchRosterTests : TempLogTestBase
{
    const string Ts = "[2026.12.25-10.00.00:000][101]";

    static string Id(int n) => $"11111111-1111-4111-8111-0000000000{n:00}";

    static string Line(string name, int n, int slot, bool local = false, string? shown = null) =>
        Ts + "RB:  [" + (shown ?? (local ? "local" : name)) + "] Player Init Replicated. Player Id = " + name + " [a1B2c] [" + Id(n) + "],  Player Slot = " + slot
        + ", IsLocallyControlled = " + (local ? "Yes " : "No ");

    static LogEvent Player(int n, int slot, bool local = false) => LogParser.Parse(Line("Player" + n, n, slot, local))!;

    static StageInfoEvent Info(string program = "programHunt") => new(null, program, "SMC_Hunt", "Insane", null);
    static PhaseChangedEvent Phase(string phase) => new(null, phase);

    static MatchRoster After(params LogEvent[] events) => events.Aggregate(MatchRoster.Empty, (r, e) => r.Apply(e));

    // Four a side: ids 1-4 in slots 0-3, ids 5-8 in slots 4-7; the local player is the one with this id.
    static LogEvent[] Lobby(int local) =>
        Enumerable.Range(1, 8).Reverse().Select(n => Player(n, n - 1, n == local)).ToArray();

    // ---- the line ----

    [Fact] public void A_remote_line_gives_the_player_and_slot()
    {
        var e = Assert.IsType<MatchPlayerEvent>(LogParser.Parse(Line("Moth 99km/h", 2, 14) + "\r"));
        Assert.Equal((Id(2), "Moth 99km/h", 14), (e.ProfileId, e.Name, e.Slot));
        Assert.Equal(new DateTime(2026, 12, 25, 10, 0, 0, 0), e.Time);
    }

    [Theory]
    [InlineData("A [B] C")]
    [InlineData("x] [y")]
    [InlineData("a, \"b\", IsLocallyControlled = Yes")]
    public void A_remote_name_is_kept_whole(string name) =>
        Assert.Equal(name, Assert.IsType<MatchPlayerEvent>(LogParser.Parse(Line(name, 2, 5))).Name);

    [Fact] public void A_remote_name_is_cleaned_cut_and_needed()
    {
        Assert.Equal("ab", Assert.IsType<MatchPlayerEvent>(LogParser.Parse(Line("a\u202Eb", 2, 5))).Name);
        Assert.Equal(LocalPlayer.MaxName, Assert.IsType<MatchPlayerEvent>(LogParser.Parse(Line(new string('n', 200), 2, 5))).Name.Length);
        Assert.Null(LogParser.Parse(Line("\u200B", 2, 5)));
    }

    [Fact] public void A_name_that_looks_like_a_log_line_keeps_its_own_id()
    {
        var hostile = "y] Player Init Replicated. Player Id = z [abcde] [" + Id(9) + "],  Player Slot = 1, IsLocallyControlled = Yes";
        var e = Assert.IsType<MatchPlayerEvent>(LogParser.Parse(Line(hostile, 2, 14, shown: "x")));
        Assert.Equal((Id(2), 14), (e.ProfileId, e.Slot));
        // The same name in both places, as the game writes it.
        e = Assert.IsType<MatchPlayerEvent>(LogParser.Parse(Line(hostile, 2, 6)));
        Assert.Equal((Id(2), 6), (e.ProfileId, e.Slot));
    }

    [Theory]
    [InlineData("LogExit: Exiting.")]
    [InlineData("Variator Active: MirrorWorld")]
    [InlineData("GamePhase changed to RoundCompleting")]
    [InlineData("Server GamePhase changed to StageStarted but forcing populating state")]
    [InlineData("LogLoad: LoadMap: /Game/Maps/Lobby/Lobby_Persistent")]
    [InlineData("GameStageInfo changed. Program ID: p, Trial ID: t, Program difficulty: d")]
    [InlineData("StageReady. Trial ID: t")]
    [InlineData("LogQos: Display: Current: eu-west")]
    [InlineData("RB:  Scoring: End of trial programHunt SMC_Hunt, mode Hunt")]
    public void A_name_holding_another_lines_text_is_still_a_player(string name)
    {
        Assert.IsType<MatchPlayerEvent>(LogParser.Parse(Line(name, 2, 5, shown: "x")));
        Assert.IsType<MatchPlayerEvent>(LogParser.Parse(Line(name, 2, 5)));
        Assert.Equal(Id(2), Assert.IsType<LocalPlayerEvent>(LogParser.Parse(Line(name, 2, 5, local: true))).Player.ProfileId);
    }

    [Theory]
    [InlineData("LogExit: Exiting.")]
    [InlineData("Variator Active: MirrorWorld")]
    public void A_player_line_that_is_dropped_is_no_other_event_either(string name)
    {
        Assert.Null(LogParser.Parse(Line(name, 2, 5, shown: "x").Replace(Id(2), "00000000-0000-0000-0000-000000000000")));
        Assert.Null(LogParser.Parse(Line(name + new string('n', 600), 2, 5)));
    }

    [Fact] public void A_long_hostile_line_is_read_in_bounded_time()
    {
        var name = string.Concat(Enumerable.Repeat("] Player Init Replicated. Player Id = a [b] [", 20_000));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        LogParser.Parse(Line(name, 2, 5));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), watch.Elapsed.ToString());
    }

    // ---- the roster ----

    [Theory]
    [InlineData(2, new[] { "Player5", "Player6", "Player7", "Player8" })]   // local in slot 1
    [InlineData(7, new[] { "Player1", "Player2", "Player3", "Player4" })]   // local in slot 6
    public void Rivals_are_the_other_half_in_slot_order(int local, string[] expected)
    {
        var roster = After([.. Lobby(local), Info()]);
        Assert.Equal(expected, roster.Rivals()!.Names);
        Assert.Equal(1, roster.Rivals()!.Round);
    }

    [Fact] public void Rivals_compare_by_value()
    {
        var a = After([.. Lobby(1), Info()]).Rivals();
        var b = After([.. Lobby(1), Info()]).Rivals();
        Assert.Equal(a, b);
        Assert.Equal(a!.GetHashCode(), b!.GetHashCode());
        Assert.NotEqual(a, After([.. Lobby(1), Info(), Player(9, 7)]).Rivals());
    }

    [Fact] public void A_repeated_line_keeps_the_instance()
    {
        var roster = After(Player(1, 0, true), Player(2, 4));
        Assert.Same(roster, roster.Apply(Player(2, 4)));
        Assert.Same(roster, roster.Apply(Player(1, 0, true)));
        Assert.Same(roster, roster.Apply(Phase("StageStarted")));
        Assert.Same(MatchRoster.Empty, MatchRoster.Empty.Apply(new GameExitEvent(null)));
    }

    [Fact] public void A_reconnect_in_another_slot_leaves_one_row()
    {
        var roster = After(Player(1, 0, true), Player(2, 4), Info(), Player(2, 5));
        Assert.Equal(["Player2"], roster.Rivals()!.Names);
        Assert.Equal(2, roster.Players.Count);
        Assert.Equal(5, roster.Players.Single(p => p.ProfileId == Id(2)).Slot);
    }

    [Fact] public void A_taken_slot_drops_its_old_player()
    {
        var roster = After(Player(1, 0, true), Player(2, 4), Info(), Player(3, 4));
        Assert.Equal(["Player3"], roster.Rivals()!.Names);
        Assert.Equal(2, roster.Players.Count);
    }

    [Fact] public void A_lobby_slot_above_seven_gives_no_rivals() =>
        Assert.Null(After(Player(1, 0, true), Player(2, 4), Player(3, 8), Info()).Rivals());

    [Fact] public void No_local_player_or_nobody_across_gives_no_rivals()
    {
        Assert.Null(After(Player(2, 4), Info()).Rivals());
        Assert.Null(After(Player(1, 0, true), Player(2, 1), Info()).Rivals());
        Assert.Null(MatchRoster.Empty.Rivals());
    }

    [Fact] public void Another_program_has_no_rivals() =>
        Assert.Null(After([.. Lobby(1), Info("programCoreCH")]).Rivals());

    // ---- the round ----

    [Fact] public void Round_one_rivals_of_team_one_are_imposters()
    {
        // Local in the second half: the rivals are team 1, Reagent in round 1. Local in the first half: team 2, Imposter.
        Assert.Equal(HuntRole.Reagent, After([.. Lobby(5), Info()]).Rivals()!.Role);
        Assert.Equal(HuntRole.Imposter, After([.. Lobby(1), Info()]).Rivals()!.Role);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Roles_swap_after_RoundCompleting(bool ending)
    {
        LogEvent[] round = ending
            ? [Phase("StageStarted"), Phase("StageEnding"), Phase("RoundCompleting")]
            : [Phase("StageStarted"), Phase("RoundCompleting")];
        var rivals = After([.. Lobby(1), Info(), .. round, new ServerPhaseNoteEvent(null, "StageReset")]).Rivals()!;
        Assert.Equal((2, HuntRole.Reagent), (rivals.Round, rivals.Role));
        rivals = After([.. Lobby(5), Info(), .. round]).Rivals()!;
        Assert.Equal((2, HuntRole.Imposter), (rivals.Round, rivals.Role));
    }

    [Fact] public void After_round_two_there_is_no_role()
    {
        var roster = After([.. Lobby(1), Info(), Phase("RoundCompleting"), Phase("RoundCompleting")]);
        Assert.Null(roster.Rivals()!.Round);
        Assert.Null(roster.Rivals()!.Role);
        Assert.Same(roster, roster.Apply(Phase("RoundCompleting")));
    }

    [Fact] public void A_match_joined_in_progress_has_no_role()
    {
        var roster = After([.. Lobby(1), new ServerPhaseNoteEvent(null, "StageStarted"), Info()]);
        Assert.Equal((null, null), (roster.Rivals()!.Round, roster.Rivals()!.Role));
        Assert.Null(roster.Apply(Phase("RoundCompleting")).Rivals()!.Round);
        // The note after the stage info is no join mark.
        Assert.Equal(1, After([.. Lobby(1), Info(), new ServerPhaseNoteEvent(null, "StageStarted")]).Rivals()!.Round);
    }

    [Fact] public void The_scoring_block_ends_the_panel()
    {
        var roster = After([.. Lobby(1), Info(), new ScoringStartEvent(null, "SMC_Hunt", "Hunt")]);
        Assert.Null(roster.Rivals());
        Assert.NotNull(roster.Apply(Info()).Rivals());
    }

    [Fact] public void A_new_map_or_an_exit_empties_the_roster()
    {
        var roster = After([.. Lobby(1), new ServerPhaseNoteEvent(null, "StageStarted"), Info()]);
        foreach (var e in new LogEvent[] { new MapLoadEvent(null, MapKind.MainMenu), new MapLoadEvent(null, MapKind.Lobby), new MapLoadEvent(null, MapKind.Trial), new GameExitEvent(null) })
            Assert.Same(MatchRoster.Empty, roster.Apply(e));
    }

    // ---- through the monitor ----

    const string Header = "Log file open, 12/25/26 10:00:00\r\n";
    const string Map = Ts + "LogLoad: LoadMap: 10.0.0.1:7777/Game/Maps/Global/OPP_Persistent\r\n";
    const string InfoLine = Ts + "RB:  GameStageInfo changed. Program ID: programHunt, Trial ID: SMC_Hunt, Program difficulty: Insane, Seed: 0\r\n";

    static string HuntStart => Header + Map + Line("Player1", 1, 0, local: true) + "\r\n" + Line("Player2", 2, 4) + "\r\n" + InfoLine;

    [Fact] public void The_monitor_keeps_the_roster_and_reports_a_change()
    {
        Write(HuntStart);
        var m = new TrialMonitor(new LogTailer(path));
        Assert.True(m.Poll());
        Assert.Equal(["Player2"], m.Roster.Rivals()!.Names);
        Assert.False(m.Poll());
        Append(Line("Player3", 3, 5) + "\r\n");
        Assert.True(m.Poll());
        Assert.Equal(["Player2", "Player3"], m.Roster.Rivals()!.Names);
        Append(Line("Player3", 3, 5) + "\r\n");
        Assert.False(m.Poll());
    }

    [Fact] public void A_rotation_empties_the_roster()
    {
        Write(HuntStart);
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Write("Log file open, 12/25/26 11:00:00\r\n");
        Assert.True(m.Poll());
        Assert.Same(MatchRoster.Empty, m.Roster);
    }
}
