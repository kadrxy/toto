using System.Text;

namespace TrialsOverlay.Core.Tests;

// Release 1.3.0 (spec B, D): the metadata of /api/codes (who added each code, the votes, the caller's vote), the
// contributors and the owner's card.
public class CommunityMetaJsonTests
{
    static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    static CommunityCodes? Parse(string json) => OnlineJson.Codes(200, Encoding.UTF8.GetBytes(json), Now);

    // One entry (PF_Trial #999) with the given fields after "code".
    static CommunityCodes One(string meta, string top = "") =>
        Parse("{\"version\":\"0123456789ab\",\"entries\":[{\"trial\":\"PF_Trial\",\"seed\":\"999999\",\"code\":\"A1\"" + meta + "}]" + top + "}")!;

    const string Card = "{\"name\":\"Kadrxy 620km/h\",\"icon\":38,\"prestige\":12,\"level\":45}";

    [Fact] public void Codes_FullShape()
    {
        var c = Parse("{\"version\":\"0123456789ab\",\"entries\":["
            + "{\"trial\":\"PF_Trial\",\"seed\":\"999999\",\"code\":\"A1\",\"by\":" + Card + ",\"up\":3,\"down\":0,\"mine\":\"up\"},"
            + "{\"trial\":\"RES_MT01\",\"seed\":\"978978\",\"code\":\"266\",\"up\":0,\"down\":2,\"mine\":\"down\"},"
            + "{\"trial\":\"TSR_MT01\",\"seed\":\"215215\",\"code\":\"C01 I14 L25\",\"up\":1,\"down\":1}],"
            + "\"contributors\":[{\"name\":\"Kadrxy 620km/h\",\"count\":41,\"icon\":38,\"prestige\":12,\"level\":45},{\"name\":\"Moth\",\"count\":2}],"
            + "\"owner\":" + Card + "}")!;
        Assert.Equal("0123456789ab", c.Version);
        Assert.Equal(3, c.Table.Count);
        var kadrxy = new PlayerCard("Kadrxy 620km/h", 38, 12, 45);
        Assert.Equal(new CodeMeta(kadrxy, 3, 0, CodeVote.Up), c.MetaFor("PF_Trial", "999999"));
        Assert.Equal(new CodeMeta(null, 0, 2, CodeVote.Down), c.MetaFor("res_mt01", "978978"));
        Assert.Equal(new CodeMeta(null, 1, 1, CodeVote.None), c.MetaFor("TSR_MT01", "215215"));
        Assert.Equal(new[] { new Contributor(kadrxy, 41), new Contributor(new PlayerCard("Moth", null, null, null), 2) }, c.Contributors);
    }

    [Fact] public void Codes_WithoutMetadata_ReadsAsNone()
    {
        var c = One("");
        Assert.Equal("A1", c.Table.Find("PF_Trial", "999999")!.Code);
        Assert.Null(c.MetaFor("PF_Trial", "999999"));
        Assert.Empty(c.Contributors);
    }

    [Theory]
    [InlineData(",\"down\":0")]
    [InlineData(",\"up\":1")]
    [InlineData(",\"up\":-1,\"down\":0")]
    [InlineData(",\"up\":1.5,\"down\":0")]
    [InlineData(",\"up\":\"1\",\"down\":0")]
    [InlineData(",\"up\":1,\"down\":null")]
    [InlineData(",\"up\":1,\"down\":2147483648")]
    [InlineData(",\"up\":1,\"down\":0,\"mine\":\"sideways\"")]
    [InlineData(",\"up\":1,\"down\":0,\"mine\":\"none\"")]
    [InlineData(",\"up\":1,\"down\":0,\"mine\":1")]
    [InlineData(",\"up\":1,\"down\":0,\"by\":\"Kadrxy\"")]
    [InlineData(",\"up\":1,\"down\":0,\"by\":[]")]
    [InlineData(",\"up\":1,\"down\":0,\"by\":7")]
    public void Codes_BadMetaField_DropsOnlyTheMeta(string meta)
    {
        var c = One(meta);
        Assert.Equal("A1", c.Table.Find("PF_Trial", "999999")!.Code);
        Assert.Null(c.MetaFor("PF_Trial", "999999"));
    }

