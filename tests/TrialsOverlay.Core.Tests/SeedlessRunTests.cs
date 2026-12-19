namespace TrialsOverlay.Core.Tests;

[Collection("Language")]
public class SeedlessRunTests
{
    static readonly DateTimeOffset At = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    static TrialCard Card(string? seed) =>
        new("T", null, null, null, seed, SeedNumber.ShortLabel(seed), "EU", null, "00:00");

    static (string? Seed, string? Short, bool IsText) Row(TrialCard card) => (card.Seed, card.SeedShort, card.SeedShortIsText);

    static AnswerTable Table(params (string Seed, string Code)[] entries) =>
        entries.Aggregate(AnswerTable.Empty, (t, e) => t.Put(new AnswerEntry("RES_MT01", e.Seed, e.Code, null, At)));

    [Fact]
    public void Runs_RememberTheSavedEntryPerRun()
    {
        var runs = new SeedlessRuns();
        var e = new AnswerEntry("RES_MT01", "", "266", null, At);
        runs.SetSaved("RES_MT01|run:20261218T100000000", e);
        Assert.Same(e, runs.SavedFor("RES_MT01|run:20261218T100000000"));
        Assert.Null(runs.SavedFor("RES_MT01|run:20261218T110000000"));
        runs.SetSaved("RES_MT01|run:20261218T100000000", null);
        Assert.Null(runs.SavedFor("RES_MT01|run:20261218T100000000"));
        runs.SetSaved(null, e);
        Assert.Null(runs.SavedFor(null));
    }

    [Fact]
    public void Runs_KeepTheNewestTwenty()
    {
        var runs = new SeedlessRuns();
        for (var i = 0; i <= 20; i++) runs.SetSaved("k" + i, new AnswerEntry("RES_MT01", "", "266", null, At));
        Assert.Null(runs.SavedFor("k0"));
        Assert.NotNull(runs.SavedFor("k1"));
        Assert.NotNull(runs.SavedFor("k20"));
    }

    [Fact]
    public void Card_SeedlessWithoutCandidates_SaysNoSeed() =>
        Assert.Equal(("???", "seed yok", true), Row(Card(null).ForSeedless("RES_MT01", null)));

    [Fact]
    public void Card_NoneFitting_SaysNoSeed() =>
        Assert.Equal(("???", "seed yok", true), Row(Card(null).ForSeedless("RES_MT01", CodeCandidates.Match("RES_MT01", "999", Table(("371371", "625"))))));

    [Fact]
    public void Card_Several_ShowTheCount() =>
        Assert.Equal(("???", WindowText.Candidates(2), true), Row(Card(null).ForSeedless("RES_MT01", CodeCandidates.Match("RES_MT01", null, Table(("371371", "625"), ("", "629"))))));

    [Fact]
    public void Card_OneWithOneSeed_ShowsTheSeed() =>
        Assert.Equal(("371371", "#371", false), Row(Card(null).ForSeedless("RES_MT01", CodeCandidates.Match("RES_MT01", null, Table(("371371", "625"))))));

    [Fact]
    public void Card_OneSeedlessOnly_SaysNoSeed() =>
        Assert.Equal(("???", "seed yok", true), Row(Card(null).ForSeedless("RES_MT01", CodeCandidates.Match("RES_MT01", null, Table(("", "625"))))));

    [Fact]
    public void Card_SeededOrNoCodeTrial_Unchanged()
    {
        Assert.Equal(Card("296296"), Card("296296").ForSeedless("RES_MT01", null));
        Assert.Null(Card(null).ForSeedless("RES_MT02", null).Seed);
    }
}
