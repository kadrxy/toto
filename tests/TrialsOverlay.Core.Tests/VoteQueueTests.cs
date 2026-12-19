namespace TrialsOverlay.Core.Tests;

// Release 1.3.0, S2d round 2 (review M2, M3): at most one vote request in flight per (trial, seed); presses meanwhile
// only change the optimistic row and the latest wanted vote, sent when the answer arrives; only the answer to the last
// request sent applies its counts; a vote the server did not count puts the row back as it was before the burst.
public class VoteQueueTests
{
    static readonly PlayerCard Moth = new("Moth", 38, 12, 45);
    static readonly CodeMeta Before = new(Moth, 3, 1, CodeVote.None);

    [Fact] public void FirstPress_SendsAtOnce()
    {
        var q = new VoteQueue();
        Assert.True(q.Press("RES_MT01", "978978", "266", Before, CodeVote.Up));
        Assert.True(q.InFlight("RES_MT01", "978978"));
    }

    [Fact] public void PressWhileInFlight_Waits()
    {
        var q = new VoteQueue();
        q.Press("RES_MT01", "978978", "266", Before, CodeVote.Up);
        Assert.False(q.Press("RES_MT01", "978978", "266", Before with { Up = 4, Mine = CodeVote.Up }, CodeVote.None));
    }

    [Fact] public void OtherKey_HasItsOwnRequest()
    {
        var q = new VoteQueue();
        q.Press("RES_MT01", "978978", "266", Before, CodeVote.Up);
        Assert.True(q.Press("TSR_MT01", "215215", "C01 I14 L25", Before, CodeVote.Down));
        Assert.False(q.InFlight("FPI_MT01", "77077"));
    }

    [Fact] public void Key_IgnoresCase()
    {
        var q = new VoteQueue();
        q.Press("RES_MT01", "978978", "266", Before, CodeVote.Up);
        Assert.True(q.InFlight("res_mt01", "978978"));
        Assert.False(q.Press("Res_Mt01", "978978", "266", Before, CodeVote.Down));
    }

    [Fact] public void Voted_NothingPressedMeanwhile_AppliesTheCountsAndEnds()
    {
        var q = new VoteQueue();
        q.Press("RES_MT01", "978978", "266", Before, CodeVote.Up);
        var step = q.Answer("RES_MT01", "978978", new VoteResult(VoteStatus.Voted, 9, 2));
        Assert.Equal(new VoteStep(VoteStepKind.Apply, "266", CodeVote.Up, 9, 2), step);
        Assert.False(q.InFlight("RES_MT01", "978978"));
        Assert.True(q.Press("RES_MT01", "978978", "266", Before, CodeVote.Down));
    }

    [Fact] public void Voted_ADifferentVotePressedMeanwhile_SendsTheLatestOnly()
    {
        var q = new VoteQueue();
        q.Press("RES_MT01", "978978", "266", Before, CodeVote.Up);
        q.Press("RES_MT01", "978978", "266", Before with { Up = 4, Mine = CodeVote.Up }, CodeVote.None);
        q.Press("RES_MT01", "978978", "266", Before, CodeVote.Down);
        var step = q.Answer("RES_MT01", "978978", new VoteResult(VoteStatus.Voted, 4, 1));
        Assert.Equal(new VoteStep(VoteStepKind.Send, "266", CodeVote.Down), step);
        Assert.True(q.InFlight("RES_MT01", "978978"));
        // The answer to the last request sent is the one whose counts apply.
        Assert.Equal(new VoteStep(VoteStepKind.Apply, "266", CodeVote.Down, 3, 2),
            q.Answer("RES_MT01", "978978", new VoteResult(VoteStatus.Voted, 3, 2)));
        Assert.False(q.InFlight("RES_MT01", "978978"));
    }

    [Fact] public void Voted_PressedBackToTheSentVote_AppliesTheCounts()
    {
        // Up sent, then cleared and pressed again while in flight: the latest wanted vote is the one sent.
        var q = new VoteQueue();
        q.Press("RES_MT01", "978978", "266", Before, CodeVote.Up);
        q.Press("RES_MT01", "978978", "266", Before with { Up = 4, Mine = CodeVote.Up }, CodeVote.None);
        q.Press("RES_MT01", "978978", "266", Before, CodeVote.Up);
        Assert.Equal(new VoteStep(VoteStepKind.Apply, "266", CodeVote.Up, 4, 1),
            q.Answer("RES_MT01", "978978", new VoteResult(VoteStatus.Voted, 4, 1)));
    }

