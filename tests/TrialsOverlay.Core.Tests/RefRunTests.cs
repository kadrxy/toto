using System.Text;

namespace TrialsOverlay.Core.Tests;

public class RefRunTests
{
    static readonly DateTimeOffset At = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
    static readonly DateTimeOffset At2 = At.AddMinutes(1);

    static AnswerEntry Entry(string trial, string seed, string code) => new AnswerEntry(trial, seed, code, null, At);

    [Theory]
    [InlineData("12", 12)] [InlineData(" 7 ", 7)] [InlineData("#999", 999)] [InlineData("007", 7)] [InlineData("1", 1)]
    public void RefNumber_Accepts(string text, int expected)
    {
        Assert.True(RefNumber.TryParse(text, out var n));
        Assert.Equal(expected, n);
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("0")] [InlineData("000")] [InlineData("1000")] [InlineData("-5")]
    [InlineData("1e2")] [InlineData("12a")] [InlineData("٣")] [InlineData("##1")] [InlineData("1 2")]
    public void RefNumber_Refuses(string? text) => Assert.False(RefNumber.TryParse(text, out _));

    [Fact] public void RefNumber_Seed() => Assert.Equal(("1001", "12012", "999999"), (RefNumber.Seed(1), RefNumber.Seed(12), RefNumber.Seed(999)));

    [Fact]
    public void Runs_RememberTheRefSeedBesideTheSavedEntry()
    {
        var runs = new SeedlessRuns();
        var e = new AnswerEntry("RES_MT01", "", "266", null, At);
        runs.SetSaved("k", e);
        runs.SetRef("k", 12);
        Assert.Equal("12012", runs.SeedFor("k"));
        Assert.Same(e, runs.SavedFor("k"));
        Assert.Null(runs.SeedFor("other"));
        runs.SetRef(null, 5);
        Assert.Null(runs.SeedFor(null));
    }

    [Fact] public void MoveTarget_FreeSeed_IsTheEntryUnderTheSeed() =>
        Assert.Equal(new AnswerEntry("RES_MT01", "12012", "266", null, At2), SeedlessRuns.MoveTarget(new AnswerEntry("RES_MT01", "", "266", null, At), "12012", AnswerTable.Empty, At2));

    [Fact]
    public void MoveTarget_SeedShowsTheSameCode_IsNull()
    {
        Assert.Null(SeedlessRuns.MoveTarget(Entry("RES_MT01", "", "266"), "12012", AnswerTable.Empty.Put(Entry("RES_MT01", "12012", "266")), At2));
        Assert.Null(SeedlessRuns.MoveTarget(Entry("TSR_MT01", "", "F11 A01 K21"), "12012", AnswerTable.Empty.Put(Entry("TSR_MT01", "12012", "A01 F11 K21")), At2));
    }

    [Fact] public void MoveTarget_SeedShowsAnotherCode_MovesIt() =>
        Assert.NotNull(SeedlessRuns.MoveTarget(Entry("RES_MT01", "", "266"), "12012", AnswerTable.Empty.Put(Entry("RES_MT01", "12012", "714")), At2));

    [Fact]
    public void RefTypo_ThenChange_LeavesOnlyTheNewSeed()
    {
        var seedless = Entry("RES_MT01", "", "266");
        var s = new AnswerStore(AnswerTable.Empty.Put(seedless), _ => null);
        var removed = new List<string>();
        var saved = new List<string>();
        s.Removed += e => removed.Add(Encoding.UTF8.GetString(OnlineJson.WithdrawBody(e)));
        s.Saved += e => saved.Add(e.Seed);
        var atTypo = SeedlessRuns.MoveTarget(seedless, RefNumber.Seed(12), s.Table, At2)!;
        Assert.Null(s.Replace(seedless, atTypo));
        Assert.Null(s.Replace(atTypo, SeedlessRuns.MoveTarget(atTypo, RefNumber.Seed(21), s.Table, At2)));
        Assert.Equal(new[] { "21021" }, s.Own.Entries.Select(e => e.Seed));
        Assert.Equal(new[] { "{\"trial\":\"RES_MT01\",\"seed\":\"\",\"code\":\"266\"}", "{\"trial\":\"RES_MT01\",\"seed\":\"12012\"}" }, removed);
        Assert.Equal(new[] { "12012", "21021" }, saved);
    }

    // The old entry is a community code (shown from the community table, not in Own): nothing of it is withdrawn, the
    // community table is untouched, and only the next entry lands in Own and is contributed (Saved).
    [Fact]
    public void Replace_OldIsACommunityEntry_PutsNextInOwnWithoutRemoving()
    {
        var community = Entry("RES_MT01", "12012", "714");
        var s = new AnswerStore(AnswerTable.Empty, _ => null);
        s.SetCommunity(AnswerTable.Empty.Put(community));
        var removed = new List<AnswerEntry>();
        var saved = new List<AnswerEntry>();
        s.Removed += removed.Add;
        s.Saved += saved.Add;
        var next = Entry("RES_MT01", "21021", "266");
        Assert.Null(s.Replace(community, next));
        Assert.Equal(new[] { next }, s.Own.Entries);
        Assert.Empty(removed);
        Assert.Equal(new[] { next }, saved);
        Assert.Equal(community, s.Community.Find("RES_MT01", "12012"));
        Assert.Equal(community, s.Table.Find("RES_MT01", "12012"));
    }

    [Fact]
    public void Replace_OldIsACommunityEntry_NextNull_ChangesNothingAndRaisesNothing()
    {
        var community = Entry("RES_MT01", "12012", "714");
        var s = new AnswerStore(AnswerTable.Empty, _ => null);
        s.SetCommunity(AnswerTable.Empty.Put(community));
        var events = 0;
        s.Removed += _ => events++;
        s.Saved += _ => events++;
        Assert.Null(s.Replace(community, null));
        Assert.Empty(s.Own.Entries);
        Assert.Equal(community, s.Table.Find("RES_MT01", "12012"));
        Assert.Equal(0, events);
    }

