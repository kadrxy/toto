namespace TrialsOverlay.Core.Tests;

// The match summary from the scoring block (game info panels, task 2). Names and ids are made up.
public sealed class MatchSummaryTests : TempLogTestBase
{
    const string Ts = "[2026.12.25-10.00.00:000][101]";

    static string Id(int n) => $"11111111-1111-4111-8111-0000000000{n:00}";

    static string Start(string trial = "SMC_Hunt", string mode = "Hunt") => Ts + "RB:  Scoring: End of trial programHunt " + trial + ", mode " + mode;
    static string Player(string name, int n, int team = 1, string grade = "APlus") =>
        Ts + "RB:  Scoring:   Player " + name + ", profile " + Id(n) + ", Team" + team + ", grade " + grade + " (1.000)";
    static string Round(int n, string role, string grade) => Ts + "RB:  Scoring:     Round " + n + ", " + role + ", grade " + grade + " (0.500)";
    static string Item(string key, int score, int count = 1) =>
        Ts + "RB:  Scoring:       " + key + " \"text ({count})\" x" + count + ", score " + score + " [0, inf], xp 0 [0, inf]";

    static MatchSummary? Tally(int? local, params string[] lines)
    {
        var tally = new ScoringTally();
        foreach (var line in lines)
        {
            var e = LogParser.Parse(line + "\r");
            if (e is ScoringStartEvent start) tally.Start(start); else if (e is not null) tally.Add(e);
        }
        return tally.Summary(local is { } n ? Id(n) : null);
    }

    static string[] Names(IReadOnlyList<SummaryPlayer> team) => team.Select(p => p.Name).ToArray();

    [Fact] public void Four_players_make_one_team_by_score()
    {
        var s = Tally(2, Start("CHJ_MT02", "Standard"),
            Player("Player1", 1), Item("A", 10), Player("Player2", 2), Item("A", 30), Player("Player4", 4), Item("A", 20), Player("Player3", 3), Item("A", 20))!;
        Assert.Equal(("CHJ_MT02", "Standard"), (s.TrialId, s.Mode));
        Assert.Equal(["Player2", "Player3", "Player4", "Player1"], Names(Assert.Single(s.Teams)));
        Assert.Equal([false, true, false, false], s.Players.Select(p => p.IsLocal));
    }

    [Fact] public void A_hunt_puts_the_local_team_first()
    {
        var s = Tally(2, Start(), Player("Player1", 1), Item("A", 90), Player("Player2", 2, team: 2), Item("A", 10))!;
        Assert.Equal(["Player2"], Names(s.Teams[0]));
        Assert.Equal(["Player1"], Names(s.Teams[1]));
    }

    [Fact] public void An_invasion_has_two_teams()
    {
        var s = Tally(1, Start("SMC_MT02", "Standard"), Player("Player1", 1), Player("Player2", 2, team: 2), Player("Player3", 3, team: 2))!;
        Assert.Equal([1, 2], s.Teams.Select(t => t.Count));
    }

    [Fact] public void Rounds_carry_role_and_grade()
    {
        var s = Tally(1, Start(), Player("Player1", 1), Round(1, "Reagent", "APlus"), Item("A", 1), Round(2, "Imposter", "BMinus"))!;
        Assert.Equal([new SummaryRound(1, HuntRole.Reagent, "A+"), new SummaryRound(2, HuntRole.Imposter, "B-")], s.Players[0].Rounds);
    }

    [Fact] public void Items_of_both_rounds_add_up_as_the_result_does()
    {
        Write("Log file open\r\n" + Ts + "LogLoad: LoadMap: 10.0.0.1:7777/Game/Maps/Global/OPP_Persistent\r\n"
            + Ts + "RB:  [local] Player Init Replicated. Player Id = Player1 [a1B2c] [" + Id(1) + "],  Player Slot = 0, IsLocallyControlled = Yes \r\n"
            + InfoLine + Block(Player("Player1", 1, grade: "BPlus"), Round(1, "Reagent", "APlus"), Item("A", 4500, 9), Item("B", -500),
                Round(2, "Imposter", "BMinus"), Item("C", 1000), Player("Player2", 2, team: 2), Item("A", 7)));
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        var me = m.Summary!.Players.Single(p => p.IsLocal);
        Assert.Equal(new TrialResult(me.Grade, me.Score), m.State.Result);
        Assert.Equal(new TrialResult("B+", 5000), m.State.Result);
    }