    [Theory]
    [InlineData(",\"up\":0,\"down\":0,\"mine\":null,\"by\":null")]
    [InlineData(",\"up\":0,\"down\":0")]
    public void Codes_NullByAndMine_AreArchiveAndNoVote(string meta) =>
        Assert.Equal(new CodeMeta(null, 0, 0, CodeVote.None), One(meta).MetaFor("PF_Trial", "999999"));

    // Final review M1: an entry the caller contributed carries "own": true; absent or null is false, any other type drops
    // the entry's meta like the other fields.
    [Theory]
    [InlineData(",\"up\":1,\"down\":0,\"own\":true", true)]
    [InlineData(",\"up\":1,\"down\":0,\"own\":false", false)]
    [InlineData(",\"up\":1,\"down\":0,\"own\":null", false)]
    [InlineData(",\"up\":1,\"down\":0", false)]
    public void Codes_Own(string meta, bool own) =>
        Assert.Equal(new CodeMeta(null, 1, 0, CodeVote.None, own), One(meta).MetaFor("PF_Trial", "999999"));

    [Theory]
    [InlineData(",\"up\":1,\"down\":0,\"own\":\"yes\"")]
    [InlineData(",\"up\":1,\"down\":0,\"own\":1")]
    [InlineData(",\"up\":1,\"down\":0,\"own\":{}")]
    public void Codes_BadOwn_DropsOnlyTheMeta(string meta)
    {
        var c = One(meta);
        Assert.Equal("A1", c.Table.Find("PF_Trial", "999999")!.Code);
        Assert.Null(c.MetaFor("PF_Trial", "999999"));
    }

    [Fact] public void Codes_LargeCountsKept() =>
        Assert.Equal(new CodeMeta(null, int.MaxValue, 0, CodeVote.None), One(",\"up\":2147483647,\"down\":0").MetaFor("PF_Trial", "999999"));

    [Theory]
    [InlineData("{\"icon\":38}")]
    [InlineData("{\"name\":\"\"}")]
    [InlineData("{\"name\":\"   \"}")]
    [InlineData("{\"name\":\"\\u0007\\u0008\"}")]
    [InlineData("{\"name\":7}")]
    public void Codes_CardWithoutAName_IsSkippedButTheVotesStay(string by) =>
        Assert.Equal(new CodeMeta(null, 2, 1, CodeVote.None), One(",\"by\":" + by + ",\"up\":2,\"down\":1").MetaFor("PF_Trial", "999999"));

    [Fact] public void Codes_CardName_CleanedLikeTheUserName()
    {
        Assert.Equal("ab", One(",\"by\":{\"name\":\"  a\\u0007b \"},\"up\":0,\"down\":0").MetaFor("PF_Trial", "999999")!.By!.Name);
        var cut = One(",\"by\":{\"name\":\"" + new string('n', 300) + "\"},\"up\":0,\"down\":0").MetaFor("PF_Trial", "999999")!.By!.Name;
        Assert.Equal(OnlineJson.MaxCardName, cut.Length);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("999", 999)]
    [InlineData("1000", null)]
    [InlineData("-1", null)]
    [InlineData("1.5", null)]
    [InlineData("\"38\"", null)]
    [InlineData("null", null)]
    public void Codes_CardNumbers_ZeroTo999ElseAbsent(string value, int? expected)
    {
        var by = One(",\"by\":{\"name\":\"M\",\"icon\":" + value + ",\"prestige\":" + value + ",\"level\":" + value + "},\"up\":0,\"down\":0")
            .MetaFor("PF_Trial", "999999")!.By!;
        Assert.Equal(new PlayerCard("M", expected, expected, expected), by);
    }

    [Theory]
    [InlineData(",\"contributors\":{}")]
    [InlineData(",\"contributors\":\"x\"")]
    [InlineData(",\"contributors\":null")]
    [InlineData(",\"contributors\":[]")]
    public void Codes_BadContributors_GiveAnEmptyList(string top) => Assert.Empty(One("", top).Contributors);