    // Same key, another code: the own code now hides the community one; the community entry was never own, so no withdrawal.
    [Fact]
    public void Replace_OldIsACommunityEntry_NextUnderTheSameKey_HidesItAndContributes()
    {
        var community = Entry("RES_MT01", "12012", "714");
        var s = new AnswerStore(AnswerTable.Empty, _ => null);
        s.SetCommunity(AnswerTable.Empty.Put(community));
        var removed = 0;
        var saved = new List<AnswerEntry>();
        s.Removed += _ => removed++;
        s.Saved += saved.Add;
        var next = Entry("RES_MT01", "12012", "266");
        Assert.Null(s.Replace(community, next));
        Assert.Equal(new[] { next }, s.Own.Entries);
        Assert.Equal(0, removed);
        Assert.Equal(new[] { next }, saved);
        Assert.Equal(next, s.Table.Find("RES_MT01", "12012"));
        Assert.False(s.ShowsCommunity("RES_MT01", "12012"));
    }

    [Fact]
    public void TakesRef_OnlySeedlessCodeRunsWithARunKey()
    {
        var run = TrialState.Inactive with { Active = true, TrialId = "RES_MT01", RunStart = new DateTime(2026, 12, 18, 10, 0, 0) };
        Assert.True(TrialCard.TakesRef(run));
        Assert.False(TrialCard.TakesRef(run with { Seed = "296296" }));
        Assert.False(TrialCard.TakesRef(run with { TrialId = "RES_MT02" }));
        Assert.False(TrialCard.TakesRef(run with { RunStart = null }));
    }

    [Fact]
    public void TakesRef_NotInAnEscalationRun()
    {
        var run = TrialState.Inactive with { Active = true, TrialId = "RES_MT01", RunStart = new DateTime(2026, 12, 18, 10, 0, 0) };
        Assert.True(TrialCard.TakesRef(run with { Modifiers = System.Collections.Immutable.ImmutableList.Create("TrappedDoors") }));
        Assert.False(TrialCard.TakesRef(run with { Modifiers = System.Collections.Immutable.ImmutableList.Create("TrappedDoors", "Escalation") }));
        Assert.True(TrialCard.TakesRef(run with { Modifiers = System.Collections.Immutable.ImmutableList.Create("escalation") }));
    }

    [Fact]
    public void StaysPut_AlreadyUnderTheSeed_OrTheSeedHoldsAnotherOwnCode()
    {
        var seedless = Entry("RES_MT01", "", "266");
        var own714 = new AnswerStore(AnswerTable.Empty.Put(seedless).Put(Entry("RES_MT01", "12012", "714")), _ => null);
        Assert.True(SeedlessRuns.StaysPut(seedless, "12012", own714));
        Assert.False(SeedlessRuns.StaysPut(seedless, "21021", own714));
        Assert.True(SeedlessRuns.StaysPut(Entry("RES_MT01", "21021", "266"), "21021", own714));
        // The own code under the seed is the same one: that is the drop case, not a stay.
        var same = new AnswerStore(AnswerTable.Empty.Put(seedless).Put(Entry("RES_MT01", "12012", "266")), _ => null);
        Assert.False(SeedlessRuns.StaysPut(seedless, "12012", same));
    }

    [Fact]
    public void StaysPut_TheSeedHoldsAnOwnCommunityCode_OnlyWhenOwn()
    {
        var seedless = Entry("RES_MT01", "", "266");
        var store = new AnswerStore(AnswerTable.Empty.Put(seedless), _ => null);
        store.SetCommunity(CommunityCodes.Create("v", new[] { (Entry("RES_MT01", "12012", "714"), (CodeMeta?)new CodeMeta(null, 0, 0, CodeVote.None, true)) }));
        Assert.True(SeedlessRuns.StaysPut(seedless, "12012", store));
        store.SetCommunity(CommunityCodes.Create("v", new[] { (Entry("RES_MT01", "12012", "714"), (CodeMeta?)new CodeMeta(null, 0, 0, CodeVote.None, false)) }));
        Assert.False(SeedlessRuns.StaysPut(seedless, "12012", store));
        store.SetCommunity(AnswerTable.Empty);
        Assert.False(SeedlessRuns.StaysPut(seedless, "12012", store));
    }

    [Fact]
    public void Runs_ForgettingTheSavedEntryKeepsTheRefSeed()
    {
        var runs = new SeedlessRuns();
        runs.SetSaved("k", Entry("RES_MT01", "", "266"));
        runs.SetRef("k", 12);
        runs.SetSaved("k", null);
        Assert.Null(runs.SavedFor("k"));
        Assert.Equal("12012", runs.SeedFor("k"));
    }

    [Fact]
    public void Runs_ARefOnlyRunCountsAgainstTheCapacity()
    {
        var runs = new SeedlessRuns();
        for (var i = 0; i <= SeedlessRuns.Capacity; i++) runs.SetRef("run" + i, 5);
        Assert.Null(runs.SeedFor("run0"));
        Assert.Equal("5005", runs.SeedFor("run1"));
        Assert.Equal("5005", runs.SeedFor("run" + SeedlessRuns.Capacity));
    }

    [Fact]
    public void TakesRef_NotForAnInactiveRun() =>
        Assert.False(TrialCard.TakesRef(TrialState.Inactive with { Active = false, TrialId = "RES_MT01", RunStart = new DateTime(2026, 12, 18, 10, 0, 0) }));
}