    [Theory]
    [InlineData(VoteStatus.Stale)]
    [InlineData(VoteStatus.NoCode)]
    [InlineData(VoteStatus.Failed)]
    public void NotCounted_RestoresTheMetaFromBeforeTheBurst(VoteStatus status)
    {
        var q = new VoteQueue();
        q.Press("RES_MT01", "978978", "266", Before, CodeVote.Up);
        q.Press("RES_MT01", "978978", "266", Before with { Up = 4, Mine = CodeVote.Up }, CodeVote.Down);
        Assert.Equal(new VoteStep(VoteStepKind.Restore, "266", Meta: Before), q.Answer("RES_MT01", "978978", new VoteResult(status)));
        Assert.False(q.InFlight("RES_MT01", "978978"));
    }

    [Fact] public void NotCounted_AfterACountedOne_RestoresWhatTheServerCounted()
    {
        // Up counted (the server says 4 up, 1 down), then the Down that followed failed: the row goes back to Up 4/1.
        var q = new VoteQueue();
        q.Press("RES_MT01", "978978", "266", Before, CodeVote.Up);
        q.Press("RES_MT01", "978978", "266", Before with { Up = 4, Mine = CodeVote.Up }, CodeVote.Down);
        q.Answer("RES_MT01", "978978", new VoteResult(VoteStatus.Voted, 4, 1));
        Assert.Equal(new VoteStep(VoteStepKind.Restore, "266", Meta: new CodeMeta(Moth, 4, 1, CodeVote.Up)),
            q.Answer("RES_MT01", "978978", VoteResult.Failed));
    }

    [Fact] public void Counts_BelowZero_CountAsZero()
    {
        var q = new VoteQueue();
        q.Press("RES_MT01", "978978", "266", Before, CodeVote.Up);
        Assert.Equal(new VoteStep(VoteStepKind.Apply, "266", CodeVote.Up, 0, 0),
            q.Answer("RES_MT01", "978978", new VoteResult(VoteStatus.Voted, -3, -1)));
    }

    [Fact] public void NewCodeWhileInFlight_SendsForTheNewCodeAndRestoresItsOwnBaseline()
    {
        // A codes sync changed the community code during the request: the next press is for the new code.
        var q = new VoteQueue();
        q.Press("RES_MT01", "978978", "266", Before, CodeVote.Up);
        var fresh = new CodeMeta(null, 0, 0, CodeVote.None);
        Assert.False(q.Press("RES_MT01", "978978", "267", fresh, CodeVote.Up));
        // Up was the vote sent, but for the old code: the new code still needs its own request.
        Assert.Equal(new VoteStep(VoteStepKind.Send, "267", CodeVote.Up), q.Answer("RES_MT01", "978978", new VoteResult(VoteStatus.Voted, 4, 1)));
        Assert.Equal(new VoteStep(VoteStepKind.Restore, "267", Meta: fresh), q.Answer("RES_MT01", "978978", new VoteResult(VoteStatus.NoCode)));
    }

    // Review S2d-r2 M1: the old code's request answers Stale because a codes sync brought a new code, and the latest press
    // was on that new code: it is sent for the new code, the burst goes on with the new code's baseline.
    [Fact] public void StaleOldCode_LatestPressOnTheNewCode_SendsIt()
    {
        var q = new VoteQueue();
        q.Press("RES_MT01", "978978", "266", Before, CodeVote.Up);
        var fresh = new CodeMeta(null, 0, 0, CodeVote.None);
        Assert.False(q.Press("RES_MT01", "978978", "267", fresh, CodeVote.Up));
        Assert.Equal(new VoteStep(VoteStepKind.Send, "267", CodeVote.Up), q.Answer("RES_MT01", "978978", new VoteResult(VoteStatus.Stale)));
        Assert.True(q.InFlight("RES_MT01", "978978"));
        // The new code's request then fails: the new code's row from before its press comes back.
        Assert.Equal(new VoteStep(VoteStepKind.Restore, "267", Meta: fresh), q.Answer("RES_MT01", "978978", VoteResult.Failed));
    }

    // Stale for the code the latest press was on (no new code), or a new code with a NoCode / Failed answer: restore as before.
    [Theory]
    [InlineData(VoteStatus.NoCode)]
    [InlineData(VoteStatus.Failed)]
    public void OldCodeNotCountedOtherwise_LatestPressOnTheNewCode_Restores(VoteStatus status)
    {
        var q = new VoteQueue();
        q.Press("RES_MT01", "978978", "266", Before, CodeVote.Up);
        var fresh = new CodeMeta(null, 0, 0, CodeVote.None);
        q.Press("RES_MT01", "978978", "267", fresh, CodeVote.Up);
        Assert.Equal(new VoteStep(VoteStepKind.Restore, "267", Meta: fresh), q.Answer("RES_MT01", "978978", new VoteResult(status)));
        Assert.False(q.InFlight("RES_MT01", "978978"));
    }

