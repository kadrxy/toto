using System.Collections.Immutable;

namespace TrialsOverlay.Core.Tests;

// The dynamic island's pure model (spec 2026-12-18-dynamic-island-design.md): which state it shows and its texts, its two
// timers, and where the pill sits on the game's screen.
[Collection("Language")]
public class IslandViewTests
{
    static readonly DateTime T0 = new(2026, 12, 19, 20, 0, 0);
    static readonly NetworkInfo Net = new("eu-central-1", 56);
    static readonly DateTimeOffset At = new(2026, 12, 19, 19, 0, 0, TimeSpan.Zero);
    static AnswerEntry E(string trial, string seed, string code) => new(trial, seed, code, null, At);

    // Five distinct Murder codes; 625 under two seeds.
    static readonly AnswerTable Murder = AnswerTable.Empty
        .Put(E("RES_MT01", "371371", "625")).Put(E("RES_MT01", "746746", "625")).Put(E("RES_MT01", "104104", "629"))
        .Put(E("RES_MT01", "296296", "714")).Put(E("RES_MT01", "812812", "266")).Put(E("RES_MT01", "450450", "183"));

    // A run whose clock started 2 minutes before T0 (seedless unless a seed is given).
    static TrialState Run(string trial = "RES_MT01", string? seed = null) =>
        new(true, trial, "Hard", seed, T0.AddMinutes(-2), null, ImmutableList<string>.Empty, RunStart: T0.AddMinutes(-3));

    static CodeSnapshot Snap(TrialState s, string? draft, AnswerTable table, string? known = null) =>
        new(s.RunKey, s.TrialId!, s.Seed, known is null, draft, known, known is null ? CodeCandidates.ForNotepad(s.TrialId!, draft, table) : null);

    static IslandModel? For(TrialState s, CodeSnapshot? snap, AnswerTable table, LastTrial? last = null) =>
        IslandView.For(new IslandInput(s, Net, last, T0, snap, table));

    static LastTrial Ended(string? seed) => new(Run(seed: seed) with { EndedAt = T0.AddMinutes(-1) }, Net);

    [Fact] public void Compact_FiveCandidates_CountChipTimeLive()
    {
        var s = Run();
        var m = For(s, Snap(s, null, Murder), Murder)!;
        Assert.Equal((IslandKind.Compact, TrialCatalog.TrialName("RES_MT01")), (m.Kind, m.Title));
        Assert.Equal(("5 aday", "2:00", true), (m.Chip, m.Time, m.Live));
    }

    // The game writes its QoS pings once, at launch: the island's "37 ms" never moved. The window keeps its ping (TrialCard.Ping).
    [Fact] public void IslandModel_HasNoPing()
    {
        Assert.DoesNotContain(typeof(IslandModel).GetProperties(), p => p.Name == "Ping");
        Assert.NotNull(typeof(TrialCard).GetProperty("Ping"));
    }

    [Fact] public void Compact_SeededRunWithoutCode_NoChip()
    {
        var s = Run(seed: "999999");
        var m = For(s, Snap(s, null, Murder) with { Candidates = null }, Murder)!;
        Assert.Equal((IslandKind.Compact, (string?)null), (m.Kind, m.Chip));
    }

    [Fact] public void Start_ShowsTheCardFactsWithNoRegionAndNoSeed()
    {
        foreach (var seed in new[] { "371371", null })
        {
            var s = Run(seed: seed);
            var m = IslandView.For(new IslandInput(s, Net, null, T0, null, Murder) { ShowsStart = true })!;
            var card = TrialCard.From(s, Net, T0);
            Assert.Equal((IslandKind.Start, card.Photo, card.MapName, card.Difficulty), (m.Kind, m.Photo, m.MapName, m.Difficulty));
            Assert.Null(m.Time);
            Assert.Equal(m, IslandView.For(new IslandInput(Run(seed: "999999"), Net, null, T0, null, Murder) { ShowsStart = true })!);
        }
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(IslandKind.Compact, true)]
    [InlineData(IslandKind.Start, false)]
    [InlineData(IslandKind.Found, true)]
    [InlineData(IslandKind.Candidates, true)]
    [InlineData(IslandKind.Saved, true)]
    [InlineData(IslandKind.Lobby, true)]
    [InlineData(IslandKind.Entry, false)]
    [InlineData(IslandKind.RefEntry, false)]
    public void InfoKey_HasAVisibleRowOnlyWhereTheIslandDrawsOne(IslandKind? drawn, bool expected) =>
        Assert.Equal(expected, IslandKeys.InfoRowVisible(drawn));

