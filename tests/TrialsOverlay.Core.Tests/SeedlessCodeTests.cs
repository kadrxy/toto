using System.Text;

namespace TrialsOverlay.Core.Tests;

// Seedless codes (spec 2026-12-18-seedless-codes-design.md): an entry with Seed "" is keyed by trial and canonical code.
public class SeedlessCodeTests
{
    static readonly DateTimeOffset At = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    static AnswerEntry E(string trial, string seed, string code, int minutes = 0) => new(trial, seed, code, null, At.AddMinutes(minutes));

    [Fact] public void Table_KeepsSeveralSeedlessCodesOfOneTrial()
    {
        var t = AnswerTable.Empty.Put(E("RES_MT01", "", "266")).Put(E("RES_MT01", "", "714"));
        Assert.Equal(2, t.Count);
        Assert.Null(t.Find("RES_MT01", ""));
    }

    [Fact] public void Table_SeededAndSeedlessOfOneCode_AreTwoEntries()
    {
        var t = AnswerTable.Empty.Put(E("RES_MT01", "296296", "266")).Put(E("RES_MT01", "", "266"));
        Assert.Equal(2, t.Count);
        Assert.Equal("266", t.Find("RES_MT01", "296296")!.Code);
    }

    [Fact] public void Table_FindAndRemoveByEntry()
    {
        var seedless = E("PF_Trial", "", "abc");
        var t = AnswerTable.Empty.Put(seedless).Put(E("PF_Trial", "8008", "abc"));
        Assert.Same(seedless, t.Find(E("pf_trial", "", "ABC")));
        var r = t.Remove(E("PF_Trial", "", "ABC"));
        Assert.Equal(1, r.Count);
        Assert.NotNull(r.Find("PF_Trial", "8008"));
    }

    [Fact] public void Overlay_OwnSeedlessWinsOnTheSameCode()
    {
        var community = AnswerTable.Empty.Put(E("PF_Trial", "", "abc")).Put(E("PF_Trial", "", "def"));
        var t = AnswerTable.Overlay(community, AnswerTable.Empty.Put(E("PF_Trial", "", "ABC", 5)));
        Assert.Equal(2, t.Count);
        Assert.Equal(At.AddMinutes(5), t.Find(E("PF_Trial", "", "abc"))!.SavedAt);
    }

    [Fact] public void Entries_SeededBeforeSeedlessOnEqualTimes() =>
        Assert.Equal(new[] { "296296", "" }, AnswerTable.Empty.Put(E("RES_MT01", "", "266")).Put(E("RES_MT01", "296296", "714")).Entries.Select(e => e.Seed));

    [Fact] public void Merge_ComparesSeedlessByCode()
    {
        var (merged, added, same, differing) = AnswerTable.Empty.Put(E("RES_MT01", "", "266")).Merge(new[] { E("RES_MT01", "", "266"), E("RES_MT01", "", "714") });
        Assert.Equal((2, 1, 1, 0), (merged.Count, added, same, differing));
    }

    [Fact] public void File_RoundTripsSeedlessAndStillRefusesABadSeed()
    {
        var t = AnswerTable.Empty.Put(E("RES_MT01", "", "266")).Put(E("RES_MT01", "296296", "714"));
        var back = AnswerFile.Parse(AnswerFile.Serialize(t), At).Table!;
        Assert.Equal(2, back.Count);
        Assert.NotNull(back.Find(E("RES_MT01", "", "266")));
        var bad = "{\"format\":\"trials-overlay-answers\",\"version\":1,\"entries\":[{\"trial\":\"RES_MT01\",\"seed\":\" \",\"code\":\"266\"}]}";
        Assert.Equal(1, AnswerFile.Parse(Encoding.UTF8.GetBytes(bad), At).Invalid);
    }

    [Fact] public void Seedless_OneCodeInTwoSpellings_IsOneEntryOneCandidateOneSave()
    {
        var s = new AnswerStore(AnswerTable.Empty, _ => null);
        s.SetCommunity(AnswerTable.Empty.Put(E("TSR_MT01", "", "a01 f11 k21")));
        var saved = new List<AnswerEntry>();
        s.Saved += saved.Add;
        Assert.Null(s.Put(E("tsr_mt01", "", "F11 A01 K21", 1)));
        Assert.Empty(saved);
        Assert.Equal(1, s.Table.Count);
        Assert.Equal(1, CodeCandidates.Match("TSR_MT01", null, s.Table)!.Count);
    }

    [Fact] public void Store_PutSeedless_SavesEachNewCode()
    {
        var s = new AnswerStore(AnswerTable.Empty, _ => null);
        var saved = new List<string>();
        s.Saved += e => saved.Add(e.Seed + "|" + e.Code);
        s.Put(E("RES_MT01", "", "266"));
        s.Put(E("RES_MT01", "", "266", 1));
        s.Put(E("RES_MT01", "", "714", 2));
        Assert.Equal(new[] { "|266", "|714" }, saved);
    }

