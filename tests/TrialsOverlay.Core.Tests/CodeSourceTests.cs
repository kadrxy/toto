namespace TrialsOverlay.Core.Tests;

// Release 1.3.0 (spec B, D): the source line under a known code (own record, added by a player, the community archive)
// and when the vote row shows (the gate open, a real seed, the server's metadata for the community code shown).
[Collection("Language")]
public class CodeSourceTests
{
    static readonly DateTimeOffset T = new(2026, 12, 7, 5, 0, 0, TimeSpan.Zero);
    static AnswerEntry E(string trial, string seed, string code, string? difficulty = null) => new(trial, seed, code, difficulty, T);

    static readonly PlayerCard Moth = new("Moth", 38, 12, 45);
    static readonly CodeMeta Added = new(Moth, 3, 0, CodeVote.Up);
    static readonly CodeMeta Archive = new(null, 1, 2, CodeVote.Down);

    // RES 978978: added by Moth; TSR 215215: the archive; SR 396396: no metadata (a 1.2.0 cache); FPI 12345: not a real
    // seed (not n x 1001).
    static CommunityCodes Codes() => CommunityCodes.Create("v1", new (AnswerEntry, CodeMeta?)[]
    {
        (E("RES_MT01", "978978", "266"), Added),
        (E("TSR_MT01", "215215", "C01 I14 L25"), Archive),
        (E("SR_Trial", "396396", "Taç 1, Kupa 5"), null),
        (E("FPI_MT01", "12345", "moon"), Added),
    });

    static AnswerStore Store(params AnswerEntry[] own)
    {
        var table = AnswerTable.Empty;
        foreach (var e in own) table = table.Put(e);
        var store = new AnswerStore(table, _ => null);
        store.SetCommunity(Codes());
        return store;
    }

    [Fact] public void OwnCode_NoCommunityCode_IsOwnWithoutVotes()
    {
        var s = Store(E("DTS_MT01", "5005", "4 7 1 9", "Hard"));
        Assert.Equal(new CodeSource(SourceKind.Own, null, null), CodeSource.For(s, "DTS_MT01", "5005", votesShow: true));
    }

    [Fact] public void OwnCode_DiffersFromTheCommunityOne_IsOwnWithoutVotes() =>
        Assert.Equal(new CodeSource(SourceKind.Own, null, null),
            CodeSource.For(Store(E("RES_MT01", "978978", "123")), "RES_MT01", "978978", votesShow: true));

    [Fact] public void CommunityCodeWithBy_IsAddedWithTheCardAndTheVotes() =>
        Assert.Equal(new CodeSource(SourceKind.Added, Moth, Added), CodeSource.For(Store(), "RES_MT01", "978978", votesShow: true));

    // Final review M1: the caller's own contribution shows its adder line and badge, never a vote row.
    [Fact] public void OwnContribution_IsAddedWithoutVotes()
    {
        var store = new AnswerStore(AnswerTable.Empty, _ => null);
        var mine = new CodeMeta(Moth, 3, 0, CodeVote.None, Own: true);
        store.SetCommunity(CommunityCodes.Create("v1", new (AnswerEntry, CodeMeta?)[] { (E("RES_MT01", "978978", "266"), mine) }));
        var source = CodeSource.For(store, "RES_MT01", "978978", votesShow: true);
        Assert.Equal(new CodeSource(SourceKind.Added, Moth, null), source);
        Assert.Equal(WindowText.SourceAdded("Moth"), source.Line(E("RES_MT01", "978978", "266")));
    }

    [Fact] public void OwnArchiveCode_IsArchiveWithoutVotes()
    {
        var store = new AnswerStore(AnswerTable.Empty, _ => null);
        store.SetCommunity(CommunityCodes.Create("v1", new (AnswerEntry, CodeMeta?)[]
            { (E("RES_MT01", "978978", "266"), new CodeMeta(null, 3, 0, CodeVote.None, Own: true)) }));
        Assert.Equal(new CodeSource(SourceKind.Archive, null, null), CodeSource.For(store, "RES_MT01", "978978", votesShow: true));
    }