    [Fact] public void Codes_Contributors_SkipBadItemsAndKeepTheOrder()
    {
        var c = One("", ",\"contributors\":["
            + "{\"name\":\"B\",\"count\":5},"
            + "{\"name\":\"\",\"count\":4},"
            + "{\"count\":4},"
            + "{\"name\":\"zero\",\"count\":0},"
            + "{\"name\":\"neg\",\"count\":-3},"
            + "{\"name\":\"frac\",\"count\":1.5},"
            + "{\"name\":\"none\"},"
            + "\"C\","
            + "{\"name\":\"A\",\"count\":1,\"icon\":1000,\"level\":7}]");
        Assert.Equal(new[] { new Contributor(new PlayerCard("B", null, null, null), 5), new Contributor(new PlayerCard("A", null, null, 7), 1) },
            c.Contributors);
    }

    [Fact] public void Codes_Contributors_AtMost500()
    {
        var items = string.Join(",", Enumerable.Range(1, 520).Select(i => "{\"name\":\"p" + i + "\",\"count\":" + (1000 - i) + "}"));
        var c = One("", ",\"contributors\":[" + items + "]");
        Assert.Equal(OnlineJson.MaxContributors, c.Contributors.Count);
        Assert.Equal(500, OnlineJson.MaxContributors);
        Assert.Equal("p1", c.Contributors[0].Player.Name);
        Assert.Equal("p500", c.Contributors[^1].Player.Name);
    }

    [Fact] public void Codes_InvalidEntry_LeavesNoMeta()
    {
        var c = Parse("{\"version\":\"v1\",\"entries\":[{\"trial\":\"bad trial\",\"seed\":\"1\",\"code\":\"1\",\"up\":1,\"down\":1}]}")!;
        Assert.Equal(0, c.Table.Count);
        Assert.Null(c.MetaFor("bad trial", "1"));
    }

    [Fact] public void Codes_DuplicateKey_LastEntryWinsWithItsMeta()
    {
        var c = Parse("{\"version\":\"v1\",\"entries\":["
            + "{\"trial\":\"PF_Trial\",\"seed\":\"999999\",\"code\":\"A1\",\"up\":5,\"down\":5},"
            + "{\"trial\":\"pf_trial\",\"seed\":\"999999\",\"code\":\"B2\"}]}")!;
        Assert.Equal("B2", c.Table.Find("PF_Trial", "999999")!.Code);
        Assert.Null(c.MetaFor("PF_Trial", "999999"));
    }
}

public class CommunityCodesTests
{
    static readonly DateTimeOffset T = new(2026, 12, 7, 5, 0, 0, TimeSpan.Zero);
    static AnswerEntry E(string trial, string seed, string code) => new(trial, seed, code, null, T);

    [Fact] public void Create_BuildsTheTableAndTheMetaPerKey()
    {
        var meta = new CodeMeta(null, 1, 0, CodeVote.None);
        var c = CommunityCodes.Create("v", new (AnswerEntry, CodeMeta?)[] { (E("A", "1001", "x"), meta), (E("B", "2002", "y"), null) },
            new[] { new Contributor(new PlayerCard("P", 1, 0, 3), 2) });
        Assert.Equal(2, c.Table.Count);
        Assert.Equal(meta, c.MetaFor("a", "1001"));
        Assert.Null(c.MetaFor("B", "2002"));
        Assert.Single(c.Contributors);
    }

    [Fact] public void Plain_HasNoMetadata()
    {
        var c = new CommunityCodes("v", AnswerTable.Empty.Put(E("A", "1001", "x")));
        Assert.Null(c.MetaFor("A", "1001"));
        Assert.Empty(c.Contributors);
        Assert.Equal(0, CommunityCodes.Empty.Table.Count);
        Assert.Equal("", CommunityCodes.Empty.Version);
    }

    [Fact] public void WithMeta_OnlyForAKeyTheTableHolds()
    {
        var c = new CommunityCodes("v", AnswerTable.Empty.Put(E("A", "1001", "x")));
        var meta = new CodeMeta(null, 0, 1, CodeVote.Down);
        var changed = c.WithMeta("a", "1001", meta);
        Assert.Equal(meta, changed.MetaFor("A", "1001"));
        Assert.Null(c.MetaFor("A", "1001"));
        Assert.Same(changed.Table, c.Table);
        Assert.Same(c, c.WithMeta("Z", "1001", meta));
    }
}

