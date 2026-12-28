namespace TrialsOverlay.Core.Tests;

// The end-of-trial result (the owner's runs of 2026-12-19, real anonymized OPP.log lines): the local player's grade and the sum of
// that player's item scores, kept on the run and captured into the last trial. The local player is the profile of the latest
// "[local] Player Init Replicated ... IsLocallyControlled = Yes" line.
public sealed class TrialResultTests : TempLogTestBase
{
    const string LocalLine = "[2026.12.19-21.41.47:247][  4]RB:  [local] Player Init Replicated. Player Id = LocalTester [ABCDE] [11111111-1111-4111-8111-000000000001],  Player Slot = 0, IsLocallyControlled = Yes ";
    const string Me = "11111111-1111-4111-8111-000000000001";

    // Sample 1: CHJ_MT02, one player, grade AMinus; items 25 + 100 + 50 - 25 + 10000.
    const string Chj = """
[2026.12.19-21.47.46:333][886]RB:  Scoring: End of trial programCoreCH CHJ_MT02, mode Standard
[2026.12.19-21.47.46:333][886]RB:  Scoring:   Player LocalTester, profile 11111111-1111-4111-8111-000000000001, Team1, grade AMinus (0.846)
[2026.12.19-21.47.46:335][886]RB:  Scoring:       UsedItem_Battery "{count} defa Pil kullandı" x1, score 25 [0, 625], xp 25 [0, 625]
[2026.12.19-21.47.46:335][886]RB:  Scoring:       Skill_Amp_AffectedEnemy "{count} kez Sersemletme kullandı" x1, score 100 [0, 2500], xp 25 [0, 625]
[2026.12.19-21.47.46:335][886]RB:  Scoring:       PropagandaPosterCollected "{count} propaganda posteri topladı" x1, score 50 [0, 250], xp 25 [0, 125]
[2026.12.19-21.47.46:335][886]RB:  Scoring:       TriggeredSoundTrap "{count} defa ses tuzağı tetikledi" x1, score -25 [-625, 0], xp 0 [0, 0]
[2026.12.19-21.47.46:335][886]RB:  Scoring:       CompletedStageAlive "Terapi tamamlandı" x1, score 10000 [0, 10000], xp 200 [0, 200]
""";