    [Fact] public void Found_OneCandidate_TilesStampRefLineAndChip()
    {
        var s = Run();
        var m = For(s, Snap(s, "6_5", Murder), Murder)!;
        Assert.Equal((IslandKind.Found, "BULUNDU"), (m.Kind, m.Stamp));
        Assert.Equal(new[] { new IslandTile("6", "KILLER"), new IslandTile("2", "WEAPON"), new IslandTile("5", "ROOM") }, m.Tiles);
        Assert.Equal(("Bitişte REF #371 / #746", "1 aday"), (m.RefLine, m.Chip));
    }

    [Fact] public void Found_KnownCode_NoRefLineNoChip()
    {
        var s = Run(seed: "296296");
        var m = For(s, Snap(s, null, Murder, known: "714"), Murder)!;
        Assert.Equal((IslandKind.Found, (string?)null, (string?)null), (m.Kind, m.RefLine, m.Chip));
        Assert.Equal("7", m.Tiles![0].Text);
    }

    [Fact] public void Candidates_TwoMurderRows_InSeedOrder_MoreHint()
    {
        var s = Run();
        var m = For(s, Snap(s, "62_", Murder), Murder)!;
        Assert.Equal(IslandKind.Candidates, m.Kind);
        Assert.Equal(new[] { new IslandRow("629", "#104", false), new IslandRow("625", "#371 +1", false) }, m.Rows);
        Assert.Equal(("Bir parça daha bul", "2 aday", "62_", "RES_MT01"), (m.Hint, m.Chip, m.Draft, m.TrialId));
    }

    [Fact] public void Candidates_ThreeBroadcastRows_PickAmberHint()
    {
        var table = AnswerTable.Empty.Put(E("TSR_MT01", "101101", "A01 F11 K21"))
            .Put(E("TSR_MT01", "202202", "A01 G12 L22")).Put(E("TSR_MT01", "303303", "A01 H13 M23"));
        var s = Run("TSR_MT01");
        var m = For(s, Snap(s, "A01", table), table)!;
        Assert.Equal((IslandKind.Candidates, 3, "Sarı parçalardan birini bul"), (m.Kind, m.Rows!.Count, m.Hint));
    }

    [Fact] public void For_SnapshotOfAnotherRun_IsIgnored()
    {
        var old = Run() with { RunStart = T0.AddMinutes(-30) };
        var s = Run();
        var m = For(s, Snap(old, "6_5", Murder), Murder)!;
        Assert.Equal((IslandKind.Compact, (string?)null), (m.Kind, m.Chip));
    }

    [Fact] public void Saved_Seedless_ComesFirst_HeadingCodeAndNoSeedChip()
    {
        var s = Run();
        var input = new IslandInput(s, Net, null, T0, Snap(s, "6_5", Murder), Murder) { ShowsStart = true, Saved = E("RES_MT01", "", "266") };
        var m = IslandView.For(input)!;
        Assert.Equal((IslandKind.Saved, "Kaydedildi", "266", "seed yok"), (m.Kind, m.Heading, m.CodeText, m.NoSeedChip));
    }

    [Fact] public void Saved_Decoder_ShortLine_NoChip()
    {
        var input = new IslandInput(Run("MHS_MT01", "123123"), Net, null, T0, null, AnswerTable.Empty)
            { Saved = E("MHS_MT01", "123123", "Triangle 438 · Skull 345 · Sun 574") };
        var m = IslandView.For(input)!;
        Assert.Equal(("438 345 574", (string?)null), (m.CodeText, m.NoSeedChip));
    }

    [Fact] public void Lobby_SeededLastTrial_ChipWhenItsCodeIsSaved()
    {
        var m = For(TrialState.Inactive, null, Murder, Ended("296296"))!;
        Assert.Equal((IslandKind.Lobby, "Son imtihan", "1:00", "kayıtlı"), (m.Kind, m.Heading, m.Time, m.SavedChip));
        Assert.Null(For(TrialState.Inactive, null, Murder, Ended("555555"))!.SavedChip);
    }

    [Fact] public void Lobby_SeedlessLastTrial_ChipFollowsTheRefSeedOrTheRunsOwnEntry()
    {
        var lobby = new IslandInput(TrialState.Inactive, Net, Ended(null), T0, null, Murder);
        Assert.Null(IslandView.For(lobby)!.SavedChip);
        Assert.Equal("kayıtlı", IslandView.For(lobby with { LastRefSeed = "296296" })!.SavedChip);
        var own = E("RES_MT01", "", "266");
        Assert.Equal("kayıtlı", IslandView.For(lobby with { LastRunEntry = own, Table = Murder.Put(own) })!.SavedChip);
        Assert.Null(IslandView.For(lobby with { LastRunEntry = own })!.SavedChip);
    }