    [Fact] public void OwnCodeEqualToTheCommunityOne_ShowsTheCommunitySource()
    {
        var s = Store();
        Assert.Null(s.Put(E("RES_MT01", "978978", "266")));
        Assert.Equal(new CodeSource(SourceKind.Added, Moth, Added), CodeSource.For(s, "res_mt01", "978978", votesShow: true));
    }

    [Fact] public void CommunityCodeWithoutBy_IsTheArchive() =>
        Assert.Equal(new CodeSource(SourceKind.Archive, null, Archive), CodeSource.For(Store(), "TSR_MT01", "215215", votesShow: true));

    [Fact] public void CommunityCodeWithoutMetadata_IsTheArchiveWithoutVotes() =>
        Assert.Equal(new CodeSource(SourceKind.Archive, null, null), CodeSource.For(Store(), "SR_Trial", "396396", votesShow: true));

    [Fact] public void GateClosed_KeepsTheSourceButHidesTheVotes()
    {
        var s = Store();
        Assert.Equal(new CodeSource(SourceKind.Added, Moth, null), CodeSource.For(s, "RES_MT01", "978978", votesShow: false));
        Assert.Equal(new CodeSource(SourceKind.Archive, null, null), CodeSource.For(s, "TSR_MT01", "215215", votesShow: false));
    }

    [Fact] public void NotARealSeed_HidesTheVotes() =>
        Assert.Equal(new CodeSource(SourceKind.Added, Moth, null), CodeSource.For(Store(), "FPI_MT01", "12345", votesShow: true));

    [Fact] public void UnknownKey_IsOwnWithoutVotes() =>
        Assert.Equal(new CodeSource(SourceKind.Own, null, null), CodeSource.For(Store(), "ZZZ", "1001", votesShow: true));

    [Fact] public void OptimisticVote_ShowsAtOnce_AndTheSourceIsEqualForTheSameState()
    {
        var s = Store();
        var before = CodeSource.For(s, "RES_MT01", "978978", votesShow: true);
        Assert.Equal(before, CodeSource.For(s, "RES_MT01", "978978", votesShow: true));
        s.ApplyVote("RES_MT01", "978978", CodeVote.Down);
        var after = CodeSource.For(s, "RES_MT01", "978978", votesShow: true);
        Assert.NotEqual(before, after);
        Assert.Equal(new CodeMeta(Moth, 2, 1, CodeVote.Down), after.Votes);
    }

    [Fact] public void Line_Own_IsTheOwnEntryText()
    {
        var shown = E("DTS_MT01", "5005", "4 7 1 9", "Hard");
        Assert.Equal(WindowText.OwnEntry("Hard", T), new CodeSource(SourceKind.Own, null, null).Line(shown));
    }

    [Fact] public void Line_Added_NamesThePlayer() =>
        Assert.Equal("Ekleyen: Moth", new CodeSource(SourceKind.Added, Moth, Added).Line(E("RES_MT01", "978978", "266")));

    [Fact] public void Line_Archive_IsTheCommunityArchive() =>
        Assert.Equal("Topluluk arşivi", new CodeSource(SourceKind.Archive, null, null).Line(E("TSR_MT01", "215215", "C01 I14 L25")));

    [Fact] public void Texts_Turkish()
    {
        Assert.Equal("Ekleyen: Kadrxy 620km/h", WindowText.SourceAdded("Kadrxy 620km/h"));
        Assert.Equal("Topluluk arşivi", WindowText.SourceArchive);
        Assert.Equal(("Doğru", "Yanlış"), (WindowText.VoteUp, WindowText.VoteDown));
        Assert.Equal("Discord hesabınla giriş yap.", WindowText.AccessLine);
    }