// community.bin keeps the metadata and the contributors (release 1.3.0; the owner card is gone); a 1.2.0 cache reads as no metadata.
public class CommunityFileMetaTests
{
    static readonly DateTimeOffset T = new(2026, 12, 7, 5, 0, 0, TimeSpan.Zero);
    static AnswerEntry E(string trial, string seed, string code) => new(trial, seed, code, null, T);

    static readonly PlayerCard Kadrxy = new("Kadrxy 620km/h", 38, 12, 45);

    [Fact] public void RoundTrip_KeepsTheMetadata()
    {
        var c = CommunityCodes.Create("abc123", new (AnswerEntry, CodeMeta?)[]
            {
                (E("PF_Trial", "999999", "A1"), new CodeMeta(Kadrxy, 3, 0, CodeVote.Up)),
                (E("RES_MT01", "978978", "266"), new CodeMeta(null, 0, 2, CodeVote.Down)),
                (E("TSR_MT01", "215215", "C01 I14 L25"), new CodeMeta(new PlayerCard("Moth", null, 0, null), 1, 1, CodeVote.None)),
                (E("SR_Trial", "396396", "Taç 1, Kupa 5"), null),
            },
            new[] { new Contributor(Kadrxy, 41), new Contributor(new PlayerCard("Moth", null, null, 3), 1) });
        var back = CommunityFile.Parse(CommunityFile.Serialize(c), T)!;
        Assert.Equal("abc123", back.Version);
        Assert.Equal(4, back.Table.Count);
        foreach (var e in c.Table.Entries)
        {
            Assert.Equal(e, back.Table.Find(e.Trial, e.Seed));
            Assert.Equal(c.MetaFor(e.Trial, e.Seed), back.MetaFor(e.Trial, e.Seed));
        }
        Assert.Null(back.MetaFor("SR_Trial", "396396"));
        Assert.Equal(c.Contributors, back.Contributors);
    }

    [Fact] public void RoundTrip_KeepsOwn()
    {
        var c = CommunityCodes.Create("v", new (AnswerEntry, CodeMeta?)[]
        {
            (E("A", "1001", "x"), new CodeMeta(Kadrxy, 2, 0, CodeVote.None, Own: true)),
            (E("A", "2002", "y"), new CodeMeta(Kadrxy, 1, 0, CodeVote.Up)),
        });
        var text = Encoding.UTF8.GetString(CommunityFile.Serialize(c));
        Assert.Equal(1, text.Split("\"own\"").Length - 1);
        Assert.Contains("\"own\":true", text);
        var back = CommunityFile.Parse(Encoding.UTF8.GetBytes(text), T)!;
        Assert.True(back.MetaFor("A", "1001")!.Own);
        Assert.False(back.MetaFor("A", "2002")!.Own);
    }

    [Fact] public void RoundTrip_NoMetadataNoContributors()
    {
        var back = CommunityFile.Parse(CommunityFile.Serialize(new CommunityCodes("v", AnswerTable.Empty.Put(E("A", "1001", "x")))), T)!;
        Assert.Null(back.MetaFor("A", "1001"));
        Assert.Empty(back.Contributors);
    }

    [Fact] public void Serialize_WritesTheWireShape()
    {
        var c = CommunityCodes.Create("v", new (AnswerEntry, CodeMeta?)[]
        {
            (E("A", "1001", "x"), new CodeMeta(new PlayerCard("P", 7, null, 9), 2, 1, CodeVote.None)),
        }, new[] { new Contributor(new PlayerCard("P", 7, null, 9), 1) });
        Assert.Equal("{\"format\":\"trials-overlay-community\",\"version\":2,\"codesVersion\":\"v\",\"entries\":[{\"trial\":\"A\",\"seed\":\"1001\","
            + "\"code\":\"x\",\"difficulty\":null,\"savedAt\":\"2026-12-07T05:00:00Z\",\"by\":{\"name\":\"P\",\"icon\":7,\"level\":9},\"up\":2,\"down\":1}],"
            + "\"contributors\":[{\"name\":\"P\",\"icon\":7,\"level\":9,\"count\":1}]}",
            Encoding.UTF8.GetString(CommunityFile.Serialize(c)));
    }

