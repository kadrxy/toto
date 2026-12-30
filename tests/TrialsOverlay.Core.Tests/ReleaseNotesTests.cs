using System.Text;
using System.Text.Json;

namespace TrialsOverlay.Core.Tests;

// The bundled release notes (spec goal 8, Güncellemeler): notes/updates.json, read by a total parser capped like LocaleFile.
// Turkish shows tr, every other language en.
public class ReleaseNotesTests
{
    static IReadOnlyList<ReleaseNote> Parse(string json) => ReleaseNotes.Parse(Encoding.UTF8.GetBytes(json));

    static string Release(string version, string? date, params string[] lines) =>
        "{\"version\":" + JsonSerializer.Serialize(version) + ",\"date\":" + (date is null ? "null" : "\"" + date + "\"")
        + ",\"lines\":[" + string.Join(",", lines) + "]}";

    static string Line(string tr, string en) => "{\"tr\":" + JsonSerializer.Serialize(tr) + ",\"en\":" + JsonSerializer.Serialize(en) + "}";

    static string File(params string[] releases) => "{\"releases\":[" + string.Join(",", releases) + "]}";

    static string RepoFile() => System.IO.File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "notes", "updates.json"));

    [Fact] public void Parse_ReadsReleasesInFileOrder()
    {
        // Out of version order on purpose: the file's order is the order shown.
        var notes = Parse(File(
            Release("1.0.0", "2026-01-02", Line("Bir", "One"), Line("İki", "Two")),
            Release("2.2.0", null, Line("Üç", "Three")),
            Release("1.1.0 – 1.3.4", "2026-12-08", Line("Dört", "Four"))));
        Assert.Equal(new[] { "1.0.0", "2.2.0", "1.1.0 – 1.3.4" }, notes.Select(n => n.Version));
        Assert.Equal(new DateOnly?[] { new DateOnly(2026, 1, 2), null, new DateOnly(2026, 12, 8) }, notes.Select(n => n.Date));
        Assert.Equal(new[] { new ReleaseLine("Bir", "One"), new ReleaseLine("İki", "Two") }, notes[0].Lines);
        Assert.Equal(new[] { new ReleaseLine("Üç", "Three") }, notes[1].Lines);
        Assert.Equal(new[] { new ReleaseLine("Dört", "Four") }, notes[2].Lines);
    }

    [Fact] public void Parse_IsTotal()
    {
        var good = File(Release("2.2.0", null, Line("a", "b")));
        Assert.Single(Parse(good));
        // One leading UTF-8 BOM is fine.
        var bom = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes(good)).ToArray();
        Assert.Single(ReleaseNotes.Parse(bom));
        // Exactly MaxBytes still parses; one byte more is refused before any parsing.
        Assert.Single(ReleaseNotes.Parse(Padded(good, ReleaseNotes.MaxBytes)));
        Assert.Empty(ReleaseNotes.Parse(Padded(good, ReleaseNotes.MaxBytes + 1)));
        // Invalid UTF-8 inside a string.
        var bytes = Encoding.UTF8.GetBytes(File(Release("2.2.0", null, Line("aX", "b"))));
        bytes[Array.IndexOf(bytes, (byte)'X')] = 0xC3;
        Assert.Empty(ReleaseNotes.Parse(bytes));
        // Not the shape, not JSON, a duplicate key anywhere (the whole file goes), too deep.
        foreach (var bad in new[]
        {
            "", "[]", "{", "null", "\"releases\"", "{}", "{\"releases\":{}}", "{\"releases\":null}", "{\"releases\":\"x\"}",
            "{\"releases\":[],\"releases\":[]}",
            File(Release("2.2.0", null, "{\"tr\":\"a\",\"tr\":\"b\",\"en\":\"c\"}")),
            File("{\"version\":\"1.0.0\",\"version\":\"2.0.0\",\"date\":null,\"lines\":[" + Line("a", "b") + "]}"),
            File("{\"version\":\"1.0.0\",\"date\":null,\"lines\":[{\"tr\":\"a\",\"en\":\"b\",\"x\":[[[[1]]]]}]}"),
        })
            Assert.Empty(Parse(bad));
        // Eight levels deep still parses (the unknown member is ignored); nine is refused above.
        Assert.Single(Parse(File("{\"version\":\"1.0.0\",\"date\":null,\"lines\":[{\"tr\":\"a\",\"en\":\"b\",\"x\":[[[1]]]}]}")));
        // Every release bad: nothing, never a throw.
        Assert.Empty(Parse("{\"releases\":[1,\"a\",null,[],{}]}"));
        foreach (var raw in new[] { new byte[] { 0xFF }, new byte[] { 0xEF, 0xBB }, new byte[] { 0xEF, 0xBB, 0xBF }, new byte[] { 0 } })
            Assert.Empty(ReleaseNotes.Parse(raw));
    }

    // <json> followed by spaces up to <length> bytes.
    static byte[] Padded(string json, int length)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        return bytes.Concat(Enumerable.Repeat((byte)' ', length - bytes.Length)).ToArray();
    }

    [Fact] public void Parse_SkipsBadReleasesAndLines()
    {
        var max = new string('a', ReleaseNotes.MaxLine);
        var over = new string('a', ReleaseNotes.MaxLine + 1);
        var notes = Parse(File(
            Release("1.0.0", "2026-12-01",
                Line("iyi", "good"),
                "{\"tr\":\"yalnız Türkçe\"}",
                Line(over, "x"),
                Line("x", over),
                Line(max, max),
                Line("", "x"),
                Line("x", " "),
                Line("a\nb", "x"),
                Line("x", "a\u202Eb"),
                "{\"tr\":5,\"en\":\"x\"}",
                "{\"tr\":\"x\",\"en\":null}",
                "\"text\"",
                "null"),
            Release(new string('v', ReleaseNotes.MaxVersion + 1), null, Line("a", "b")),
            Release(new string('v', ReleaseNotes.MaxVersion), null, Line("a", "b")),
            Release("", null, Line("a", "b")),
            Release("1.2.0", "2026-13-01", Line("a", "b")),
            Release("1.2.1", "26-12-01", Line("a", "b")),
            Release("1.2.2", "2026-02-30", Line("a", "b")),
            "{\"version\":\"1.2.3\",\"date\":20261201,\"lines\":[" + Line("a", "b") + "]}",
            "{\"version\":5,\"date\":null,\"lines\":[" + Line("a", "b") + "]}",
            "{\"version\":\"1.3.0\",\"lines\":[" + Line("a", "b") + "]}",
            Release("1.4.0", null, Enumerable.Range(1, ReleaseNotes.MaxLines + 1).Select(i => Line("tr " + i, "en " + i)).ToArray()),
            Release("1.5.0", null, "{\"tr\":\"a\"}"),
            "{\"version\":\"1.6.0\",\"date\":null}",
            "{\"version\":\"1.7.0\",\"date\":null,\"lines\":{}}"));
        Assert.Equal(new[] { "1.0.0", new string('v', ReleaseNotes.MaxVersion), "1.3.0", "1.4.0" }, notes.Select(n => n.Version));
        Assert.Equal(new[] { new ReleaseLine("iyi", "good"), new ReleaseLine(max, max) }, notes[0].Lines);
        Assert.Equal(new DateOnly(2026, 12, 1), notes[0].Date);
        // A release without a date member is a release without a date.
        Assert.Null(notes[2].Date);
        Assert.Equal(Enumerable.Range(1, ReleaseNotes.MaxLines).Select(i => new ReleaseLine("tr " + i, "en " + i)), notes[3].Lines);

        // At most MaxReleases, the first ones.
        var many = Parse(File(Enumerable.Range(0, ReleaseNotes.MaxReleases + 1).Select(i => Release("1.0." + i, null, Line("a", "b"))).ToArray()));
        Assert.Equal(ReleaseNotes.MaxReleases, many.Count);
        Assert.Equal("1.0.0", many[0].Version);
        Assert.Equal("1.0." + (ReleaseNotes.MaxReleases - 1), many[^1].Version);
    }

    [Fact] public void RepoFile_ParsesWithBothLanguagesEverywhere()
    {
        var text = RepoFile();
        var notes = ReleaseNotes.Parse(Encoding.UTF8.GetBytes(text));
        Assert.True(notes.Count >= 6, "notes/updates.json has " + notes.Count + " releases");
        foreach (var release in notes)
        {
            Assert.NotEmpty(release.Lines);
            foreach (var line in release.Lines)
            {
                Assert.False(string.IsNullOrWhiteSpace(line.Tr), release.Version);
                Assert.False(string.IsNullOrWhiteSpace(line.En), release.Version);
                Assert.NotEqual(line.Tr, line.En);
            }
        }
        // Nothing in the file is skipped by the parser: every release and every line of the raw JSON is shown.
        using var raw = JsonDocument.Parse(text);
        var releases = raw.RootElement.GetProperty("releases").EnumerateArray().ToList();
        Assert.Equal(releases.Count, notes.Count);
        Assert.Equal(releases.Select(r => r.GetProperty("lines").GetArrayLength()), notes.Select(n => n.Lines.Count));
        // The newest is the release being shipped; nothing ships without its date.
        Assert.Equal("26.12.4", notes[0].Version);
        Assert.All(notes, n => Assert.NotNull(n.Date));
    }

    [Fact] public void RepoFile_NewestFirst()
    {
        var notes = ReleaseNotes.Parse(Encoding.UTF8.GetBytes(RepoFile()));
        var versions = notes.Select(n => AppVersion.TryParse(n.Version, out var v) ? v : (AppVersion?)null).OfType<AppVersion>().ToList();
        Assert.True(versions.Count >= 5);
        for (var i = 1; i < versions.Count; i++) Assert.True(versions[i - 1] > versions[i], versions[i - 1] + " is not above " + versions[i]);
        // The dates never go forward either.
        var dates = notes.Select(n => n.Date).OfType<DateOnly>().ToList();
        for (var i = 1; i < dates.Count; i++) Assert.True(dates[i - 1] >= dates[i], dates[i - 1] + " is before " + dates[i]);
    }

    [Fact] public void ReleaseLine_PicksTheLanguage()
    {
        var line = new ReleaseLine("Türkçe satır", "English line");
        Assert.Equal("Türkçe satır", line.For(true));
        Assert.Equal("English line", line.For(false));
        // No English: the Turkish line everywhere.
        Assert.Equal("Yalnız Türkçe", new ReleaseLine("Yalnız Türkçe", "").For(false));
        Assert.Equal("Yalnız Türkçe", new ReleaseLine("Yalnız Türkçe", "  ").For(false));
    }
}