    [Fact] public void Store_RemoveSeedless_RaisesRemovedWithTheEntry()
    {
        var own = E("TSR_MT01", "", "K21 A01 F11");
        var s = new AnswerStore(AnswerTable.Empty.Put(own), _ => null);
        var got = new List<AnswerEntry>();
        s.Removed += got.Add;
        Assert.Null(s.Remove(E("tsr_mt01", "", "A01 F11 K21")));
        Assert.Same(own, Assert.Single(got));
    }

    [Fact] public void Store_PutSeedless_SecondSpelling_KeepsTheStoredSpelling()
    {
        var s = new AnswerStore(AnswerTable.Empty, _ => null);
        var got = new List<string>();
        s.Removed += e => got.Add(e.Code);
        s.Put(E("TSR_MT01", "", "K21 A01 F11"));
        s.Put(E("TSR_MT01", "", "A01 F11 K21", 1));
        Assert.Equal("K21 A01 F11", s.Own.Entries.Single().Code);
        Assert.Null(s.Remove(E("TSR_MT01", "", "A01 F11 K21")));
        Assert.Equal(new[] { "K21 A01 F11" }, got);
    }

    [Fact] public void Store_Replace_SeedlessNext_KeepsTheStoredSpelling()
    {
        var stored = E("TSR_MT01", "", "K21 A01 F11");
        var old = E("TSR_MT01", "", "A01 F11 K22");
        var s = new AnswerStore(AnswerTable.Empty.Put(stored).Put(old), _ => null);
        Assert.Null(s.Replace(old, E("TSR_MT01", "", "A01 F11 K21", 1)));
        Assert.Equal(new[] { "K21 A01 F11" }, s.Own.Entries.Select(e => e.Code));
    }

    [Fact] public void Store_Replace_OneCommit_RemovedThenSaved()
    {
        var old = E("RES_MT01", "", "266");
        var commits = 0;
        var s = new AnswerStore(AnswerTable.Empty.Put(old), _ => { commits++; return null; });
        var events = new List<string>();
        s.Removed += e => events.Add("removed " + e.Seed + "|" + e.Code);
        s.Saved += e => events.Add("saved " + e.Seed + "|" + e.Code);
        Assert.Null(s.Replace(old, E("RES_MT01", "12012", "266", 1)));
        Assert.Equal(1, commits);
        Assert.Equal(new[] { "removed |266", "saved 12012|266" }, events);
        Assert.Equal(1, s.Own.Count);
    }

    [Fact] public void Store_Replace_SameKey_RaisesNoRemoved()
    {
        var old = E("RES_MT01", "", "266");
        var s = new AnswerStore(AnswerTable.Empty.Put(old), _ => null);
        var events = new List<string>();
        s.Removed += e => events.Add("removed");
        s.Saved += e => events.Add("saved");
        Assert.Null(s.Replace(old, E("RES_MT01", "", "266", 1)));
        Assert.Empty(events);
        Assert.Equal(1, s.Own.Count);
        Assert.Equal(At.AddMinutes(1), s.Own.Find(old)!.SavedAt);
    }

    [Fact] public void Store_Replace_NextNull_OnlyRemoves()
    {
        var old = E("RES_MT01", "", "266");
        var s = new AnswerStore(AnswerTable.Empty.Put(old), _ => null);
        var events = new List<string>();
        s.Removed += e => events.Add("removed " + e.Seed + "|" + e.Code);
        s.Saved += e => events.Add("saved " + e.Seed + "|" + e.Code);
        Assert.Null(s.Replace(old, null));
        Assert.Equal(0, s.Own.Count);
        Assert.Equal(new[] { "removed |266" }, events);
    }

    [Fact] public void Store_Replace_SaveFails_ChangesNothing()
    {
        var old = E("RES_MT01", "", "266");
        var s = new AnswerStore(AnswerTable.Empty.Put(old), _ => "locked");
        var events = new List<string>();
        s.Removed += e => events.Add("removed");
        s.Saved += e => events.Add("saved");
        Assert.Equal("locked", s.Replace(old, E("RES_MT01", "12012", "266", 1)));
        Assert.Equal(1, s.Own.Count);
        Assert.NotNull(s.Own.Find(old));
        Assert.Empty(events);
    }

    [Fact] public void Codes_ReadSeedlessEntriesWithoutMeta()
    {
        var body = "{\"version\":\"abcdef012345\",\"entries\":[{\"trial\":\"PF_Trial\",\"seed\":\"\",\"code\":\"4601\"},"
            + "{\"trial\":\"PF_Trial\",\"seed\":\"\",\"code\":\"4602\",\"up\":3,\"down\":0}],\"contributors\":[]}";
        var c = OnlineJson.Codes(200, Encoding.UTF8.GetBytes(body), At)!;
        Assert.Equal(2, c.Table.Count);
        Assert.Null(c.MetaFor("PF_Trial", ""));
        var back = CommunityFile.Parse(CommunityFile.Serialize(c), At)!;
        Assert.Equal(2, back.Table.Count);
    }