    // Exactly what 1.2.0 wrote: no by, up, down, mine, contributors or owner. Its codes version came from a 1.3.0 server
    // that a 1.2.0 app could not read the metadata of, so it reads as unknown: the first session check fetches (final
    // review I1).
    [Fact] public void OldCache_ReadsAsNoMetadata_AndNoVersion()
    {
        var old = "{\"format\":\"trials-overlay-community\",\"version\":1,\"codesVersion\":\"abc123\",\"entries\":["
            + "{\"trial\":\"PF_Trial\",\"seed\":\"8008\",\"code\":\"4601\",\"difficulty\":\"Hard\",\"savedAt\":\"2026-12-07T05:00:00Z\"}]}";
        var back = CommunityFile.Parse(Encoding.UTF8.GetBytes(old), T)!;
        Assert.Null(back.Version);
        Assert.Equal("4601", back.Table.Find("PF_Trial", "8008")!.Code);
        Assert.Null(back.MetaFor("PF_Trial", "8008"));
        Assert.Empty(back.Contributors);
        Assert.True(OnlineFlow.NeedsCodes(back.Version, "abc123"));
    }

    // A format-1 file with metadata (a 1.3.0 build before format 2) keeps its codes, contributors and owner, not its version.
    [Fact] public void Format1_WithMetadata_KeepsItButNotTheVersion()
    {
        var c = CommunityCodes.Create("abc123", new (AnswerEntry, CodeMeta?)[] { (E("A", "1001", "x"), new CodeMeta(Kadrxy, 2, 1, CodeVote.Up)) },
            new[] { new Contributor(Kadrxy, 3) });
        var v1 = Encoding.UTF8.GetString(CommunityFile.Serialize(c)).Replace("\"version\":2", "\"version\":1");
        var back = CommunityFile.Parse(Encoding.UTF8.GetBytes(v1), T)!;
        Assert.Null(back.Version);
        Assert.Equal(c.MetaFor("A", "1001"), back.MetaFor("A", "1001"));
        Assert.Equal(c.Contributors, back.Contributors);
    }

    // An older file (1.3.0 to 2.1.0) holds the owner's card: it loads, the card is dropped, and a written file has no "owner".
    [Fact] public void CommunityFile_ReadsAnOlderFileWithAnOwnerCard()
    {
        var c = CommunityCodes.Create("abc123", new (AnswerEntry, CodeMeta?)[] { (E("A", "1001", "x"), new CodeMeta(Kadrxy, 2, 1, CodeVote.Up)) },
            new[] { new Contributor(Kadrxy, 3) });
        var written = Encoding.UTF8.GetString(CommunityFile.Serialize(c));
        Assert.DoesNotContain("owner", written);
        var older = written[..^1] + ",\"owner\":{\"name\":\"Kadrxy 620km/h\",\"icon\":38,\"prestige\":12,\"level\":45}}";
        var back = CommunityFile.Parse(Encoding.UTF8.GetBytes(older), T)!;
        Assert.Equal("abc123", back.Version);
        Assert.Equal(c.MetaFor("A", "1001"), back.MetaFor("A", "1001"));
        Assert.Equal(c.Contributors, back.Contributors);
        Assert.Equal(written, Encoding.UTF8.GetString(CommunityFile.Serialize(back)));
    }

    [Fact] public void Format2_RoundTripsTheVersion()
    {
        var bytes = CommunityFile.Serialize(new CommunityCodes("0123abcd", AnswerTable.Empty.Put(E("A", "1001", "x"))));
        Assert.Contains("\"version\":2", Encoding.UTF8.GetString(bytes));
        Assert.Equal("0123abcd", CommunityFile.Parse(bytes, T)!.Version);
    }