    [Fact] public void NothingToShow_IsNull() => Assert.Null(For(TrialState.Inactive, null, Murder));

    [Fact] public void Model_HasValueEquality_OverItsLists()
    {
        var s = Run();
        Assert.Equal(For(s, Snap(s, "62_", Murder), Murder), For(s, Snap(s, "62_", Murder), Murder));
        Assert.NotEqual(For(s, Snap(s, "62_", Murder), Murder), For(s, Snap(s, "6_5", Murder), Murder));
    }

    [Fact] public void Tiles_PerFormat()
    {
        Assert.Equal(new[] { new IslandTile("A01", null), new IslandTile("F11", null), new IslandTile("K21", null) },
            IslandTiles.For("TSR_MT01", "A01 F11 K21").Tiles);
        Assert.Equal(new[] { new IslandTile("438", WindowText.DecoderSymbol("Triangle")), new IslandTile("345", WindowText.DecoderSymbol("Skull")),
            new IslandTile("574", WindowText.DecoderSymbol("Sun")) }, IslandTiles.For("MHS_MT01", "Triangle 438 · Skull 345 · Sun 574").Tiles);
        Assert.Equal(new[] { "moon", "star", "eye", "moon" }, IslandTiles.For("FPI_MT01", "moon star eye moon").Symbols);
        Assert.Equal("4729 · 3651 · 8274", IslandTiles.For("FPI_MT02", CodeFormatTests.Full).Text);
        var free = IslandTiles.For("PF_Trial", "4601");
        Assert.Equal(("4601", (IReadOnlyList<IslandTile>?)null), (free.Text, free.Tiles));
        Assert.Equal("438 345 574", IslandTiles.Line("MHS_MT01", "Triangle 438 · Skull 345 · Sun 574").Text);
    }

    // The start card is a pure function of the state: the whole pre-start phase (active, trial known, clock not started).
    [Fact] public void StartCard_ShowsFromTheKnownRunUntilTheClockStarts()
    {
        var known = Run() with { StartedAt = null };
        Assert.True(IslandTimers.ShowsStart(known));
        Assert.True(IslandTimers.ShowsStart(known with { Seed = "371371" }));
        Assert.False(IslandTimers.ShowsStart(known with { StartedAt = T0 }));
        Assert.False(IslandTimers.ShowsStart(known with { StartedAt = T0, EndedAt = T0.AddSeconds(30) }));
    }

    [Fact] public void StartCard_NoRunNoCard()
    {
        Assert.False(IslandTimers.ShowsStart(TrialState.Inactive));
        Assert.False(IslandTimers.ShowsStart(Run() with { StartedAt = null, TrialId = null }));
    }

    [Fact] public void StartCard_OwnerLog_ShowsFromStageInfoToStageStarted()
    {
        static TrialState Apply(TrialState s, string line) => s.Apply(LogParser.Parse(line)!);
        var s = TrialState.Inactive;
        Assert.False(IslandTimers.ShowsStart(s));
        s = Apply(s, "[2026.12.19-15.36.47:334][100]RB:  GameStageInfo changed. Program ID: programCHAIN, Trial ID: CHJ_MT02, Program difficulty: Hard, Stage: CourthouseJudicial, Mission: CHJ_MT02, Seed: 0, EffectiveNumberOfPlayers: 1\r\n");
        Assert.True(IslandTimers.ShowsStart(s));
        s = Apply(s, "[2026.12.19-15.37.30:000][100]RB:  GamePhase changed to WaitingForClientsPopulate from None.\r\n");
        Assert.True(IslandTimers.ShowsStart(s));
        // StageReady is the countdown inside the start capsule: the clock has not started, the card stays.
        s = Apply(s, "[2026.12.19-15.38.12:748][100]RB:  GamePhase changed to StageReady from WaitingForClientsPopulate.\r\n");
        Assert.True(IslandTimers.ShowsStart(s));
        s = Apply(s, "[2026.12.19-15.38.20:083][100]RB:  GamePhase changed to StageStarted from StageReady.\r\n");
        Assert.False(IslandTimers.ShowsStart(s));
        // A run that leaves before StageStarted clears the card; the next run shows it again.
        var left = Apply(Apply(TrialState.Inactive, "[2026.12.19-16.00.00:000][100]RB:  GameStageInfo changed. Program ID: programCHAIN, Trial ID: CHJ_MT02, Program difficulty: Hard, Stage: CourthouseJudicial, Mission: CHJ_MT02, Seed: 0, EffectiveNumberOfPlayers: 1\r\n"), "[2026.12.19-16.00.10:000][100]RB:  GamePhase changed to None from WaitingForClientsPopulate.\r\n");
        Assert.True(IslandTimers.ShowsStart(left));
        left = left.Apply(new MapLoadEvent(new DateTime(2026, 12, 19, 16, 1, 0), MapKind.Lobby));
        Assert.False(IslandTimers.ShowsStart(left));
        Assert.True(IslandTimers.ShowsStart(Run("TSR_MT01") with { StartedAt = null }));
    }

