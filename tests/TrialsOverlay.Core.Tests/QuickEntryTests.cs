using System.Collections.Immutable;

namespace TrialsOverlay.Core.Tests;

// Quick entry (spec "Quick entry", plan task 4): which keys the mode registers, when it may open, and what the island draws for it.
[Collection("Language")]
public class QuickEntryTests
{
    static readonly DateTime T0 = new(2026, 12, 19, 20, 0, 0);
    static readonly NetworkInfo Net = new("eu-central-1", 56);
    static readonly DateTimeOffset At = new(2026, 12, 19, 19, 0, 0, TimeSpan.Zero);
    static AnswerEntry E(string trial, string seed, string code) => new(trial, seed, code, null, At);

    static readonly AnswerTable Murder = AnswerTable.Empty
        .Put(E("RES_MT01", "371371", "625")).Put(E("RES_MT01", "746746", "625")).Put(E("RES_MT01", "104104", "629"))
        .Put(E("RES_MT01", "296296", "714")).Put(E("RES_MT01", "812812", "266")).Put(E("RES_MT01", "450450", "183"));

    static TrialState Run(string trial = "RES_MT01", string? seed = null) =>
        new(true, trial, "Hard", seed, T0.AddMinutes(-2), null, ImmutableList<string>.Empty, RunStart: T0.AddMinutes(-3));

    static CodeSnapshot Snap(TrialState s, string? draft, AnswerTable table, string? known = null) =>
        new(s.RunKey, s.TrialId!, s.Seed, known is null, draft, known, known is null ? CodeCandidates.ForNotepad(s.TrialId!, draft, table) : null);

    static LastTrial Ended(string? seed) => new(Run(seed: seed) with { EndedAt = T0.AddMinutes(-1) }, Net);

    static IEnumerable<uint> Keys(uint first, int count) => Enumerable.Range(0, count).Select(i => first + (uint)i);
    static readonly uint[] Common = { 0x08, 0x0D, 0x1B };

    [Fact]
    public void ModeKeys_PerFormat()
    {
        var digits = Keys(0x30, 10).Concat(Keys(0x60, 10)).ToArray();
        Assert.Equal(digits.Concat(Common), IslandKeys.ModeKeys(QuickKind.Code, "RES_MT01"));
        // A Decoder also takes Tab: it moves to the next box (R2b). No other format does.
        Assert.Equal(digits.Append(0x09u).Concat(Common), IslandKeys.ModeKeys(QuickKind.Code, "CHJ_MT02"));
        // A Decoder trial that needs a symbol pick to finish a code needs clicks (R2): no quick keys.
        Assert.Empty(IslandKeys.ModeKeys(QuickKind.Code, "MHS_MT01"));
        Assert.Empty(IslandKeys.ModeKeys(QuickKind.Code, "MH_Trial"));
        Assert.Equal(Keys(0x41, 15).Concat(Keys(0x31, 5)).Concat(Keys(0x61, 5)).Concat(Common), IslandKeys.ModeKeys(QuickKind.Code, "TSR_MT01"));
        Assert.Equal(digits.Concat(Common), IslandKeys.ModeKeys(QuickKind.Ref, "RES_MT01"));
        Assert.Empty(IslandKeys.ModeKeys(QuickKind.Code, "FPI_MT01"));
        Assert.Empty(IslandKeys.ModeKeys(QuickKind.Code, "FPI_MT02"));
        // Exfiltrate the Prison is a Beguile entry: clicks only, as for FPI_MT01.
        Assert.Empty(IslandKeys.ModeKeys(QuickKind.Code, "PFC_MT01"));
        Assert.False(QuickRules.TypesAlone("PFC_MT01"));
    }

    [Theory] [InlineData("CH_Trial")] [InlineData("ZZ_MT01")]
    public void ModeKeys_SoonHasNone(string id)
    {
        Assert.Empty(IslandKeys.ModeKeys(QuickKind.Code, id));
        Assert.False(QuickRules.TypesAlone(id));
    }