    // A cache whose version is unknown (read from format 1) keeps its codes when written again, still with no version.
    [Fact] public void Format2_UnknownVersion_RoundTripsAsUnknown()
    {
        var back = CommunityFile.Parse(CommunityFile.Serialize(new CommunityCodes(null, AnswerTable.Empty.Put(E("A", "1001", "x")))), T)!;
        Assert.Null(back.Version);
        Assert.Equal("x", back.Table.Find("A", "1001")!.Code);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void EmptyVersion_IsNoCache(int format) => Assert.Null(CommunityFile.Parse(Encoding.UTF8.GetBytes(
        "{\"format\":\"trials-overlay-community\",\"version\":" + format + ",\"codesVersion\":\"\",\"entries\":[]}"), T));

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(99)]
    public void UnknownFormat_IsNoCache(int format) => Assert.Null(CommunityFile.Parse(Encoding.UTF8.GetBytes(
        "{\"format\":\"trials-overlay-community\",\"version\":" + format + ",\"codesVersion\":\"a\",\"entries\":[]}"), T));
}

// The store's view of the metadata (spec B): only for a code it shows from the community, and the optimistic vote.
public class AnswerStoreMetaTests
{
    static readonly DateTimeOffset T = new(2026, 12, 7, 5, 0, 0, TimeSpan.Zero);
    static AnswerEntry E(string trial, string seed, string code) => new(trial, seed, code, null, T);

    static readonly PlayerCard Kadrxy = new("Kadrxy 620km/h", 38, 12, 45);
    static readonly CodeMeta Added = new(Kadrxy, 3, 0, CodeVote.None);
    static readonly CodeMeta Archive = new(null, 1, 2, CodeVote.Down);
    static readonly Contributor[] People = { new(Kadrxy, 41) };

    static CommunityCodes Codes() => CommunityCodes.Create("v1", new (AnswerEntry, CodeMeta?)[]
    {
        (E("A", "1001", "c1"), Added),
        (E("A", "2002", "c2"), Archive),
        (E("B", "1001", "x"), null),
    }, People);

    static AnswerStore Store(AnswerTable? own = null) => new(own ?? AnswerTable.Empty, _ => null);

    [Fact] public void New_HasNoContributors()
    {
        var s = Store();
        Assert.Empty(s.Contributors);
        Assert.Null(s.MetaFor("A", "1001"));
    }

    [Fact] public void SetCommunity_KeepsTheMetadataAndRaisesBothEvents()
    {
        var s = Store();
        int changed = 0, community = 0;
        s.Changed += () => changed++;
        s.CommunityChanged += () => community++;
        s.SetCommunity(Codes());
        Assert.Equal((1, 1), (changed, community));
        Assert.Equal(3, s.Community.Count);
        Assert.Equal(People, s.Contributors);
        Assert.Equal(Added, s.MetaFor("a", "1001"));
        Assert.Equal(Archive, s.MetaFor("A", "2002"));
        Assert.Null(s.MetaFor("B", "1001"));
        Assert.Null(s.MetaFor("C", "1001"));
    }

    [Fact] public void SetCommunity_TableOnly_ClearsTheMetadata()
    {
        var s = Store();
        s.SetCommunity(Codes());
        var community = 0;
        s.CommunityChanged += () => community++;
        s.SetCommunity(AnswerTable.Empty.Put(E("A", "1001", "c1")));
        Assert.Equal(1, community);
        Assert.Null(s.MetaFor("A", "1001"));
        Assert.Empty(s.Contributors);
    }

    [Fact] public void MetaFor_OwnCodeThatDiffers_IsNull()
    {
        var s = Store(AnswerTable.Empty.Put(E("A", "1001", "mine")));
        s.SetCommunity(Codes());
        Assert.Equal("mine", s.Table.Find("A", "1001")!.Code);
        Assert.False(s.ShowsCommunity("A", "1001"));
        Assert.Null(s.MetaFor("A", "1001"));
    }

    [Fact] public void MetaFor_OwnCodeEqualToTheCommunityOne_IsTheCommunityMeta()
    {
        var s = Store();
        s.SetCommunity(Codes());
        Assert.Null(s.Put(E("A", "1001", "C1")));
        Assert.NotNull(s.Own.Find("A", "1001"));
        Assert.True(s.ShowsCommunity("A", "1001"));
        Assert.Equal(Added, s.MetaFor("A", "1001"));
    }

    [Fact] public void ShowsCommunity_OnlyForACommunityKey()
    {
        var s = Store(AnswerTable.Empty.Put(E("C", "3003", "own")));
        s.SetCommunity(Codes());
        Assert.True(s.ShowsCommunity("B", "1001"));
        Assert.False(s.ShowsCommunity("C", "3003"));
        Assert.False(s.ShowsCommunity("D", "4004"));
    }