    // A run whose clock already runs when TOTO first sees it (started mid-run) shows no start card.
    [Fact] public void StartCard_RunFirstSeenWithItsClockRunning_ShowsNone() =>
        Assert.False(IslandTimers.ShowsStart(Run() with { StartedAt = T0.AddMinutes(-2) }));

    [Fact] public void Start_IsTheCardWhileTheClockIsNotStarted()
    {
        var s = Run(seed: "371371") with { StartedAt = null };
        var m = IslandView.For(new IslandInput(s, Net, null, T0, null, Murder) { ShowsStart = IslandTimers.ShowsStart(s) })!;
        Assert.Equal((IslandKind.Start, (string?)null), (m.Kind, m.Time));
    }

    [Fact] public void Start_CarriesNoTimeEvenWithARunningClock()
    {
        var s = Run(seed: "371371");
        var m = IslandView.For(new IslandInput(s, Net, null, T0, null, Murder) { ShowsStart = true })!;
        Assert.Equal((IslandKind.Start, (string?)null), (m.Kind, m.Time));
    }

    [Fact] public void Timers_Saved_TwoSeconds()
    {
        var t = new IslandTimers();
        var e = E("RES_MT01", "", "266");
        t.NoteSaved(e, T0);
        Assert.Same(e, t.SavedShown(T0.AddSeconds(1.9)));
        Assert.Null(t.SavedShown(T0.AddSeconds(2.1)));
    }

    [Theory, InlineData(1706.67, 853.335), InlineData(2560, 960), InlineData(1280, 640)]
    public void Fit_MaxWidth_HalfTheAreaUpTo960(double area, double cap) => Assert.Equal(cap, IslandFit.MaxWidth(area), 2);

    [Fact] public void Fit_Area_TheGameRectClippedToItsMonitor()
    {
        var monitor = new ScreenRect(0, 0, 2560, 1440);
        Assert.Equal(new ScreenRect(0, 0, 1920, 1080), IslandFit.Area(new ScreenRect(0, 0, 1920, 1080), monitor));
        Assert.Equal(monitor, IslandFit.Area(new ScreenRect(-8, -8, 2568, 1448), monitor));
        Assert.Equal(monitor, IslandFit.Area(null, monitor));
        Assert.Equal(monitor, IslandFit.Area(new ScreenRect(3000, 0, 4000, 900), monitor));
    }

    [Fact] public void Fit_Place_TopCentreInDips()
    {
        var (left, top) = HudFit.Place(new ScreenRect(0, 0, 2560, 1440), 1.5, HudPlace.IslandDefault, 400, 54);
        Assert.Equal((653.33, 14.0), (Math.Round(left, 2), top));
        Assert.Equal((3320.0, 14.0), HudFit.Place(new ScreenRect(2560, 0, 4480, 1080), 1.0, HudPlace.IslandDefault, 400, 54));
    }

    // Task 5: HudFit.Place is the one placement of both overlay windows; IslandFit keeps only the cap, the area and the window size.
    [Fact] public void Fit_HasNoPlacementOfItsOwn()
    {
        Assert.Null(typeof(IslandFit).GetMethod("Place"));
        Assert.Null(typeof(IslandFit).GetField("Top"));
    }

    [Fact] public void Texts_Turkish() => Assert.Equal(
        ("Yüzen ada", "Oyun kenarlıksız pencere modunda olmalı", "Kaydedildi", "kayıtlı", "Bazı tuşlar başka bir programda"),
        (WindowText.IslandSetting, WindowText.IslandHint, WindowText.IslandSaved, WindowText.IslandSavedChip, WindowText.QuickKeysTaken));