    [Fact] public void Stale_SameCode_Restores()
    {
        var q = new VoteQueue();
        q.Press("RES_MT01", "978978", "266", Before, CodeVote.Up);
        q.Press("RES_MT01", "978978", "266", Before with { Up = 4, Mine = CodeVote.Up }, CodeVote.Down);
        Assert.Equal(new VoteStep(VoteStepKind.Restore, "266", Meta: Before), q.Answer("RES_MT01", "978978", new VoteResult(VoteStatus.Stale)));
    }

    [Fact] public void Answer_WithNothingInFlight_IsNone()
    {
        var q = new VoteQueue();
        Assert.Equal(VoteStep.None, q.Answer("RES_MT01", "978978", new VoteResult(VoteStatus.Voted, 1, 0)));
    }

    [Fact] public void Drop_EndsTheBurstAndGivesItsBaseline()
    {
        var q = new VoteQueue();
        q.Press("RES_MT01", "978978", "266", Before, CodeVote.Up);
        Assert.Equal(Before, q.Drop("RES_MT01", "978978"));
        Assert.False(q.InFlight("RES_MT01", "978978"));
        Assert.Null(q.Drop("RES_MT01", "978978"));
        Assert.Equal(VoteStep.None, q.Answer("RES_MT01", "978978", new VoteResult(VoteStatus.Voted, 1, 0)));
    }
}

// Review M3: the row's metadata put back after a vote the server did not count.
public class RestoreMetaTests
{
    static readonly DateTimeOffset T = new(2026, 12, 7, 5, 0, 0, TimeSpan.Zero);
    static AnswerEntry E(string trial, string seed, string code) => new(trial, seed, code, null, T);
    static readonly PlayerCard Moth = new("Moth", null, null, null);
    static readonly CodeMeta Sent = new(Moth, 3, 0, CodeVote.None);

    static AnswerStore Store(AnswerTable? own = null)
    {
        var store = new AnswerStore(own ?? AnswerTable.Empty, _ => null);
        store.SetCommunity(CommunityCodes.Create("v", new (AnswerEntry, CodeMeta?)[]
        {
            (E("A", "1001", "c1"), Sent),
            (E("B", "1001", "x"), null),
        }));
        return store;
    }

    [Fact] public void Restore_PutsTheCountsAndTheVoteBackAndRaisesCommunityChanged()
    {
        var s = Store();
        s.ApplyVote("A", "1001", CodeVote.Up);
        var table = s.Table;
        int changed = 0, community = 0;
        s.Changed += () => changed++;
        s.CommunityChanged += () => community++;
        Assert.True(s.RestoreMeta("a", "1001", "C1", Sent));
        Assert.Equal(Sent, s.MetaFor("A", "1001"));
        Assert.Equal((0, 1), (changed, community));
        Assert.Same(table, s.Table);
    }

    [Fact] public void Restore_KeepsTheAdderTheServerSentLast()
    {
        var s = Store();
        s.ApplyVote("A", "1001", CodeVote.Down);
        Assert.True(s.RestoreMeta("A", "1001", "c1", new CodeMeta(null, 3, 0, CodeVote.None)));
        Assert.Equal(Sent, s.MetaFor("A", "1001"));
    }

    [Fact] public void Restore_CountsBelowZero_CountAsZero()
    {
        var s = Store();
        Assert.True(s.RestoreMeta("A", "1001", "c1", new CodeMeta(Moth, -2, -1, CodeVote.Up)));
        Assert.Equal(new CodeMeta(Moth, 0, 0, CodeVote.Up), s.MetaFor("A", "1001"));
    }

    [Fact] public void Restore_SameAsShown_ChangesNothing()
    {
        var s = Store();
        var community = 0;
        s.CommunityChanged += () => community++;
        Assert.False(s.RestoreMeta("A", "1001", "c1", Sent));
        Assert.Equal(0, community);
    }

    [Fact] public void Restore_AnotherCodeShownNow_ChangesNothing()
    {
        var s = Store();
        s.ApplyVote("A", "1001", CodeVote.Up);
        Assert.False(s.RestoreMeta("A", "1001", "c2", Sent));
        Assert.Equal(CodeVote.Up, s.MetaFor("A", "1001")!.Mine);
    }

    [Fact] public void Restore_NoMetadata_ChangesNothing() => Assert.False(Store().RestoreMeta("B", "1001", "x", Sent));