    // Sample 2: SMC_Hunt, four players and two rounds (an excerpt: the first player's start, the local player's whole block, the next player's line).
    const string Hunt = """
[2026.12.19-19.44.12:111][619]RB:  Scoring: End of trial programHunt SMC_Hunt, mode Hunt
[2026.12.19-19.44.12:112][619]RB:  Scoring:   Player Player1, profile 11111111-1111-4111-8111-000000000002, Team1, grade APlus (1.000)
[2026.12.19-19.44.12:112][619]RB:  Scoring:     Round 1, Reagent, grade APlus (1.000)
[2026.12.19-19.44.12:112][619]RB:  Scoring:       EnteredHidingSpot "{count} defa saklanma noktası kullandı" x2, score 0 [0, inf], xp 50 [0, inf]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       OrganSampleCollected "Organ örneği toplandı ({count}x)" x9, score 4500 [0, 10000], xp 225 [0, 500]
[2026.12.19-19.44.12:112][619]RB:  Scoring:     Round 2, Imposter, grade APlus (1.000)
[2026.12.19-19.44.12:112][619]RB:  Scoring:       Imposter_Neuroshock_Hit "Nöroşokla Ayıraç'a hasar verildi ({count} defa)" x2, score 1000 [0, 7500], xp 200 [0, 1500]
[2026.12.19-19.44.12:112][619]RB:  Scoring:   Player LocalTester, profile 11111111-1111-4111-8111-000000000001, Team1, grade BPlus (0.762)
[2026.12.19-19.44.12:112][619]RB:  Scoring:     Round 1, Reagent, grade APlus (1.000)
[2026.12.19-19.44.12:112][619]RB:  Scoring:       UsedItem_Stamina "{count} defa Adrenalin kullandı" x1, score 100 [0, 1500], xp 25 [0, 375]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       OrganSampleCollected "Organ örneği toplandı ({count}x)" x4, score 2000 [0, 10000], xp 100 [0, 500]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       FreeStabbedByImposter "Taklitçi tarafından kesik atıldı ({count} defa)" x5, score -500 [-1000, 0], xp 0 [0, 0]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       KilledByImposter "Taklitçi tarafından öldürüldü ({count} defa)" x1, score -1000 [-10000, 0], xp 0 [0, 0]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       UsedItem_Battery "{count} defa Pil kullandı" x7, score 700 [0, 1500], xp 175 [0, 375]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       MinuteAlive "Bir dakika hayatta kaldın" x6, score 3000 [0, 5000], xp 0 [0, 0]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       UsedItem_Throwable "{count} defa Tuğla/Şişe kullandı" x4, score 0 [0, inf], xp 100 [0, inf]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       HitOtherPlayerWithBottle "Bir Taklitçi'ye şişeyle vuruldu ({count} defa)" x2, score 200 [0, 1500], xp 100 [0, 750]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       Skill_Amp_AffectedEnemy "{count} kez Sersemletme kullandı" x1, score 0 [0, inf], xp 25 [0, inf]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       Skill_Amp_AffectedPlayer "Bir Taklitçi'ye karşı Sersemletme Teçhizatı kullanıldı ({count} defa)" x1, score 100 [0, 1500], xp 75 [0, 1125]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       Reagent_BearTrap_Hit "Çelik Tuzağa yakalandı ({count} defa)" x1, score -100 [-1000, 0], xp 0 [0, 0]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       SavedYourselfFromElectricTrap "{count} defa tuzaktan kurtuldu" x1, score 0 [0, inf], xp 25 [0, inf]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       UsedItem_Health "{count} defa İlaç kullandı" x2, score 200 [0, 1500], xp 50 [0, 375]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       UsedItem_Antidote "{count} defa Antidot kullandı" x1, score 100 [0, 1500], xp 25 [0, 375]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       CompletedSecondaryObjective_Organs "Tüm organ örnekleri toplandı" x1, score 5000 [0, 5000], xp 250 [0, 250]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       EnteredHidingSpot "{count} defa saklanma noktası kullandı" x1, score 0 [0, inf], xp 25 [0, inf]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       HitOtherPlayerWithBrick "Bir Taklitçi'ye tuğlayla vuruldu ({count} defa)" x1, score 100 [0, 1500], xp 50 [0, 750]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       StabbedByImposter "Taklitçi tarafından bıçaklanıldı ({count} defa)" x1, score -500 [-5000, 0], xp 0 [0, 0]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       CompletedStageAlive "Terapi tamamlandı" x1, score 2500 [0, 2500], xp 200 [0, 200]
[2026.12.19-19.44.12:112][619]RB:  Scoring:     Round 2, Imposter, grade BMinus (0.525)
[2026.12.19-19.44.12:112][619]RB:  Scoring:       Imposter_MotionDetector_Deployed "Hareket Sensörü Yerleştirildi ({count} defa)" x2, score 500 [0, 3750], xp 100 [0, 750]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       Imposter_BearTrap_Deployed "Çelik Tuzak Yerleştirildi ({count} defa)" x2, score 500 [0, 3750], xp 100 [0, 750]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       Imposter_MotionDetector_Triggered "Hareket Sensörü Ayıraç Tespit Etti ({count} defa)" x4, score 1000 [0, 3750], xp 100 [0, 375]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       Imposter_FreeStab "Ayıraç'a kesik atıldı ({count} defa)" x2, score 500 [0, 25000], xp 200 [0, 10000]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       Imposter_BearTrap_Triggered "Ayıraç Tuzağa Düşürüldü ({count} defa)" x1, score 250 [0, 3750], xp 50 [0, 750]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       Imposter_UsedMonsterCloset "Deneysel Nüfus Kapısı'ndan çekildin ({count} defa)" x2, score 0 [0, inf], xp 0 [0, inf]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       Imposter_Neuroshock_Hit "Nöroşokla Ayıraç'a hasar verildi ({count} defa)" x1, score 500 [0, 7500], xp 100 [0, 1500]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       Imposter_Stab "Ayıraç bıçaklandı ({count} defa)" x1, score 1000 [0, 50000], xp 300 [0, 15000]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       Imposter_Fatality "Ayıraç infaz edildi ({count} defa)" x1, score 1000 [0, 50000], xp 300 [0, 15000]
[2026.12.19-19.44.12:112][619]RB:  Scoring:       Invasion_Completed_ReagentsCompletedTrial "Ayıraçlar kaçtı" x1, score 0 [0, 0], xp 100 [0, 100]
[2026.12.19-19.44.12:112][619]RB:  Scoring:   Player Player4, profile 11111111-1111-4111-8111-000000000005, Team2, grade C (0.323)
""";