    [Fact] public void Rigs_are_distinct_and_in_order()
    {
        var s = Tally(1, Start(), Player("Player1", 1), Item("Skill_Spec_X", 0), Item("Skill_Amp_AffectedEnemy", 0), Item("Skill_Pharma_X", 1),
            Item("Skill_Amp_AffectedPlayer", 100), Item("Skill_HackingRig_X", 0), Item("Skill_DoorBlocker_X", 0), Item("Skill_Chem_X", 0))!;
        Assert.Equal([RigId.Stun, RigId.Blind, RigId.Barricade, RigId.Jammer, RigId.Heal, RigId.XRay], s.Players[0].Rigs);
    }

    // The keys of the owner's Hunt matches (the logs of 2026-12-19 to 2026-12-26).
    [Fact] public void Imposter_tools_follow_the_rigs()
    {
        var s = Tally(1, Start(), Player("Player1", 1), Item("Imposter_ExPopAttractor_Used", 0), Item("Imposter_Mimic_Used", 0),
            Item("Imposter_MotionDetector_Triggered", 1), Item("Imposter_MotionDetector_Deployed", 1), Item("Imposter_BearTrap_Deployed", 1),
            Item("Imposter_Stim_Used", 1), Item("Skill_Pharma_AffectedPlayer", 1))!;
        Assert.Equal([RigId.Heal, RigId.Stim, RigId.SteelTrap, RigId.MotionSensor, RigId.Disguise, RigId.Lure], s.Players[0].Rigs);
        Assert.Equal([RigId.Stim, RigId.SteelTrap, RigId.MotionSensor, RigId.Disguise, RigId.Lure], Enum.GetValues<RigId>().Where(Rigs.IsTool));
    }

    [Theory]
    [InlineData("Imposter_Stab")]
    [InlineData("Imposter_UsedMonsterCloset")]
    [InlineData("Reagent_BearTrap_Hit")]    // the trapped Reagent's line, not the trapper's
    [InlineData("KilledByImposter")]
    public void Another_deed_is_no_tool(string key) => Assert.Null(Rigs.Of(key));

    [Fact] public void An_unknown_skill_is_left_out()
    {
        Assert.Null(Rigs.Of("Skill_Other_X"));
        Assert.Null(Rigs.Of("UsedItem_Battery"));
        Assert.Empty(Tally(1, Start(), Player("Player1", 1), Item("Skill_Other_X", 5))!.Players[0].Rigs);
    }

    [Fact] public void A_block_written_twice_counts_once()
    {
        string[] block = [Start(), Player("Player1", 1), Round(1, "Reagent", "A"), Item("A", 5)];
        var s = Tally(1, [.. block, .. block])!;
        var p = Assert.Single(s.Players);
        Assert.Equal((5, 1), (p.Score, p.Rounds.Count));
    }

    [Fact] public void A_block_without_players_gives_none()
    {
        Assert.Null(Tally(1, Start()));
        Assert.Null(Tally(1));
    }

    [Fact] public void Without_a_local_player_teams_keep_their_order()
    {
        var s = Tally(null, Start(), Player("Player2", 2, team: 2), Item("A", 90), Player("Player1", 1))!;
        Assert.Equal([1, 2], s.Teams.Select(t => t[0].Team));
    }

    [Fact] public void Names_are_cleaned()
    {
        var s = Tally(1, Start(), Player("a\u202Eb", 1), Player("\u200B", 2), Item("A", 3), Player(new string('n', 100), 3))!;
        Assert.Equal(["ab", new string('n', LocalPlayer.MaxName)], Names(s.Players));
        Assert.Equal(0, s.Players[0].Score);   // the dropped player's items are not the player's before it
    }