    [Fact]
    public void ModeKeys_OnlyADecoderTakesTab()
    {
        Assert.Equal(0x09u, IslandKeys.Tab);
        foreach (var trial in new[] { "RES_MT01", "TSR_MT01" })
            Assert.DoesNotContain(IslandKeys.Tab, IslandKeys.ModeKeys(QuickKind.Code, trial));
        Assert.DoesNotContain(IslandKeys.Tab, IslandKeys.ModeKeys(QuickKind.Ref, "CHJ_MT02"));
        Assert.Contains(IslandKeys.Tab, IslandKeys.ModeKeys(QuickKind.Code, "CHJ_MT02"));
        Assert.Equal(0x109, IslandKeys.IdOf(IslandKeys.Tab));
    }

    [Fact]
    public void Ids_RoundTrip_AndNeverCollide()
    {
        Assert.Equal((0x130, (uint?)0x30u, (uint?)null), (IslandKeys.IdOf(0x30), IslandKeys.KeyOf(0x130), IslandKeys.KeyOf(IslandKeys.OpenId)));
        Assert.Equal((0x70u, "F1", 2, 1), (KeyBindings.Default.Quick.Key, KeyBindings.Default.Quick.Text, IslandKeys.OpenId, IslandKeys.HideId));
        Assert.Equal((0x71u, 3), (KeyBindings.Default.Info.Key, IslandKeys.InfoId));
        Assert.Equal(4, IslandKeys.ProbeId);
        var ids = new[] { IslandKeys.HideId, IslandKeys.OpenId, IslandKeys.InfoId, IslandKeys.ProbeId };
        Assert.Equal(4, ids.Distinct().Count());
        Assert.All(ids, id => Assert.True(id < 0x100));
        foreach (var (kind, trial) in new[] { (QuickKind.Code, "RES_MT01"), (QuickKind.Code, "TSR_MT01"), (QuickKind.Ref, "RES_MT01") })
            foreach (var vk in IslandKeys.ModeKeys(kind, trial))
            {
                Assert.NotEqual(KeyBindings.Default.Quick.Key, vk);
                Assert.True(IslandKeys.IdOf(vk) >= 0x100);
            }
    }

    [Fact]
    public void ModeKeys_NeverAnOkChordAlone()
    {
        foreach (var (kind, trial) in new[] { (QuickKind.Code, "RES_MT01"), (QuickKind.Code, "TSR_MT01"), (QuickKind.Ref, "RES_MT01") })
            foreach (var vk in IslandKeys.ModeKeys(kind, trial))
                Assert.NotEqual(KeyRule.Ok, new KeyChord(vk, KeyMods.None).Check());
    }