    // Up 3 / down 0 from the others; the caller's own vote is counted in.
    [Theory]
    [InlineData(3, 0, CodeVote.None, CodeVote.Up, 4, 0, CodeVote.Up)]
    [InlineData(3, 0, CodeVote.None, CodeVote.Down, 3, 1, CodeVote.Down)]
    [InlineData(4, 0, CodeVote.Up, CodeVote.Up, 3, 0, CodeVote.None)]
    [InlineData(4, 0, CodeVote.Up, CodeVote.Down, 3, 1, CodeVote.Down)]
    [InlineData(4, 0, CodeVote.Up, CodeVote.None, 3, 0, CodeVote.None)]
    [InlineData(3, 1, CodeVote.Down, CodeVote.Down, 3, 0, CodeVote.None)]
    [InlineData(3, 1, CodeVote.Down, CodeVote.Up, 4, 0, CodeVote.Up)]
    public void ApplyVote_AdjustsTheCountsAtOnce(int up, int down, CodeVote mine, CodeVote pressed, int upAfter, int downAfter, CodeVote sent)
    {
        var s = Store();
        s.SetCommunity(CommunityCodes.Create("v", new (AnswerEntry, CodeMeta?)[] { (E("A", "1001", "c1"), new CodeMeta(null, up, down, mine)) }));
        var table = s.Table;
        int changed = 0, community = 0;
        s.Changed += () => changed++;
        s.CommunityChanged += () => community++;
        Assert.Equal(sent, s.ApplyVote("A", "1001", pressed));
        Assert.Equal(new CodeMeta(null, upAfter, downAfter, sent), s.MetaFor("A", "1001"));
        Assert.Equal((0, 1), (changed, community));
        Assert.Same(table, s.Table);
    }

    [Fact] public void ApplyVote_PressingNoneWithoutAVote_DoesNothing()
    {
        var s = Store();
        s.SetCommunity(Codes());
        var community = 0;
        s.CommunityChanged += () => community++;
        Assert.Null(s.ApplyVote("A", "1001", CodeVote.None));
        Assert.Equal(0, community);
        Assert.Equal(Added, s.MetaFor("A", "1001"));
    }

    [Fact] public void ApplyVote_CountsNeverGoBelowZero()
    {
        var s = Store();
        s.SetCommunity(CommunityCodes.Create("v", new (AnswerEntry, CodeMeta?)[] { (E("A", "1001", "c1"), new CodeMeta(null, 0, 0, CodeVote.Up)) }));
        Assert.Equal(CodeVote.Down, s.ApplyVote("A", "1001", CodeVote.Down));
        Assert.Equal(new CodeMeta(null, 0, 1, CodeVote.Down), s.MetaFor("A", "1001"));
    }

    [Fact] public void ApplyVote_KeepsWhoAddedIt()
    {
        var s = Store();
        s.SetCommunity(Codes());
        Assert.Equal(CodeVote.Up, s.ApplyVote("A", "1001", CodeVote.Up));
        Assert.Equal(new CodeMeta(Kadrxy, 4, 0, CodeVote.Up), s.MetaFor("A", "1001"));
    }

    [Fact] public void ApplyVote_NotACommunityCodeWithMeta_DoesNothing()
    {
        var s = Store(AnswerTable.Empty.Put(E("A", "1001", "mine")));
        s.SetCommunity(Codes());
        var community = 0;
        s.CommunityChanged += () => community++;
        Assert.Null(s.ApplyVote("A", "1001", CodeVote.Up));
        Assert.Null(s.ApplyVote("B", "1001", CodeVote.Up));
        Assert.Null(s.ApplyVote("Z", "1001", CodeVote.Up));
        Assert.Equal(0, community);
    }

    [Fact] public void ApplyVote_TheNextSyncReplacesIt()
    {
        var s = Store();
        s.SetCommunity(Codes());
        s.ApplyVote("A", "1001", CodeVote.Down);
        s.SetCommunity(Codes());
        Assert.Equal(Added, s.MetaFor("A", "1001"));
    }
}