    // A name is a stranger's text: it cannot give itself another id, team or grade, or become another line.
    [Theory]
    [InlineData("x, profile 11111111-1111-4111-8111-000000000009, Team2, grade F (0.000)")]
    [InlineData("RB:  Scoring: End of trial a b, mode c")]
    [InlineData("x]RB:  Scoring:     Round 2, Imposter, grade F (0.000)")]
    [InlineData("\"q\" x9, score 999 [")]
    [InlineData("GamePhase changed to RoundCompleting")]
    [InlineData("LogExit: Exiting.")]
    [InlineData("Variator Active: MirrorWorld")]
    [InlineData("Player Init Replicated, IsLocallyControlled = Yes")]
    public void A_hostile_name_changes_nothing_but_the_name(string name)
    {
        var e = Assert.IsType<ScoringPlayerEvent>(LogParser.Parse(Player(name, 1, team: 1, grade: "BMinus") + "\r"));
        Assert.Equal((Id(1), 1, "BMinus"), (e.ProfileId, e.Team, e.GradeId));
    }

    [Theory]
    [InlineData("LogTemp: RB:  Scoring: End of trial a b, mode c")]
    [InlineData("RB:  Something RB:  Scoring: End of trial a b, mode c")]
    public void A_line_that_only_quotes_a_scoring_line_is_none(string text) => Assert.Null(LogParser.Parse(Ts + text));

    // ---- through the monitor ----

    const string InfoLine = Ts + "RB:  GameStageInfo changed. Program ID: programHunt, Trial ID: SMC_Hunt, Program difficulty: Insane, Seed: 0\r\n";
    const string Map = Ts + "LogLoad: LoadMap: 10.0.0.1:7777/Game/Maps/Global/OPP_Persistent\r\n";
    const string Lobby = Ts + "LogLoad: LoadMap: 10.0.0.1:7777/Game/Maps/Lobby/Lobby_Persistent\r\n";

    static string Block(params string[] lines) => Start() + "\r\n" + string.Concat(lines.Select(l => l + "\r\n"));

    [Fact] public void The_summary_survives_the_lobby_and_a_rotation()
    {
        Write("Log file open, 12/25/26 10:00:00\r\n" + Map + InfoLine + Block(Player("Player1", 1)));
        var m = new TrialMonitor(new LogTailer(path));
        Assert.True(m.Poll());
        var summary = m.Summary!;
        Append(Lobby + Block(Player("Player2", 2)));   // a block with no trial running is ignored
        m.Poll();
        Assert.Same(summary, m.Summary);
        Write("Log file open, 12/25/26 11:00:00\r\n");
        m.Poll();
        Assert.Same(summary, m.Summary);
    }

    [Fact] public void The_next_trial_replaces_it()
    {
        Write("Log file open\r\n" + Map + InfoLine + Block(Player("Player1", 1)) + Lobby);
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Assert.Equal(["Player1"], Names(m.Summary!.Players));
        Append(Map + InfoLine + Start() + "\r\n");
        m.Poll();
        Assert.Equal(["Player1"], Names(m.Summary!.Players));   // no player yet
        Append(Player("Player2", 2) + "\r\n");
        Assert.True(m.Poll());
        Assert.Equal(["Player2"], Names(m.Summary!.Players));
    }

    [Theory]
    [InlineData("tr-TR", 14250, "14.250")]
    [InlineData("en-US", 14250, "14,250")]
    [InlineData("tr-TR", -500, "-500")]
    public void The_score_is_grouped_as_the_language_writes_it(string language, int score, string expected) =>
        Assert.Equal(expected, Scored(score).ScoreText(Locales.Culture(language)));

    [Fact] public void A_score_holds_no_invisible_character()
    {
        foreach (var language in Locales.All)
            Assert.DoesNotContain(Scored(-14250).ScoreText(Locales.Culture(language)),
                c => char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);
    }

    static SummaryPlayer Scored(int score) => new("Player1", 1, "A", score, Array.Empty<SummaryRound>(), Array.Empty<RigId>(), false);

    [Fact] public void A_run_that_ends_without_a_block_clears_it()
    {
        Write("Log file open\r\n" + Map + InfoLine + Block(Player("Player1", 1)) + Lobby + Map + InfoLine);
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Assert.Equal(["Player1"], Names(m.Summary!.Players));   // the new run is still going
        Append(Lobby);
        Assert.True(m.Poll());
        Assert.Null(m.Summary);
    }
}