    [Fact]
    public void Texts_English()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(Locales.English, TestLanguage.Load(Locales.English), null));
            Assert.Equal("Added by Moth", WindowText.SourceAdded("Moth"));
            Assert.Equal("Community archive", WindowText.SourceArchive);
            Assert.Equal(("Correct", "Wrong"), (WindowText.VoteUp, WindowText.VoteDown));
            Assert.Equal("Sign in with your Discord account.", WindowText.AccessLine);
        }
        finally
        {
            Strings.Use(previous);
        }
    }
}

// The server's counts after a counted vote (spec B, S2c ruling): applied at once, the caller's vote kept as pressed.
public class VoteCountsTests
{
    static readonly DateTimeOffset T = new(2026, 12, 7, 5, 0, 0, TimeSpan.Zero);
    static AnswerEntry E(string trial, string seed, string code) => new(trial, seed, code, null, T);
    static readonly PlayerCard Moth = new("Moth", null, null, null);

    static AnswerStore Store(AnswerTable? own = null)
    {
        var store = new AnswerStore(own ?? AnswerTable.Empty, _ => null);
        store.SetCommunity(CommunityCodes.Create("v", new (AnswerEntry, CodeMeta?)[]
        {
            (E("A", "1001", "c1"), new CodeMeta(Moth, 3, 0, CodeVote.None)),
            (E("B", "1001", "x"), null),
        }));
        return store;
    }

    [Fact] public void Counts_ApplyAndKeepTheVote()
    {
        var s = Store();
        Assert.Equal(CodeVote.Up, s.ApplyVote("A", "1001", CodeVote.Up));
        var table = s.Table;
        int changed = 0, community = 0;
        s.Changed += () => changed++;
        s.CommunityChanged += () => community++;
        Assert.True(s.ApplyVoteCounts("a", "1001", "C1", CodeVote.Up, 7, 2));
        Assert.Equal(new CodeMeta(Moth, 7, 2, CodeVote.Up), s.MetaFor("A", "1001"));
        Assert.Equal((0, 1), (changed, community));
        Assert.Same(table, s.Table);
    }

    // The answer is taken (true: the row is the one voted on), but equal counts raise nothing (final review M2: only a
    // refused answer, false, asks for a codes sync).
    [Fact] public void Counts_SameAsShown_AreTakenAndChangeNothing()
    {
        var s = Store();
        s.ApplyVote("A", "1001", CodeVote.Up);
        var community = 0;
        s.CommunityChanged += () => community++;
        Assert.True(s.ApplyVoteCounts("A", "1001", "c1", CodeVote.Up, 4, 0));
        Assert.Equal(0, community);
    }

    // A codes sync replaced the optimistic row between the press and the answer: Mine is the server's old value.
    [Fact] public void Counts_AfterASyncReplacedTheRow_AreRefused()
    {
        var s = Store();
        s.ApplyVote("A", "1001", CodeVote.Up);
        s.SetCommunity(CommunityCodes.Create("v2", new (AnswerEntry, CodeMeta?)[] { (E("A", "1001", "c1"), new CodeMeta(Moth, 3, 0, CodeVote.None)) }));
        Assert.False(s.ApplyVoteCounts("A", "1001", "c1", CodeVote.Up, 4, 0));
        Assert.Equal(new CodeMeta(Moth, 3, 0, CodeVote.None), s.MetaFor("A", "1001"));
    }

    [Fact] public void Counts_ForAnEarlierPress_WaitForTheLaterAnswer()
    {
        var s = Store();
        s.ApplyVote("A", "1001", CodeVote.Up);
        s.ApplyVote("A", "1001", CodeVote.Down);
        Assert.False(s.ApplyVoteCounts("A", "1001", "c1", CodeVote.Up, 4, 0));
        Assert.Equal(new CodeMeta(Moth, 3, 1, CodeVote.Down), s.MetaFor("A", "1001"));
    }