    // Sample 3: SMC_MT02, left early: grade D, no items.
    const string Early = """
[2026.12.19-19.50.22:622][ 14]RB:  Scoring: End of trial programCoreSM SMC_MT02, mode Standard
[2026.12.19-19.50.22:622][ 14]RB:  Scoring:   Player Player8, profile 11111111-1111-4111-8111-000000000009, Team1, grade F (0.000)
[2026.12.19-19.50.22:622][ 14]RB:  Scoring:   Player Player1, profile 11111111-1111-4111-8111-000000000002, Team2, grade DPlus (0.100)
[2026.12.19-19.50.22:622][ 14]RB:  Scoring:       Imposter_FreeStab "Ayıraç'a kesik atıldı ({count} defa)" x2, score 1000 [0, 25000], xp 200 [0, 5000]
[2026.12.19-19.50.22:622][ 14]RB:  Scoring:       Imposter_UsedMonsterCloset "Deneysel Nüfus Kapısı'ndan çekildin ({count} defa)" x1, score 0 [0, 0], xp 0 [0, 0]
[2026.12.19-19.50.22:622][ 14]RB:  Scoring:   Player Player9, profile 11111111-1111-4111-8111-000000000010, Team2, grade D (0.000)
[2026.12.19-19.50.22:622][ 14]RB:  Scoring:   Player LocalTester, profile 11111111-1111-4111-8111-000000000001, Team2, grade D (0.000)
""";