    [Fact] public void Store_SeedlessNeverShowsCommunity()
    {
        var s = new AnswerStore(AnswerTable.Empty, _ => null);
        s.SetCommunity(AnswerTable.Empty.Put(E("PF_Trial", "", "4601")));
        Assert.False(s.ShowsCommunity("PF_Trial", ""));
        Assert.Null(s.MetaFor("PF_Trial", ""));
    }

    // A seedless code is one code of its trial on İstatistik (the owner, 2026-12-24: "seed girilmese bile sen kaydet").
    [Fact] public void Stats_CountSeedlessCodesToo()
    {
        var stats = CodeStats.For(AnswerTable.Empty.Put(E("RES_MT01", "296296", "714")).Put(E("RES_MT01", "", "266")).Put(E("PF_Trial", "", "x")));
        Assert.Equal(3, stats.Total);
        Assert.Equal(2, stats.Rows.Single(r => r.TrialId == "RES_MT01").Count);
        Assert.Equal(1, stats.Rows.Single(r => r.TrialId == "PF_Trial").Count);
        Assert.DoesNotContain("RES_MT01", stats.Missing);
    }

    [Fact] public void Candidates_SeedlessJoinThePool_SeededFirst_ThenByCode()
    {
        var t = AnswerTable.Empty.Put(E("RES_MT01", "", "900", 2)).Put(E("RES_MT01", "", "100", 1)).Put(E("RES_MT01", "746746", "625"))
            .Put(E("RES_MT01", "", "625", 3));
        var set = CodeCandidates.Match("RES_MT01", null, t)!;
        Assert.Equal(new[] { "625", "100", "900" }, set.Candidates.Select(c => c.Code));
        Assert.Equal(new[] { "746746" }, set.Candidates[0].Seeds);
        Assert.Equal((false, "", ""), (set.Candidates[1].HasSeed, set.Candidates[1].SeedLabel, set.Candidates[1].CompactLabel));
    }

    [Fact] public void ForNotepad_SeedlessOnlyTrial_GivesTheCard() =>
        Assert.Equal(1, CodeCandidates.ForNotepad("RES_MT01", null, AnswerTable.Empty.Put(E("RES_MT01", "", "266")))!.Count);

    [Theory]
    [InlineData("RES_MT01", "266", true)]
    [InlineData("RES_MT01", "26", false)]
    [InlineData("RES_MT02", "266", false)]
    [InlineData("PF_Trial", "4601", false)] // no candidate pool: kept locally only
    public void Contributes_SeedlessOnlyACompleteCode(string trial, string code, bool expected) =>
        Assert.Equal(expected, OnlineFlow.Contributes(E(trial, "", code)));

    // Final review M4: a seedless code is shared only where it can feed a candidate pool (Murder, Broadcast, Beguile, Decoder).
    [Theory]
    [InlineData("RES_MT01", "266", true, true)]
    [InlineData("NEW_MT01", "Taç 1, Kupa 5", false, false)]
    public void SeedlessEntry_IsSharedOnlyWhereItFeedsCandidates(string trial, string code, bool contributes, bool withdraws)
    {
        Assert.Equal(contributes, OnlineFlow.Contributes(E(trial, "", code)));
        Assert.Equal(withdraws, OnlineFlow.Withdraws(E(trial, "", code)));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("296296", true)]
    [InlineData("0", false)]
    [InlineData("run:20261218T100000000", false)]
    public void Withdraws_SeedlessAndRealSeeds(string seed, bool expected) => Assert.Equal(expected, OnlineFlow.Withdraws(E("RES_MT01", seed, "266")));

    [Fact] public void Bodies_SeedlessCarryTheCode() =>
        Assert.Equal(("{\"trial\":\"PF_Trial\",\"seed\":\"\",\"code\":\"4601\"}", "{\"trial\":\"PF_Trial\",\"seed\":\"999999\"}", "{\"trial\":\"PF_Trial\",\"seed\":\"\",\"code\":\"4601\"}"),
            (Encoding.UTF8.GetString(OnlineJson.WithdrawBody(E("PF_Trial", "", "4601"))), Encoding.UTF8.GetString(OnlineJson.WithdrawBody(E("PF_Trial", "999999", "4601"))),
             Encoding.UTF8.GetString(OnlineJson.ContributeBody(E("PF_Trial", "", "4601")))));
}

[Collection("Language")]
public sealed class SeedlessTextTests
{
    [Fact] public void Texts_Turkish() =>
        Assert.Equal(("seed yok", "Oyun sonundaki REF numarasını gir", "REF #", "REF 1 ile 999 arasında olmalı"),
            (WindowText.NoSeed, WindowText.RefPrompt, WindowText.RefPlaceholder, WindowText.RefInvalid));
}