    [Fact] public void Counts_ForAnotherCode_AreIgnored()
    {
        var s = Store();
        s.ApplyVote("A", "1001", CodeVote.Up);
        Assert.False(s.ApplyVoteCounts("A", "1001", "c2", CodeVote.Up, 9, 9));
        Assert.Equal(new CodeMeta(Moth, 4, 0, CodeVote.Up), s.MetaFor("A", "1001"));
    }

    [Fact] public void Counts_WithoutMetadataOrUnderAnOwnCode_AreIgnored()
    {
        Assert.False(Store().ApplyVoteCounts("B", "1001", "x", CodeVote.None, 1, 1));
        var s = Store(AnswerTable.Empty.Put(E("A", "1001", "mine")));
        Assert.False(s.ApplyVoteCounts("A", "1001", "c1", CodeVote.None, 1, 1));
        Assert.False(Store().ApplyVoteCounts("Z", "1001", "c1", CodeVote.None, 1, 1));
    }

    [Fact] public void Counts_NeverBelowZero()
    {
        var s = Store();
        Assert.True(s.ApplyVoteCounts("A", "1001", "c1", CodeVote.None, -4, -1));
        Assert.Equal(new CodeMeta(Moth, 0, 0, CodeVote.None), s.MetaFor("A", "1001"));
    }
}

// The profile id goes to the server as soon as the log names it (S2c ruling): one session check for an id the last check
// did not send.
public class ProfileCheckTests
{
    const string Id = "0f8fad5b-d9cb-469f-a165-70867728950e";
    const string Other = "7c9e6679-7425-40de-944b-e07fc1f90ae7";

    [Theory]
    [InlineData(null, null, false)]
    [InlineData(null, "not-an-id", false)]
    [InlineData(null, "00000000-0000-0000-0000-000000000000", false)]
    [InlineData(null, "0F8FAD5B-D9CB-469F-A165-70867728950E", false)]
    [InlineData(null, Id, true)]
    [InlineData(Id, Id, false)]
    [InlineData(Id, Other, true)]
    [InlineData(Id, null, false)]
    public void SendsProfile(string? sent, string? now, bool expected) => Assert.Equal(expected, OnlineFlow.SendsProfile(sent, now));

    // Review N2 (R3): the start's first check waits for the first log tick and runs there, carrying the id the log names;
    // after it, a tick checks only for an id the running or last check did not send, so a start makes one check, not two.
    [Theory]
    [InlineData(true, null, null, true)]
    [InlineData(true, null, Id, true)]
    [InlineData(true, Id, Id, true)]
    [InlineData(false, null, null, false)]
    [InlineData(false, null, Id, true)]
    [InlineData(false, Id, Id, false)]
    [InlineData(false, Id, Other, true)]
    [InlineData(false, Id, null, false)]
    public void ChecksOnTick(bool startDue, string? sent, string? now, bool expected) =>
        Assert.Equal(expected, OnlineFlow.ChecksOnTick(startDue, sent, now));

    [Fact]
    public void ChecksOnTick_StartThenSameId_OneCheck()
    {
        // Tick 1 runs the start check with the id (it becomes the sent value); tick 2 sees the same id: no second check.
        Assert.True(OnlineFlow.ChecksOnTick(startDue: true, sent: null, now: Id));
        Assert.False(OnlineFlow.ChecksOnTick(startDue: false, sent: OnlineJson.ProfileHeader(Id), now: Id));
    }

    [Fact]
    public void ChecksOnTick_LegacySession_OnlyTheStartCheck()
    {
        // A consent-1 session filters the id out (ProfileFor gives null): only the start's own check, never a profile one.
        var legacy = new SessionData("token", "device", new OnlineUser("1", "Kadrxy"), DateTime.UnixEpoch, SessionData.LegacyConsent);
        Assert.True(OnlineFlow.ChecksOnTick(true, null, OnlineFlow.ProfileFor(legacy, Id)));
        Assert.False(OnlineFlow.ChecksOnTick(false, null, OnlineFlow.ProfileFor(legacy, Id)));
    }
}
