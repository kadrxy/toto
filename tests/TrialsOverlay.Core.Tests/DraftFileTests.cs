using System.Text.Json;
using TrialsOverlay.Core;

namespace TrialsOverlay.Core.Tests;

public class DraftFileTests
{
    static readonly DateTimeOffset T0 = new(2026, 12, 7, 9, 39, 11, 347, TimeSpan.Zero);

    static string File(params string[] entries) =>
        "{ \"format\": \"trials-overlay-drafts\", \"version\": 1, \"entries\": [ " + string.Join(", ", entries) + " ] }";

    static string Entry(string key, string draft, string at) =>
        "{ \"key\": " + JsonSerializer.Serialize(key) + ", \"draft\": " + JsonSerializer.Serialize(draft) + ", \"at\": \"" + at + "\" }";

    [Fact]
    public void RoundTrip()
    {
        var table = DraftTable.Empty
            .Put("RES_MT01|296296", "16_", T0)
            .Put("TF_Trial|35035".ToUpperInvariant(), "Taç 1, \"Ku\" <b>", T0.AddSeconds(1))
            .Put("FPI_MT02|run:20261207T093911347", "2|KitchenStorage.water.3 _.sleep._||", T0.AddMinutes(1));
        var text = DraftFile.Serialize(table);
        var back = DraftFile.Parse(text);
        Assert.Equal(table.Entries, back.Entries);

        // The format: one object, the entries newest first, the time in UTC with milliseconds.
        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;
        Assert.Equal("trials-overlay-drafts", root.GetProperty("format").GetString());
        Assert.Equal(1, root.GetProperty("version").GetInt32());
        var first = root.GetProperty("entries")[0];
        Assert.Equal("FPI_MT02|run:20261207T093911347", first.GetProperty("key").GetString());
        Assert.Equal("2|KitchenStorage.water.3 _.sleep._||", first.GetProperty("draft").GetString());
        Assert.Equal("2026-12-07T09:40:11.347Z", first.GetProperty("at").GetString());
    }

    [Fact]
    public void Empty_RoundTrip() => Assert.Empty(DraftFile.Parse(DraftFile.Serialize(DraftTable.Empty)).Entries);

    [Fact]
    public void Parse_AcceptsBom() =>
        Assert.Equal("16_", DraftFile.Parse((char)0xFEFF + File(Entry("A|1", "16_", "2026-12-07T09:39:11.347Z"))).Find("A|1"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{ \"format\": \"trials-overlay-answers\", \"version\": 1, \"entries\": [] }")]
    [InlineData("{ \"format\": \"trials-overlay-drafts\", \"version\": 2, \"entries\": [] }")]
    [InlineData("{ \"format\": \"trials-overlay-drafts\", \"version\": \"1\", \"entries\": [] }")]
    [InlineData("{ \"format\": \"trials-overlay-drafts\", \"version\": 1 }")]
    [InlineData("{ \"format\": \"trials-overlay-drafts\", \"version\": 1, \"entries\": {} }")]
    [InlineData("{ \"version\": 1, \"entries\": [] }")]
    public void NotJson_Or_WrongFormat_Empty(string? text) => Assert.Empty(DraftFile.Parse(text).Entries);

    [Fact]
    public void TooLong_Empty()
    {
        var ok = File(Entry("A|1", "16_", "2026-12-07T09:39:11.347Z"));
        Assert.Empty(DraftFile.Parse(ok + new string(' ', DraftFile.MaxBytes + 1 - ok.Length)).Entries);
    }

    [Fact]
    public void BadEntry_Skipped()
    {
        var text = File(
            Entry("A|1", "16_", "2026-12-07T09:39:11.347Z"),
            "{ \"key\": \"B|2\", \"draft\": 16, \"at\": \"2026-12-07T09:39:11.347Z\" }",     // draft not a string
            "{ \"draft\": \"16_\", \"at\": \"2026-12-07T09:39:11.347Z\" }",                  // no key
            Entry("", "16_", "2026-12-07T09:39:11.347Z"),                                     // blank key
            Entry("C|3", "   ", "2026-12-07T09:39:11.347Z"),                                  // blank draft
            Entry("D|4", "16_", "yesterday"),                                                 // bad time
            "{ \"key\": \"E|5\", \"draft\": \"16_\" }",                                       // no time
            Entry("F|" + new string('9', DraftFile.MaxKeyLength), "16_", "2026-12-07T09:39:11.347Z"), // key too long
            Entry("G|7", new string('x', DraftFile.MaxDraftLength + 1), "2026-12-07T09:39:11.347Z"), // draft too long
            Entry("H|" + (char)7, "16_", "2026-12-07T09:39:11.347Z"),                        // control character in the key
            "\"I|9\"",
            Entry("J|10", "2__", "2026-12-07T09:38:00.000Z"));
        var table = DraftFile.Parse(text);
        Assert.Equal(new[] { "A|1", "J|10" }, table.Entries.Select(e => e.Key));
    }

    [Fact]
    public void SameKeyTwice_KeepsNewest()
    {
        var table = DraftFile.Parse(File(
            Entry("A|1", "1__", "2026-12-07T09:00:00.000Z"),
            Entry("A|1", "12_", "2026-12-07T09:30:00.000Z")));
        Assert.Equal("12_", Assert.Single(table.Entries).Draft);
    }

    [Fact]
    public void MoreThan20_KeepsNewest20()
    {
        // Written oldest first on purpose: the newest by time are kept, newest first.
        var entries = Enumerable.Range(0, 25)
            .Select(i => Entry("K|" + i, "1__", T0.AddMinutes(i).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture)))
            .ToArray();
        var table = DraftFile.Parse(File(entries));
        Assert.Equal(DraftTable.Max, table.Entries.Count);
        Assert.Equal(Enumerable.Range(5, 20).Reverse().Select(i => "K|" + i), table.Entries.Select(e => e.Key));
    }
}