    [Fact] public void Restore_OwnCodeShown_ChangesNothing()
    {
        var s = Store(AnswerTable.Empty.Put(E("A", "1001", "mine")));
        Assert.False(s.RestoreMeta("A", "1001", "c1", Sent));
        Assert.Null(s.MetaFor("A", "1001"));
    }
}

// Review M5: MetaFor and ShowsCommunity follow the own codes too (a save raises Changed only), so the UI listens to both.
public class OwnCodeHidesCommunityTests
{
    static readonly DateTimeOffset T = new(2026, 12, 7, 5, 0, 0, TimeSpan.Zero);
    static AnswerEntry E(string trial, string seed, string code) => new(trial, seed, code, null, T);

    [Fact] public void OwnSaveOfADifferentCode_HidesTheCommunityCodeAndItsMeta()
    {
        var s = new AnswerStore(AnswerTable.Empty, _ => null);
        s.SetCommunity(CommunityCodes.Create("v", new (AnswerEntry, CodeMeta?)[]
        {
            (E("RES_MT01", "978978", "266"), new CodeMeta(new PlayerCard("Moth", null, null, null), 3, 0, CodeVote.Up)),
        }));
        Assert.True(s.ShowsCommunity("RES_MT01", "978978"));
        int changed = 0, community = 0;
        s.Changed += () => changed++;
        s.CommunityChanged += () => community++;
        Assert.Null(s.Put(E("RES_MT01", "978978", "123")));
        Assert.False(s.ShowsCommunity("RES_MT01", "978978"));
        Assert.Null(s.MetaFor("RES_MT01", "978978"));
        Assert.Equal((1, 0), (changed, community));
        // Deleting the own code shows the community code again (Changed only, too).
        Assert.Null(s.Remove(new AnswerEntry("RES_MT01", "978978", "123", null, DateTimeOffset.UnixEpoch)));
        Assert.True(s.ShowsCommunity("RES_MT01", "978978"));
        Assert.Equal((2, 0), (changed, community));
    }
}

// Review I1 (App part): the consent bar for a session from before the new consent text, and its texts.
[Collection("Language")]
public class ConsentBarTests
{
    const string Tok = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ";
    const string Dev = "0f8fad5b-d9cb-469f-a165-70867728950e";
    const string Profile = "7c9e6679-7425-40de-944b-e07fc1f90ae7";
    static readonly SessionData Current = new(Tok, Dev, new OnlineUser("123", "Kadir"), new DateTime(2026, 12, 7, 10, 30, 0, DateTimeKind.Utc));
    static readonly SessionData Legacy = Current.WithConsent(SessionData.LegacyConsent);

    [Fact] public void AsksConsent_OnlyForALegacySessionWithTheGateOpen()
    {
        Assert.True(OnlineFlow.AsksConsent(Legacy, open: true));
        Assert.False(OnlineFlow.AsksConsent(Legacy, open: false));
        Assert.False(OnlineFlow.AsksConsent(Current, open: true));
        Assert.False(OnlineFlow.AsksConsent(null, open: true));
        Assert.False(OnlineFlow.AsksConsent(Legacy.WithConsent(SessionData.ProfileConsent), open: true));
    }

    [Fact] public void LegacySession_NeverAsksForAProfileCheck()
    {
        Assert.False(OnlineFlow.SendsProfile(null, OnlineFlow.ProfileFor(Legacy, Profile)));
        Assert.True(OnlineFlow.SendsProfile(null, OnlineFlow.ProfileFor(Current, Profile)));
        // After the consent: the id the legacy session never sent is new.
        Assert.True(OnlineFlow.SendsProfile(OnlineFlow.ProfileFor(Legacy, Profile),
            OnlineFlow.ProfileFor(Legacy.WithConsent(SessionData.ProfileConsent), Profile)));
    }

    [Fact] public void Texts_Turkish()
    {
        Assert.Equal("Giriş onayı güncellendi: oyun profil kimliğin saklanır, paylaştığın kodlar oyun içi adın ve avatarınla gösterilir.",
            WindowText.ConsentNew);
        Assert.Equal("Kabul ediyorum", WindowText.ConsentAccept);
        Assert.Equal("Sonra", WindowText.ConsentLater);
    }

    [Fact] public void Texts_English()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(Locales.English, TestLanguage.Load(Locales.English), null));
            Assert.Equal("The sign-in consent has changed: your game profile id is stored and the codes you share show your in-game name and avatar.",
                WindowText.ConsentNew);
            Assert.Equal("I accept", WindowText.ConsentAccept);
            Assert.Equal("Later", WindowText.ConsentLater);
        }
        finally
        {
            Strings.Use(previous);
        }
    }
}