    [Fact] public void Texts_English()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(Locales.English, TestLanguage.Load(Locales.English), null));
            Assert.Equal(("Floating island", "The game must run in borderless window mode", "Saved", "saved", "Some keys are in use by another app"),
                (WindowText.IslandSetting, WindowText.IslandHint, WindowText.IslandSaved, WindowText.IslandSavedChip, WindowText.QuickKeysTaken));
        }
        finally
        {
            Strings.Use(previous);
        }
    }

    [Theory][InlineData(0, "0:00")][InlineData(65.9, "1:06")][InlineData(65.4, "1:05")][InlineData(110.96, "1:51")][InlineData(0.5, "0:01")][InlineData(59.5, "1:00")][InlineData(59.49, "0:59")][InlineData(3599.6, "1:00:00")][InlineData(3599, "59:59")][InlineData(3600, "1:00:00")][InlineData(3725, "1:02:05")][InlineData(-5, "0:00")]
    public void FormatElapsed_Formats(double seconds, string text) => Assert.Equal(text, OverlayText.FormatElapsed(TimeSpan.FromSeconds(seconds)));

    // Live fix 2: the expanded Found and Candidates cards show for ExpandFor, then fold; only new content expands again.
    [Fact] public void Timers_Expand_FoldsAfterEightSeconds_AndStaysFoldedForTheSameContent()
    {
        var timers = new IslandTimers();
        Assert.Equal(8, IslandTimers.ExpandFor.TotalSeconds);
        Assert.True(timers.Expanded("A", "found|625", T0));
        Assert.True(timers.Expanded("A", "found|625", T0.AddSeconds(7.9)));
        Assert.False(timers.Expanded("A", "found|625", T0.AddSeconds(8)));
        Assert.False(timers.Expanded("A", "found|625", T0.AddMinutes(5)));
    }

    [Fact] public void Timers_Expand_AnotherContentOrANewRunExpandsAgain()
    {
        var timers = new IslandTimers();
        timers.Expanded("A", "found|625", T0);
        Assert.False(timers.Expanded("A", "found|625", T0.AddSeconds(20)));
        Assert.True(timers.Expanded("A", "found|629", T0.AddSeconds(21)));
        Assert.False(timers.Expanded("A", "found|629", T0.AddSeconds(30)));
        Assert.True(timers.Expanded("B", "found|629", T0.AddSeconds(31)));
        Assert.True(timers.Expanded("B", "cand|a|b", T0.AddSeconds(36)));
    }

    // A single candidate the player then saves is the same code: no new expansion.
    [Fact] public void Models_ExpandKey_SameCodeForACandidateAndTheKnownCode()
    {
        var s = Run();
        var single = For(s, Snap(s, "6_5", Murder), Murder)!;
        var k = Run(seed: "296296");
        var known = For(k, Snap(k, null, Murder, known: "625"), Murder)!;
        Assert.Equal(("found|625", "found|625"), (single.ExpandKey, known.ExpandKey));
        var rows = For(s, Snap(s, "62_", Murder), Murder)!;
        Assert.Equal((IslandKind.Candidates, "cand|629|625"), (rows.Kind, rows.ExpandKey));
        Assert.Null(For(s, Snap(s, null, Murder), Murder)!.ExpandKey);
    }

    [Fact] public void Folded_FoundCode_IsCompactWithTheCodeLine_AndItsChip()
    {
        var s = Run();
        IslandModel Folded(TrialState st, CodeSnapshot snap) => IslandView.For(new IslandInput(st, Net, null, T0, snap, Murder) { Folded = true })!;
        var single = Folded(s, Snap(s, "6_5", Murder));
        var line = IslandTiles.Line("RES_MT01", "625");
        Assert.Equal((IslandKind.Compact, line.Text, "1 aday"), (single.Kind, single.CodeText, single.Chip));
        Assert.Null(single.Stamp);
        Assert.Null(single.RefLine);
        Assert.Null(single.Tiles);
        var k = Run(seed: "296296");
        var known = Folded(k, Snap(k, null, Murder, known: "625"));
        Assert.Equal((IslandKind.Compact, line.Text, (string?)null), (known.Kind, known.CodeText, known.Chip));
        Assert.True(known.Live);
    }

    [Fact] public void Folded_Candidates_IsCompactWithTheCountChip()
    {
        var s = Run();
        var m = IslandView.For(new IslandInput(s, Net, null, T0, Snap(s, "62_", Murder), Murder) { Folded = true })!;
        Assert.Equal((IslandKind.Compact, "2 aday"), (m.Kind, m.Chip));
        Assert.Null(m.Rows);
        Assert.Null(m.Hint);
    }

    [Fact] public void Folded_FoundDecoder_CarriesTheCodeLine()
    {
        var s = Run("CHJ_MT02", "7");
        var code = "Skull 781 \u00B7 Spiral 870 \u00B7 Triangle 826 \u00B7 Star 249 \u00B7 Sun 623";
        var m = IslandView.For(new IslandInput(s, Net, null, T0, new CodeSnapshot(s.RunKey, "CHJ_MT02", "7", false, null, code, null), Murder) { Folded = true })!;
        Assert.Equal(IslandKind.Compact, m.Kind);
        var line = IslandTiles.Line("CHJ_MT02", code);
        Assert.Equal((line.Text, line.Symbols), (m.CodeText, m.Symbols));
    }

    // The host reads the start card only through the pure rule; there is no start timer left.
    [Fact] public void IslandHost_ReadsTheStartCardOnlyThroughTheStateRule()
    {
        var text = File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "IslandHost.cs"));
        Assert.Contains("IslandTimers.ShowsStart(state)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("timers.Tick(", text, StringComparison.Ordinal);
        Assert.DoesNotContain(".Observe(", text, StringComparison.Ordinal);
    }

    // ---- the info row (the info key) ----

    static TrialState WithMods(TrialState s, params string[] mods) => s with { Modifiers = ImmutableList.CreateRange(mods) };

    static IslandModel? Info(TrialState s, CodeSnapshot? snap, AnswerTable table, LastTrial? last = null, bool on = true, bool start = false) =>
        IslandView.For(new IslandInput(s, Net, last, T0, snap, table) { Info = on, ShowsStart = start });

    [Fact] public void Info_Off_NoSection()
    {
        var s = WithMods(Run(), "ExitRush");
        Assert.Null(Info(s, Snap(s, null, Murder), Murder, on: false)!.Info);
    }

    // The modifiers left the island for their own panel (spec 2026-12-22): the row is the map, the difficulty and the result only.
    [Fact] public void Info_Compact_MapDifficultyAndResultOnly()
    {
        var s = Ending(WithMods(Run(), "ExitRush", "Escalation", "TrappedDoors"), new TrialResult("A-", 10150));
        var m = Info(s, Snap(s, null, Murder), Murder)!;
        var card = TrialCard.From(s, Net, T0);
        Assert.Equal(IslandKind.Compact, m.Kind);
        Assert.Equal(new IslandInfo(card.MapName, card.Difficulty, new TrialResult("A-", 10150)), m.Info);
        Assert.Equal(new[] { "MapName", "Difficulty", "Result" }, typeof(IslandInfo).GetConstructors().Single().GetParameters().Select(p => p.Name));
    }

    // No part of the island follows the modifiers: a run with them draws exactly what the same run without them draws.
    [Fact] public void Info_ModifiersDoNotChangeTheIsland()
    {
        var plain = Run(seed: "371371");
        var mods = WithMods(plain, "ExitRush", "TrappedDoors", "MirrorWorld");
        Assert.Equal(Info(plain, Snap(plain, null, Murder), Murder), Info(mods, Snap(mods, null, Murder), Murder));
        Assert.Equal(Info(plain, null, Murder, start: true), Info(mods, null, Murder, start: true));
        var last = new LastTrial(plain with { EndedAt = T0.AddMinutes(-1) }, Net);
        Assert.Equal(Info(TrialState.Inactive, null, Murder, last), Info(TrialState.Inactive, null, Murder, last with { State = WithMods(last.State, "ExitRush") }));
    }

    [Fact] public void Info_EveryKindButStartEntryAndRefEntryHasIt()
    {
        var s = WithMods(Run(), "ExitRush");
        // Found (6_5 -> 625 only one candidate), Candidates, Saved, Compact.
        var foundCard = Info(s, Snap(s, "6_5", Murder), Murder)!;
        var candidatesCard = Info(s, Snap(s, "62_", Murder), Murder)!;
        var compactCard = Info(s, Snap(s, null, Murder), Murder)!;
        Assert.Equal((IslandKind.Found, IslandKind.Candidates, IslandKind.Compact), (foundCard.Kind, candidatesCard.Kind, compactCard.Kind));
        Assert.NotNull(foundCard.Info);
        Assert.NotNull(candidatesCard.Info);
        Assert.NotNull(compactCard.Info);
        var saved = IslandView.For(new IslandInput(s, Net, null, T0, null, Murder) { Info = true, Saved = E("RES_MT01", "", "266") })!;
        Assert.Equal((IslandKind.Saved, true), (saved.Kind, saved.Info is not null));
        var found = IslandView.For(new IslandInput(s, Net, null, T0, Snap(s, "6_5", Murder), Murder) { Info = true, Folded = true })!;
        Assert.NotNull(found.Info);

        var entry = IslandView.For(new IslandInput(s, Net, null, T0, Snap(s, "62_", Murder), Murder) { Info = true, Quick = new QuickView(QuickKind.Code, false, "", false) })!;
        Assert.Equal((IslandKind.Entry, (IslandInfo?)null), (entry.Kind, entry.Info));
        var last = Ended(null) with { State = WithMods(Ended(null).State, "ExitRush") };
        var refEntry = IslandView.For(new IslandInput(TrialState.Inactive, Net, last, T0, null, Murder) { Info = true, Quick = new QuickView(QuickKind.Ref, false, "1", false) })!;
        Assert.Equal((IslandKind.RefEntry, (IslandInfo?)null), (refEntry.Kind, refEntry.Info));
    }

    // The start card already draws the map and the difficulty, and its row was the modifiers alone: it has no row now, whatever the run carries.
    [Fact] public void Info_Start_HasNoRow()
    {
        var s = WithMods(Run(seed: "371371"), "ExitRush", "TrappedDoors");
        var m = Info(s, null, Murder, start: true)!;
        Assert.Equal((IslandKind.Start, (IslandInfo?)null), (m.Kind, m.Info));
        Assert.Null(Info(Run(seed: "371371"), null, Murder, start: true)!.Info);
    }

    [Fact] public void Info_LobbyUsesTheLastTrial()
    {
        var last = new LastTrial(WithMods(Run(seed: "371371") with { EndedAt = T0.AddMinutes(-1) }, "TrappedDoors"), Net);
        var m = Info(TrialState.Inactive, null, Murder, last)!;
        Assert.Equal(IslandKind.Lobby, m.Kind);
        Assert.Equal(new IslandInfo(MapNames.For("RES_MT01"), DifficultyBadge.For("Hard"), null), m.Info);
    }

    [Fact] public void Info_NothingToShow_NoSection()
    {
        var s = Run() with { Difficulty = "Undefined", TrialId = "UNKNOWN_MT99" };
        Assert.Null(Info(s, null, AnswerTable.Empty)!.Info);
    }

    [Fact] public void Info_ComparesByValue()
    {
        var a = new IslandInfo("MAP", DifficultyBadge.For("Hard"));
        Assert.Equal(a, new IslandInfo("MAP", DifficultyBadge.For("Hard")));
        Assert.NotEqual(a, new IslandInfo("MAP", DifficultyBadge.For("Easy")));
        Assert.NotEqual(a, new IslandInfo("OTHER", DifficultyBadge.For("Hard")));
        var s = WithMods(Run(), "ExitRush");
        Assert.Equal(Info(s, null, Murder), Info(s, null, Murder));
        Assert.NotEqual(Info(s, null, Murder), Info(s, null, Murder, on: false));
    }

    // ---- the result chip (grade and score) ----

    static TrialState Ending(TrialState s, TrialResult? result) => s with { EndedAt = T0.AddSeconds(-5), Result = result };

    [Fact] public void Result_EndPhaseOfARunWithAResult_IsTheInfoRowsResult()
    {
        var s = Ending(WithMods(Run(), "ExitRush"), new TrialResult("A-", 10150));
        var m = Info(s, Snap(s, null, Murder), Murder)!;
        Assert.Equal(new TrialResult("A-", 10150), m.Info!.Result);
    }

    [Fact] public void Result_LobbyShowsTheLastTrialsResult()
    {
        var last = new LastTrial(Ending(WithMods(Run(seed: "371371"), "TrappedDoors"), new TrialResult("B+", -250)), Net);
        var m = Info(TrialState.Inactive, null, Murder, last)!;
        Assert.Equal(IslandKind.Lobby, m.Kind);
        Assert.Equal(new TrialResult("B+", -250), m.Info!.Result);
    }

    [Fact] public void Result_RunBeforeItsEnd_HasNone()
    {
        var s = WithMods(Run(), "ExitRush");
        Assert.Null(Info(s, Snap(s, null, Murder), Murder)!.Info!.Result);
    }

    [Fact] public void Result_AloneIsStillARow()
    {
        var s = Ending(Run() with { Difficulty = "Undefined", TrialId = "UNKNOWN_MT99" }, new TrialResult("S", 0));
        var m = Info(s, null, AnswerTable.Empty)!;
        Assert.Equal(new IslandInfo(null, null, new TrialResult("S", 0)), m.Info);
    }

    [Fact] public void Result_NeverOnEntryOrRefEntry()
    {
        var s = Ending(WithMods(Run(), "ExitRush"), new TrialResult("A", 1));
        var entry = IslandView.For(new IslandInput(s, Net, null, T0, Snap(s, "62_", Murder), Murder) { Info = true, Quick = new QuickView(QuickKind.Code, false, "", false) })!;
        Assert.Null(entry.Info);
        var last = new LastTrial(s, Net);
        var refEntry = IslandView.For(new IslandInput(TrialState.Inactive, Net, last, T0, null, Murder) { Info = true, Quick = new QuickView(QuickKind.Ref, false, "1", false) })!;
        Assert.Null(refEntry.Info);
    }

    [Fact] public void Result_ComparesByValue()
    {
        var a = new IslandInfo("MAP", null, new TrialResult("A-", 5));
        Assert.Equal(a, new IslandInfo("MAP", null, new TrialResult("A-", 5)));
        Assert.NotEqual(a, new IslandInfo("MAP", null, new TrialResult("A-", 6)));
        Assert.NotEqual(a, new IslandInfo("MAP", null, null));
        Assert.NotEqual(a, new IslandInfo("MAP", null));
    }

    [Theory]
    [InlineData(10150, "10150")]
    [InlineData(0, "0")]
    [InlineData(-1250, "-1250")]
    public void Result_ScoreText_InvariantGroupingAMinusStaysAMinus(int score, string text) =>
        Assert.Equal(text, IslandInfo.ScoreText(score));

    // ---- the Decoder's selected box ----

    [Fact] public void Entry_DecoderSelectedTileFollowsTheSnapshot()
    {
        var s = Run("CHJ_MT02");
        var quick = new QuickView(QuickKind.Code, false, "", false);
        IslandModel? Entry(int? active) =>
            IslandView.For(new IslandInput(s, Net, null, T0, Snap(s, null, AnswerTable.Empty) with { ActiveBox = active }, AnswerTable.Empty) { Quick = quick });
        Assert.Equal(3, Entry(3)!.SelectedTile);
        Assert.Equal(0, Entry(0)!.SelectedTile);
        Assert.Null(Entry(null)!.SelectedTile);
        // A box the tiles do not have is no selection.
        Assert.Null(Entry(9)!.SelectedTile);
        Assert.NotEqual(Entry(1), Entry(2));
    }

    [Fact] public void Entry_OtherFormatsSelectNoTile()
    {
        var s = Run();
        var m = IslandView.For(new IslandInput(s, Net, null, T0, Snap(s, "6__", Murder) with { ActiveBox = 1 }, Murder) { Quick = new QuickView(QuickKind.Code, false, "", false) })!;
        Assert.Null(m.SelectedTile);
    }

    // ---- the outcome ----

    [Theory] [InlineData(TrialOutcome.Success)] [InlineData(TrialOutcome.Fail)] [InlineData(TrialOutcome.None)]
    public void EndedCompact_CarriesOutcome(TrialOutcome outcome)
    {
        var s = Run() with { EndedAt = T0.AddSeconds(-5), Outcome = outcome };
        var m = For(s, Snap(s, null, Murder), Murder)!;
        Assert.Equal((IslandKind.Compact, outcome), (m.Kind, m.Outcome));
    }

    [Theory] [InlineData(TrialOutcome.Success)] [InlineData(TrialOutcome.Fail)]
    public void Lobby_CarriesOutcome(TrialOutcome outcome)
    {
        var last = new LastTrial(Run(seed: "371371") with { EndedAt = T0.AddMinutes(-1), Outcome = outcome }, Net);
        var m = For(TrialState.Inactive, null, Murder, last)!;
        Assert.Equal((IslandKind.Lobby, outcome), (m.Kind, m.Outcome));
    }

    [Fact] public void Running_OutcomeNone()
    {
        var s = Run() with { Outcome = TrialOutcome.Success };   // a stale value on a run that has not ended is never shown
        Assert.Equal(TrialOutcome.None, For(s, Snap(s, null, Murder), Murder)!.Outcome);
    }

    [Fact] public void Outcome_IsPartOfModelEquality()
    {
        var a = new IslandModel(IslandKind.Compact, "T") { Outcome = TrialOutcome.Success };
        Assert.NotEqual(a, a with { Outcome = TrialOutcome.Fail });
        Assert.Equal(a, a with { });
    }
}