    static IEnumerable<LogEvent> Events(string block) =>
        block.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => LogParser.Parse(l.TrimEnd('\r') + "\r\n")).Where(e => e is not null).Select(e => e!);

    static TrialResult? Tally(string block, string? profile = Me)
    {
        var tally = new ScoringTally();
        foreach (var e in Events(block))
            if (e is ScoringStartEvent start) tally.Start(start); else tally.Add(e);
        return tally.For(profile);
    }

    [Fact] public void Parser_BlockStart() =>
        Assert.Equal(("CHJ_MT02", "Standard"), (Assert.IsType<ScoringStartEvent>(Events(Chj).First()).TrialId, Assert.IsType<ScoringStartEvent>(Events(Chj).First()).Mode));

    [Fact] public void Parser_PlayerLine_LowercasesTheProfileAndReadsTheGrade()
    {
        var e = Assert.IsType<ScoringPlayerEvent>(LogParser.Parse(Chj.Split('\n')[1].Replace(Me, Me.ToUpperInvariant()) + "\r\n"));
        Assert.Equal((Me, "AMinus", 0.846), (e.ProfileId, e.GradeId, e.GradeValue));
    }

    [Fact] public void Parser_ItemLine_ReadsTheScoreAndNegativeScores()
    {
        var items = Events(Chj).OfType<ScoringItemEvent>().ToArray();
        Assert.Equal(new[] { 25, 100, 50, -25, 10000 }, items.Select(i => i.Score));
        Assert.Equal("TriggeredSoundTrap", items[3].Key);
    }

    [Fact] public void Parser_RoundLine_ReadsRoundRoleAndGrade()
    {
        var e = Assert.IsType<ScoringRoundEvent>(LogParser.Parse("[2026.12.19-19.44.12:112][619]RB:  Scoring:     Round 1, Reagent, grade APlus (1.000)\r\n"));
        Assert.Equal((1, HuntRole.Reagent, "APlus"), (e.Round, e.Role, e.GradeId));
    }

    [Fact] public void Parser_PlayerNameWithACommaOrQuote_StillAPlayer()
    {
        var e = LogParser.Parse("[2026.12.19-19.44.12:112][619]RB:  Scoring:   Player Foo, \"Bar\", profile 11111111-1111-4111-8111-000000000007, Team1, grade BMinus (0.558)\r\n");
        Assert.Equal("BMinus", Assert.IsType<ScoringPlayerEvent>(e).GradeId);
    }

    [Fact] public void Result_Chj_AMinusAndTenThousandOneFifty() => Assert.Equal(new TrialResult("A-", 10150), Tally(Chj));

    [Fact] public void Result_Hunt_SumsBothRoundsOfTheLocalPlayerOnly()
    {
        Assert.Equal(new TrialResult("B+", 17150), Tally(Hunt));
        Assert.Equal(new TrialResult("A+", 5500), Tally(Hunt, "11111111-1111-4111-8111-000000000002"));
    }

    [Fact] public void Result_LeftEarly_GradeDScoreZero() => Assert.Equal(new TrialResult("D", 0), Tally(Early));

    [Fact] public void Result_NoSuchPlayer_IsNull() => Assert.Null(Tally(Chj, "11111111-1111-4111-8111-000000000999"));

    [Fact] public void Result_ItemsBeforeAnyBlockOrPlayerAreNotCounted()
    {
        var tally = new ScoringTally();
        Assert.False(tally.Add(new ScoringItemEvent(null, "X", 5)));
        tally.Start(new ScoringStartEvent(null, "CHJ_MT02", "Standard"));
        Assert.False(tally.Add(new ScoringItemEvent(null, "X", 5)));
        Assert.Null(tally.For(Me));
    }

    [Theory]
    [InlineData("AMinus", "A-"), InlineData("APlus", "A+"), InlineData("BPlus", "B+"), InlineData("A", "A"), InlineData("F", "F"),
     InlineData("CMinus", "C-"), InlineData("DPlus", "D+"), InlineData("S", "S"), InlineData("Weird", "Weird")]
    public void Grade_Display(string id, string shown) => Assert.Equal(shown, TrialResult.DisplayGrade(id));

    // ---- through the monitor: the result is on the run, then on the last trial ----
    const string Header = "Log file open, 12/19/26 21:41:00\r\n";
    const string MapLine = "[2026.12.19-21.41.43:000][1]LogLoad: LoadMap: 10.0.0.1:7777/Game/Maps/Global/OPP_Persistent\r\n";
    const string InfoLine = "[2026.12.19-21.41.43:998][867]RB:  GameStageInfo changed. Program ID: programCoreCH, Trial ID: CHJ_MT02, Program difficulty: Insane, Stage: CourthouseJudicial, Mission: CHJ_MT02, EffectiveNumberOfPlayers: 1\r\n";
    const string StartedLine = "[2026.12.19-21.43.10:172][437]RB:  GamePhase changed to StageStarted from StageReady.\r\n";
    const string EndingLine = "[2026.12.19-21.47.37:056][777]RB:  GamePhase changed to StageEnding from StageStarted.\r\n";
    const string SuccessLine = "[2026.12.19-21.47.46:473][901]RB:  GamePhase changed to StageSuccess from StageEnding.\r\n";
    const string LobbyLine = "[2026.12.19-21.48.35:775][432]LogLoad: LoadMap: 10.0.0.1:7777/Game/Maps/Lobby/Lobby_Persistent\r\n";

    static string Lines(string block) => string.Concat(block.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r') + "\r\n"));

    [Fact] public void Monitor_ResultIsOnTheRunAndThenOnTheLastTrial()
    {
        Write(Header + MapLine + LocalLine + "\r\n" + InfoLine + StartedLine + EndingLine + Lines(Chj));
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Assert.Equal(new TrialResult("A-", 10150, new MatchXp(1500, 825, 275, 0, 0)), m.State.Result);
        Append(SuccessLine + LobbyLine);
        m.Poll();
        Assert.False(m.State.Active);
        Assert.Equal(new TrialResult("A-", 10150, new MatchXp(1500, 825, 275, 0, 0)), m.LastTrial!.State.Result);
    }

    [Fact] public void Monitor_ScoringBlockOfAnotherTrial_IsIgnored()
    {
        Write(Header + MapLine + LocalLine.Replace(Me, "11111111-1111-4111-8111-000000000002") + "\r\n" + InfoLine + StartedLine + EndingLine + Lines(Hunt));
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Assert.Null(m.State.Result);   // Hunt's trial id differs from the run's: the block is for another trial
    }

    [Fact] public void Monitor_NoLocalPlayerKnown_NoResult()
    {
        Write(Header + MapLine + InfoLine + StartedLine + EndingLine + Lines(Chj));
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Assert.Null(m.State.Result);
    }

    [Fact] public void Monitor_NewRunDropsTheOldResult()
    {
        Write(Header + MapLine + LocalLine + "\r\n" + InfoLine + StartedLine + EndingLine + Lines(Chj));
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Append(SuccessLine + LobbyLine + MapLine + InfoLine.Replace("21.41.43:998", "22.00.00:000"));
        m.Poll();
        Assert.True(m.State.Active);
        Assert.Null(m.State.Result);
        Assert.Equal(new TrialResult("A-", 10150, new MatchXp(1500, 825, 275, 0, 0)), m.LastTrial!.State.Result);
    }

    [Fact] public void Apply_StaysPure_ScoringEventsChangeNothing()
    {
        var state = TrialState.Inactive.Apply(LogParser.Parse(InfoLine)!);
        foreach (var e in Events(Chj)) Assert.Same(state, state.Apply(e));
        Assert.Null(state.Result);
        var with = state.WithResult(new TrialResult("A-", 1));
        Assert.Same(with, with.WithResult(new TrialResult("A-", 1)));
    }
}
