using System.Globalization;
using System.Text;
using System.Text.Json;

namespace TrialsOverlay.Core.Tests;

public class AnswerTests
{
    static AnswerEntry E(string trial, string seed, string code, int minute) =>
        new(trial, seed, code, "Easy", new DateTimeOffset(2026, 12, 6, 14, minute, 0, TimeSpan.FromHours(3)));

    const string ValidEntry = "{\"trial\":\"RES_MT01\",\"seed\":\"978978\",\"code\":\"266\",\"difficulty\":null,\"savedAt\":\"2026-12-06T14:00:00+03:00\"}";

    static byte[] FileOf(params string[] entries) =>
        Encoding.UTF8.GetBytes("{\"format\":\"trials-overlay-answers\",\"version\":1,\"entries\":[" + string.Join(",", entries) + "]}");

    static string EntryJson(string trial, string seed, string code, string savedAt) =>
        "{\"trial\":\"" + trial + "\",\"seed\":\"" + seed + "\",\"code\":\"" + code + "\",\"difficulty\":null,\"savedAt\":\"" + savedAt + "\"}";

    [Fact] public void Table_PutFind() { var t = AnswerTable.Empty.Put(E("RES_MT01", "978978", "266", 1)); Assert.Equal("266", t.Find("res_mt01", "978978")!.Code); }
    [Fact] public void Table_Find_UnderTurkishCulture()
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            var t = AnswerTable.Empty.Put(E("RES_MT01", "978978", "266", 1));
            Assert.Equal("266", t.Find("res_mt01", "978978")!.Code);
        }
        finally { CultureInfo.CurrentCulture = old; }
    }
    [Fact] public void Table_Put_ReplacesSameKey() { var t = AnswerTable.Empty.Put(E("RES_MT01", "978978", "266", 1)).Put(E("RES_MT01", "978978", "123", 2)); Assert.Equal(1, t.Count); Assert.Equal("123", t.Find("RES_MT01", "978978")!.Code); }
    [Fact] public void Table_Entries_NewestFirst() { var t = AnswerTable.Empty.Put(E("A_MT01", "1001", "1", 1)).Put(E("B_MT01", "2002", "2", 5)); Assert.Equal("B_MT01", t.Entries[0].Trial); }
    [Fact] public void Table_Remove() => Assert.Equal(0, AnswerTable.Empty.Put(E("RES_MT01", "978978", "266", 1)).Remove("RES_MT01", "978978").Count);
    [Fact] public void Table_Merge_KeepsExisting()
    {
        var t = AnswerTable.Empty.Put(E("RES_MT01", "978978", "266", 1));
        var (m, added, same, differing) = t.Merge(new[] { E("RES_MT01", "978978", "999", 9), E("TSR_MT01", "35035", "C01 I14 L25", 9) });
        Assert.Equal((2, 1, 0, 1), (m.Count, added, same, differing)); Assert.Equal("266", m.Find("RES_MT01", "978978")!.Code);
    }
    [Fact] public void File_RoundTrip()
    {
        var t = AnswerTable.Empty.Put(E("RES_MT01", "978978", "266", 1)).Put(E("SMC_MT01", "35035", "Taç 1, Kupa 5", 2) with { Difficulty = null });
        var r = AnswerFile.Parse(AnswerFile.Serialize(t));
        Assert.Equal(0, r.Invalid); Assert.Equal(t.Entries, r.Table!.Entries);
    }
    [Fact] public void File_CodeOf400Accepted_401Counted()
    {
        var t = AnswerTable.Empty.Put(E("TF_Trial", "1001", new string('x', 400), 1));
        var json = System.Text.Encoding.UTF8.GetString(AnswerFile.Serialize(t));
        var r = AnswerFile.Parse(System.Text.Encoding.UTF8.GetBytes(json.Replace("]", ",{\"trial\":\"TF_Trial\",\"seed\":\"2002\",\"code\":\"" + new string('x', 401) + "\"}]")));
        Assert.Single(r.Table!.Entries); Assert.Equal(1, r.Invalid);
    }
    [Fact] public void File_FullTruthCodeAccepted()
    {
        const string full = "4|IllusionCube.sharing.4 Library.water.7 RabbitBedroom.book.2 QueenThrone.apple.9|Showroom.brushteeth.3 KitchenStorage.water.6 UpsideChurch.sharing.5 ChildDorm.book.1|WallOfEyes.dumbbells.8 CarrotStorage.sleep.2 SpaceStation.washhands.7 Storm.cleaning.4";
        var r = AnswerFile.Parse(AnswerFile.Serialize(AnswerTable.Empty.Put(E("FPI_MT02", "1001", full, 1))));
        Assert.Equal(0, r.Invalid); Assert.Equal(full, r.Table!.Entries[0].Code);
    }
    [Fact] public void File_Serialize_Shape()
    {
        using var doc = JsonDocument.Parse(AnswerFile.Serialize(AnswerTable.Empty.Put(E("RES_MT01", "978978", "266", 1))));
        Assert.Equal("trials-overlay-answers", doc.RootElement.GetProperty("format").GetString());
        Assert.Equal(1, doc.RootElement.GetProperty("version").GetInt32());
        var e = doc.RootElement.GetProperty("entries")[0];
        Assert.Equal("2026-12-06T11:01:00Z", e.GetProperty("savedAt").GetString());
        Assert.Equal("Easy", e.GetProperty("difficulty").GetString());
    }
    [Theory]
    [InlineData("{\"format\":\"other\",\"version\":1,\"entries\":[]}")]
    [InlineData("{\"format\":\"trials-overlay-answers\",\"version\":2,\"entries\":[]}")]
    [InlineData("{\"format\":\"trials-overlay-answers\",\"version\":1,\"entries\":{}}")]
    [InlineData("[1,2]")] [InlineData("{not json")] [InlineData("")]
    public void File_Parse_RejectsBadFiles(string json) => Assert.Null(AnswerFile.Parse(Encoding.UTF8.GetBytes(json)).Table);
    [Fact] public void File_Parse_RejectsOversize() => Assert.Null(AnswerFile.Parse(new byte[AnswerFile.MaxBytes + 1]).Table);
    [Fact] public void File_Parse_RejectsDeepNesting() =>
        Assert.Null(AnswerFile.Parse(Encoding.UTF8.GetBytes("{\"format\":\"trials-overlay-answers\",\"version\":1,\"entries\":[" + new string('[', 64) + new string(']', 64) + "]}")).Table);
    [Fact] public void File_Parse_RejectsTooManyEntries()
    {
        // 100 001 spec-sized entries (~105 bytes) would exceed MaxBytes first, so use compact items to reach the count limit itself.
        var items = string.Join(",", Enumerable.Repeat("{}", AnswerFile.MaxEntries + 1));
        var bytes = Encoding.UTF8.GetBytes("{\"format\":\"trials-overlay-answers\",\"version\":1,\"entries\":[" + items + "]}");
        Assert.True(bytes.Length < AnswerFile.MaxBytes);
        Assert.Null(AnswerFile.Parse(bytes).Table);
    }
    [Fact] public void File_Parse_AcceptsExactlyMaxEntries()
    {
        var items = string.Join(",", Enumerable.Repeat("{}", AnswerFile.MaxEntries));
        var r = AnswerFile.Parse(Encoding.UTF8.GetBytes("{\"format\":\"trials-overlay-answers\",\"version\":1,\"entries\":[" + items + "]}"));
        Assert.NotNull(r.Table); Assert.Equal(AnswerFile.MaxEntries, r.Invalid);
    }
    [Fact] public void File_Parse_SkipsInvalidEntriesAndCounts()
    {
        var r = AnswerFile.Parse(FileOf(
            ValidEntry,
            EntryJson("RES MT01", "978978", "266", "2026-12-06T14:00:00+03:00"),
            EntryJson("RES_MT01", "12a", "266", "2026-12-06T14:00:00+03:00"),
            EntryJson("RES_MT01", "978978", "", "2026-12-06T14:00:00+03:00"),
            EntryJson("RES_MT01", "978978", new string('x', 401), "2026-12-06T14:00:00+03:00"),
            EntryJson("RES_MT01", "978978", "266", "yesterday")));
        Assert.Equal(4, r.Invalid); Assert.Equal(1, r.Table!.Count);
    }
    [Fact] public void File_Parse_DuplicateKeys_LastWins()
    {
        var r = AnswerFile.Parse(FileOf(
            EntryJson("RES_MT01", "978978", "111", "2026-12-06T14:00:00+03:00"),
            EntryJson("RES_MT01", "978978", "222", "2026-12-06T14:05:00+03:00")));
        Assert.Equal("222", r.Table!.Find("RES_MT01", "978978")!.Code);
    }
    [Fact] public void File_Parse_BadDifficultyType_IsInvalid()
    {
        var r = AnswerFile.Parse(FileOf("{\"trial\":\"RES_MT01\",\"seed\":\"1\",\"code\":\"1\",\"difficulty\":5,\"savedAt\":\"2026-12-06T14:00:00+03:00\"}"));
        Assert.Equal(1, r.Invalid); Assert.Equal(0, r.Table!.Count);
    }
    [Fact] public void File_Parse_LargeValidFile_CompletesQuickly()
    {
        // Indented entries are ~160 bytes, so 22 000 (22 trials x 1000 seeds) is the most that stays under MaxBytes with margin.
        var table = AnswerTable.Empty;
        var count = 0;
        for (var trial = 0; trial < 22; trial++)
            for (var n = 0; n < 1000; n++)
                table = table.Put(new AnswerEntry("T_" + trial, (n * 1001).ToString(CultureInfo.InvariantCulture), "1", null,
                    new DateTimeOffset(2026, 12, 6, 14, 0, 0, TimeSpan.Zero).AddSeconds(count++)));
        var bytes = AnswerFile.Serialize(table);
        Assert.True(bytes.Length < AnswerFile.MaxBytes, "serialized size " + bytes.Length);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var r = AnswerFile.Parse(bytes);
        sw.Stop();
        Assert.Equal(0, r.Invalid); Assert.Equal(count, r.Table!.Count);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5), "parse took " + sw.Elapsed);
    }
    [Fact] public void Store_Put_SavesAndUpdates() { AnswerTable? saved = null; var s = new AnswerStore(AnswerTable.Empty, t => { saved = t; return null; }); Assert.Null(s.Put(E("RES_MT01", "978978", "266", 1))); Assert.Equal(1, s.Table.Count); Assert.Same(saved, s.Table); }
    [Fact] public void Store_SaveFails_KeepsOldTable() { var s = new AnswerStore(AnswerTable.Empty, _ => "disk dolu"); Assert.Equal("disk dolu", s.Put(E("RES_MT01", "978978", "266", 1))); Assert.Equal(0, s.Table.Count); }
    [Fact] public void Store_Clear() { var s = new AnswerStore(AnswerTable.Empty.Put(E("RES_MT01", "978978", "266", 1)), _ => null); Assert.Null(s.Clear()); Assert.Equal(0, s.Table.Count); }
    [Fact] public void Store_Merge_NothingAdded_DoesNotSave() { var calls = 0; var s = new AnswerStore(AnswerTable.Empty, _ => { calls++; return null; }); Assert.Equal(((string?)null, 0, 0, 0), s.Merge(Array.Empty<AnswerEntry>())); Assert.Equal(0, calls); }
    static byte[] WithBytes(string before, byte[] raw, string after) =>
        Encoding.UTF8.GetBytes(before).Concat(raw).Concat(Encoding.UTF8.GetBytes(after)).ToArray();
    [Theory]
    [InlineData(0xFF)] [InlineData(0xC4)]
    public void File_Parse_InvalidUtf8InCode_RejectedWithoutThrowing(int bad)
    {
        var bytes = WithBytes("{\"format\":\"trials-overlay-answers\",\"version\":1,\"entries\":[{\"trial\":\"RES_MT01\",\"seed\":\"1\",\"code\":\"a", new[] { (byte)bad },
            "b\",\"savedAt\":\"2026-12-06T14:00:00+03:00\"}]}");
        Assert.Null(AnswerFile.Parse(bytes).Table);
    }
    [Theory]
    [InlineData(0xFF)] [InlineData(0xC4)]
    public void File_Parse_InvalidUtf8InFormat_RejectedWithoutThrowing(int bad)
    {
        var bytes = WithBytes("{\"format\":\"trials-overlay-answers", new[] { (byte)bad }, "\",\"version\":1,\"entries\":[]}");
        Assert.Null(AnswerFile.Parse(bytes).Table);
    }
    [Fact] public void File_Parse_AcceptsUtf8Bom()
    {
        var plain = AnswerFile.Serialize(AnswerTable.Empty.Put(E("RES_MT01", "978978", "266", 1)));
        var bom = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(plain).ToArray();
        var r = AnswerFile.Parse(bom);
        Assert.Equal(AnswerFile.Parse(plain).Table!.Entries, r.Table!.Entries);
    }
    [Fact] public void File_Parse_MissingDifficulty_LoadsAsNull()
    {
        var r = AnswerFile.Parse(FileOf("{\"trial\":\"RES_MT01\",\"seed\":\"1\",\"code\":\"1\",\"savedAt\":\"2026-12-06T14:00:00+03:00\"}"));
        Assert.Equal(0, r.Invalid); Assert.Null(r.Table!.Find("RES_MT01", "1")!.Difficulty);
    }
    [Fact] public void Store_Merge_SaveFails_KeepsOldTableAndReturnsError()
    {
        var s = new AnswerStore(AnswerTable.Empty, _ => "disk dolu");
        var (error, added, same, differing) = s.Merge(new[] { E("RES_MT01", "978978", "266", 1) });
        Assert.Equal("disk dolu", error); Assert.Equal(0, added); Assert.Equal(0, same); Assert.Equal(0, differing); Assert.Equal(0, s.Table.Count);
    }

    static readonly DateTimeOffset Now = new(2026, 12, 6, 20, 0, 0, TimeSpan.FromHours(3));

    static byte[] FileWithSavedAt(string savedAtMember) =>
        Encoding.UTF8.GetBytes("{\"format\":\"trials-overlay-answers\",\"version\":1,\"entries\":[{\"trial\":\"RES_MT01\",\"seed\":\"1\",\"code\":\"1\"" + savedAtMember + "}]}");

    [Fact] public void Parse_SavedAtMissing_GetsImportTime()
    {
        var r = AnswerFile.Parse(FileWithSavedAt(""), Now);
        Assert.Equal(0, r.Invalid); Assert.Equal(Now, r.Table!.Find("RES_MT01", "1")!.SavedAt);
    }
    [Theory]
    [InlineData("5")] [InlineData("null")] [InlineData("\"yesterday\"")] [InlineData("\"2026-13-40T99:00:00Z\"")]
    public void Parse_SavedAtUnreadable_GetsImportTime(string value)
    {
        var r = AnswerFile.Parse(FileWithSavedAt(",\"savedAt\":" + value), Now);
        Assert.Equal(0, r.Invalid); Assert.Equal(Now, r.Table!.Find("RES_MT01", "1")!.SavedAt);
    }
    [Fact] public void Parse_TrailingCommasAndComments()
    {
        var json = "// line\n{\"format\":\"trials-overlay-answers\", /* block */ \"version\":1,\n\"entries\":[{\"trial\":\"RES_MT01\",\"seed\":\"1\",\"code\":\"1\",},],}";
        var r = AnswerFile.Parse(Encoding.UTF8.GetBytes(json), Now);
        Assert.Equal(0, r.Invalid); Assert.Equal(1, r.Table!.Count);
    }
    [Fact] public void Serialize_SavedAtIsUtcWithoutPlus()
    {
        var bytes = AnswerFile.Serialize(AnswerTable.Empty.Put(E("RES_MT01", "978978", "266", 1)));
        var text = Encoding.UTF8.GetString(bytes);
        Assert.DoesNotContain("+", text); Assert.DoesNotContain("\\u002B", text, StringComparison.OrdinalIgnoreCase);
        using var doc = JsonDocument.Parse(bytes);
        var savedAt = doc.RootElement.GetProperty("entries")[0].GetProperty("savedAt").GetString()!;
        Assert.Matches(@"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$", savedAt);
        Assert.Equal("2026-12-06T11:01:00Z", savedAt);
    }
    [Fact] public void Export_RoundTrip_SameLocalTime()
    {
        var original = E("RES_MT01", "978978", "266", 1);
        var parsed = AnswerFile.Parse(AnswerFile.Serialize(AnswerTable.Empty.Put(original))).Table!.Entries[0].SavedAt;
        Assert.Equal(original.SavedAt.UtcDateTime, parsed.UtcDateTime);
        Assert.Equal(TimeZoneInfo.Local.GetUtcOffset(parsed.UtcDateTime), parsed.Offset);
        Assert.Equal(WindowText.EntryDate(original.SavedAt.ToLocalTime()), WindowText.EntryDate(parsed));
    }
    [Fact] public void Merge_NewKey_Added()
    {
        var (m, added, same, differing) = AnswerTable.Empty.Merge(new[] { E("RES_MT01", "1", "266", 1) });
        Assert.Equal((1, 1, 0, 0), (m.Count, added, same, differing));
    }
    [Fact] public void Merge_SameCode_CountedAsThere()
    {
        var t = AnswerTable.Empty.Put(E("RES_MT01", "1", "abc", 1));
        var (_, added, same, differing) = t.Merge(new[] { E("RES_MT01", "1", "ABC", 2) });
        Assert.Equal((0, 1, 0), (added, same, differing));
    }
    [Fact] public void Merge_DifferentCode_KeepsOwnAndCountsApart()
    {
        var t = AnswerTable.Empty.Put(E("RES_MT01", "1", "abc", 1));
        var (m, added, same, differing) = t.Merge(new[] { E("RES_MT01", "1", "xyz", 2) });
        Assert.Equal((0, 0, 1), (added, same, differing)); Assert.Equal("abc", m.Find("RES_MT01", "1")!.Code);
    }
    [Fact] public void Parse_DuplicateInFile_LastWins()
    {
        var r = AnswerFile.Parse(FileOf(
            EntryJson("RES_MT01", "1", "111", "2026-12-06T14:00:00Z"),
            EntryJson("RES_MT01", "1", "222", "2026-12-06T14:05:00Z")), Now);
        Assert.Equal(1, r.Table!.Count); Assert.Equal("222", r.Table.Find("RES_MT01", "1")!.Code);
    }
    [Fact] public void Store_Merge_ReportsSameAndDiffering()
    {
        var calls = 0;
        var s = new AnswerStore(AnswerTable.Empty.Put(E("RES_MT01", "1", "abc", 1)).Put(E("RES_MT01", "2", "abc", 1)), _ => { calls++; return null; });
        Assert.Equal(((string?)null, 0, 1, 1), s.Merge(new[] { E("RES_MT01", "1", "ABC", 2), E("RES_MT01", "2", "zzz", 2) }));
        Assert.Equal(0, calls);
        Assert.Equal(((string?)null, 1, 1, 0), s.Merge(new[] { E("RES_MT01", "1", "abc", 2), E("RES_MT01", "3", "q", 2) }));
        Assert.Equal(1, calls);
    }
}