    [Fact]
    public void IslandHost_KeysApplyAtOnce()
    {
        var text = File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "IslandHost.cs"));
        Assert.Contains("public void SetKeys(KeyBindings keys)", text, StringComparison.Ordinal);
        Assert.Contains("presence?.SetKeys(", text, StringComparison.Ordinal);
        Assert.Contains("presence.SetKeys(this.keys);", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Eligible_CodeOnlyForAnEntryOfThisRun_InAQuickFormat()
    {
        var s = Run();
        Assert.Equal(new QuickContext(QuickKind.Code, "RES_MT01", s.RunKey!), QuickRules.Eligible(s, Snap(s, null, Murder), null));
        Assert.Null(QuickRules.Eligible(s, Snap(s, null, Murder, known: "625"), null));
        Assert.Null(QuickRules.Eligible(s, null, null));
        Assert.Null(QuickRules.Eligible(s, Snap(Run() with { RunStart = T0.AddMinutes(-30) }, null, Murder), null));
        var beguile = Run("FPI_MT01");
        Assert.Null(QuickRules.Eligible(beguile, Snap(beguile, null, AnswerTable.Empty), null));
    }

    [Fact]
    public void Eligible_RefOnlyInTheLobbyAfterASeedlessRun()
    {
        var last = Ended(null);
        Assert.Equal(new QuickContext(QuickKind.Ref, "RES_MT01", last.State.RunKey!), QuickRules.Eligible(TrialState.Inactive, null, last));
        Assert.Null(QuickRules.Eligible(TrialState.Inactive, null, Ended("296296")));
        Assert.Null(QuickRules.Eligible(TrialState.Inactive, null, null));
    }

    [Fact]
    public void Eligible_RefOnTheEndScreenOfASeedlessRun()
    {
        var end = T0.AddMinutes(-1);
        var ended = Run() with { EndedAt = end };
        var refHere = new QuickContext(QuickKind.Ref, "RES_MT01", ended.RunKey!);
        Assert.Equal(refHere, QuickRules.Eligible(ended, Snap(ended, "62_", Murder), null));
        Assert.Equal(refHere, QuickRules.Eligible(ended, Snap(ended, null, Murder, known: "625"), null));
        Assert.Equal(refHere, QuickRules.Eligible(ended, null, Ended("296296")));
        // A REF is digits: a Decoder that needs a symbol pick (no quick code) still takes one.
        var pick = Run("MHS_MT01") with { EndedAt = end };
        Assert.Equal(new QuickContext(QuickKind.Ref, "MHS_MT01", pick.RunKey!), QuickRules.Eligible(pick, null, null));
        // Before the end, a seeded run and an escalation run keep the code; the no-code panel gets nothing.
        var running = Run();
        Assert.Equal(new QuickContext(QuickKind.Code, "RES_MT01", running.RunKey!), QuickRules.Eligible(running, Snap(running, "62_", Murder), null));
        var seeded = Run(seed: "296296") with { EndedAt = end };
        Assert.Equal(new QuickContext(QuickKind.Code, "RES_MT01", seeded.RunKey!), QuickRules.Eligible(seeded, Snap(seeded, null, Murder), null));
        var escalation = Run() with { EndedAt = end, Modifiers = ImmutableList.Create("Escalation") };
        Assert.Equal(new QuickContext(QuickKind.Code, "RES_MT01", escalation.RunKey!), QuickRules.Eligible(escalation, Snap(escalation, "62_", Murder), null));
        var panel = Run("SR_TRIAL") with { EndedAt = end };
        Assert.Null(QuickRules.Eligible(panel, null, null));
    }

    [Fact]
    public void Expired_AfterEightSecondsWithoutAKey()
    {
        Assert.False(QuickRules.Expired(T0, T0.AddSeconds(7.9)));
        Assert.True(QuickRules.Expired(T0, T0.AddSeconds(8)));
    }

    [Fact]
    public void ForDraft_ShowsTypedPartsAndGaps()
    {
        Assert.Equal(new[] { new IslandTile("6", "KILLER"), new IslandTile("·", "WEAPON"), new IslandTile("5", "ROOM") }, IslandTiles.ForDraft("RES_MT01", "6_5"));
        Assert.Equal(new[] { "·", "·", "·" }, IslandTiles.ForDraft("RES_MT01", null)!.Select(t => t.Text));
        Assert.Equal(new[] { "A01", "·14", "···" }, IslandTiles.ForDraft("TSR_MT01", "A01 _14")!.Select(t => t.Text));
        Assert.Equal(new[] { new IslandTile("4··", WindowText.DecoderSymbol("Triangle")), new IslandTile("···", WindowText.DecoderSymbol("Skull")),
        new IslandTile("···", WindowText.Unknown) }, IslandTiles.ForDraft("MHS_MT01", "Triangle 4__ · Skull ___ · _ ___"));
        Assert.Null(IslandTiles.ForDraft("PF_Trial", "AB"));
    }

    [Fact]
    public void Entry_SlotsRowsChipAndTakenNotice_NoKeycapInside()
    {
        var s = Run();
        var input = new IslandInput(s, Net, null, T0, Snap(s, "62_", Murder), Murder) { Quick = new QuickView(QuickKind.Code, true, "", false), OpenKey = "F1" };
        var m = IslandView.For(input)!;
        Assert.Equal((IslandKind.Entry, "Bazı tuşlar başka bir programda", false, (string?)null), (m.Kind, m.Notice, m.NoticeIsError, m.OpenKey));
        Assert.Equal(new[] { "6", "2", "·" }, m.Tiles!.Select(t => t.Text));
        Assert.Equal((2, "2 aday"), (m.Rows!.Count, m.Chip));
        var free = Run("PF_Trial");
        Assert.Equal("AB", IslandView.For(new IslandInput(free, Net, null, T0, Snap(free, "AB", AnswerTable.Empty), AnswerTable.Empty)
        { Quick = new QuickView(QuickKind.Code, false, "", false) })!.CodeText);
    }

    [Fact]
    public void RefEntry_TypedDigits_AndTheInvalidLine()
    {
        var input = new IslandInput(TrialState.Inactive, Net, Ended(null), T0, null, Murder) { Quick = new QuickView(QuickKind.Ref, false, "12", false) };
        var m = IslandView.For(input)!;
        Assert.Equal((IslandKind.RefEntry, "12", (string?)null), (m.Kind, m.RefText, m.Notice));
        var bad = IslandView.For(input with { Quick = new QuickView(QuickKind.Ref, false, "0", true) })!;
        Assert.Equal(("REF 1 ile 999 arasında olmalı", true), (bad.Notice, bad.NoticeIsError));
        // On the end screen the run itself takes the REF; its typed draft does not show.
        var ended = Run() with { EndedAt = T0.AddMinutes(-1) };
        var end = IslandView.For(new IslandInput(ended, Net, null, T0, Snap(ended, "62_", Murder), Murder) { Quick = new QuickView(QuickKind.Ref, false, "29", false) })!;
        Assert.Equal((IslandKind.RefEntry, "29", WindowText.LastTrialLabel, TrialCatalog.TrialName("RES_MT01"), (IReadOnlyList<IslandTile>?)null),
            (end.Kind, end.RefText, end.Heading, end.Title, end.Tiles));
    }

    [Fact]
    public void OpenKeycap_InCompactFoundCandidatesLobby_NotInStartOrSaved()
    {
        var s = Run();
        IslandModel M(IslandInput i) => IslandView.For(i with { OpenKey = "F1" })!;
        Assert.Equal("F1", M(new IslandInput(s, Net, null, T0, Snap(s, null, Murder), Murder)).OpenKey);
        Assert.Equal("F1", M(new IslandInput(s, Net, null, T0, Snap(s, "6_5", Murder), Murder)).OpenKey);
        Assert.Equal("F1", M(new IslandInput(s, Net, null, T0, Snap(s, "62_", Murder), Murder)).OpenKey);
        Assert.Equal("F1", M(new IslandInput(TrialState.Inactive, Net, Ended(null), T0, null, Murder)).OpenKey);
        Assert.Null(M(new IslandInput(s, Net, null, T0, null, Murder) { ShowsStart = true }).OpenKey);
        Assert.Null(M(new IslandInput(s, Net, null, T0, null, Murder) { Saved = E("RES_MT01", "", "266") }).OpenKey);
    }

    // Review Focus 2: the quick path never reads key state. Same RepoRoot walk as SafetyGuardTests.
    [Fact]
    public void QuickPath_ReadsNoKeyboardState()
    {
        var app = Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App");
        foreach (var file in new[] { "CodeSection.cs", "RefEntry.cs", "QuickEntry.cs", "IslandHost.cs", "IslandPill.cs", "IslandSkins.cs", "StripSkin.cs", "SymbolCell.cs",
            "MurderInput.xaml.cs", "BroadcastInput.xaml.cs", "DecoderInput.cs", "IslandModels.cs", "IslandPresence.cs", "RedrawGate.cs", "HotkeyManager.cs" })
        {
            var text = File.ReadAllText(Path.Combine(app, file));
            Assert.DoesNotContain("Keyboard.Modifiers", text);
            Assert.DoesNotContain("Keyboard.IsKeyDown", text);
            Assert.DoesNotContain("Keyboard.GetKeyStates", text);
        }
    }

    // M3 (Task 3 review): an id maps to one key. The same key again is "held"; a different key for a held id is refused, never reported as held.
    [Fact]
    public void Ledger_AnIdMapsToOneKey()
    {
        var ledger = new HotkeyLedger();
        Assert.Equal(HotkeyClaim.Free, ledger.Check(5, 0x4000, 0x36));
        ledger.Add(5, 0x4000, 0x36);
        Assert.Equal(HotkeyClaim.Held, ledger.Check(5, 0x4000, 0x36));
        Assert.Equal(HotkeyClaim.Conflict, ledger.Check(5, 0x4000, 0x37));
        Assert.Equal(HotkeyClaim.Conflict, ledger.Check(5, 0x4002, 0x36));
        Assert.Equal(HotkeyClaim.Free, ledger.Check(6, 0x4000, 0x37));
        Assert.True(ledger.Remove(5));
        Assert.False(ledger.Remove(5));
        Assert.Equal(HotkeyClaim.Free, ledger.Check(5, 0x4000, 0x37));
    }

    // The window's key path is the one place that reads the keyboard's modifiers.
    [Fact]
    public void LiveView_ReadsModifiersOnlyInTheWindowPath()
    {
        var text = File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "LiveView.xaml.cs"));
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(text, "Keyboard\\.Modifiers"));
    }

    // Final review M1: changes between ticks only request a redraw; the tick draws through the gate (the harness replays this).
    [Fact]
    public void IslandHost_RedrawsOnlyThroughTheGate()
    {
        var text = File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "IslandHost.cs"));
        Assert.Contains("live.SnapshotChanged += Redraw;", text, StringComparison.Ordinal);
        Assert.Contains("live.CodeSaved += OnSaved;", text, StringComparison.Ordinal);
        Assert.Contains("quick.Changed += Redraw;", text, StringComparison.Ordinal);
        Assert.Contains("void Redraw() => redraw.Request();", text, StringComparison.Ordinal);
        Assert.Contains("redraw.Draw();", text, StringComparison.Ordinal);
        Assert.DoesNotContain("live.SnapshotChanged += Draw", text, StringComparison.Ordinal);
        Assert.DoesNotContain("quick.Changed += Draw", text, StringComparison.Ordinal);
        // The host's own Draw is reached only through the gate: no bare call (the gate holds it as a delegate), only redraw.Draw().
        Assert.Empty(System.Text.RegularExpressions.Regex.Matches(text, @"(?<![.\w])Draw\(\)").Where(m => text.Substring(Math.Max(0, m.Index - 5), 5) != "void "));
    }

    // Final review I1: the host asks the scene-aware rule, so a closed game never gets the island or a key.
    [Fact]
    public void IslandHost_AsksTheSceneRule_AndAppPassesTheScene()
    {
        var app = Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App");
        Assert.Contains("OverlayVisibility.ShouldShow(foregroundClass, scene)", File.ReadAllText(Path.Combine(app, "IslandPresence.cs")), StringComparison.Ordinal);
        Assert.Contains("_island?.Tick(monitor.State, monitor.Network, monitor.LastTrial, now, monitor.Scene.ForIsland(monitor.LogFound, monitor.CaughtUp), monitor.Roster);", File.ReadAllText(Path.Combine(app, "App.xaml.cs")), StringComparison.Ordinal);
    }

    // Final review M2: in --preview a hotkey press holds the preview clock like a window key.
    [Fact]
    public void Preview_HotkeyPressesHoldTheClock()
    {
        var app = Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App");
        Assert.Contains("KeyPressed?.Invoke();", File.ReadAllText(Path.Combine(app, "IslandHost.cs")), StringComparison.Ordinal);
        Assert.Contains("_island.KeyPressed += () => clock.Hold(DateTime.Now);", File.ReadAllText(Path.Combine(app, "App.xaml.cs")), StringComparison.Ordinal);
    }
}
