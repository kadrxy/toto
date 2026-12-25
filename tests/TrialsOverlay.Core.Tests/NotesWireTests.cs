using System.Text;
using System.Text.Json.Nodes;

namespace TrialsOverlay.Core.Tests;

// The notes on the wire (spec goal 8, G3, G5): GET /api/codes?op=notes answers {"ok":true,"notes":Note[]}; the client keeps
// each note that obeys the field rules, in the server's order, at most 100 per kind, and drops the rest one by one.
public class NotesWireTests
{
    static byte[] U(string s) => Encoding.UTF8.GetBytes(s);

    static JsonObject Road(int id) => new()
    {
        ["id"] = id, ["kind"] = "roadmap", ["title"] = "Notlar sayfası", ["titleEn"] = "Notes page", ["text"] = "Güncellemeler ve yakında gelecekler.",
        ["textEn"] = null, ["state"] = "doing", ["who"] = null, ["source"] = null, ["date"] = null,
    };

    static JsonObject Memo(int id) => new()
    {
        ["id"] = id, ["kind"] = "murkoff", ["title"] = null, ["titleEn"] = null, ["text"] = "Örnek not metni.\nİkinci satır.",
        ["textEn"] = "Sample note text.\nSecond line.", ["state"] = null, ["who"] = "Örnek kaynak",
        ["source"] = "#0000", ["date"] = "2026-12-07",
    };

    static JsonObject With(JsonObject item, string key, JsonNode? value)
    {
        var copy = (JsonObject)item.DeepClone();
        copy[key] = value;
        return copy;
    }

    static JsonObject Without(JsonObject item, string key)
    {
        var copy = (JsonObject)item.DeepClone();
        copy.Remove(key);
        return copy;
    }

    static string Body(params string[] items) => "{\"ok\":true,\"notes\":[" + string.Join(",", items) + "]}";
    static NoteList? Parse(params JsonObject[] items) => OnlineJson.Notes(200, U(Body(items.Select(i => i.ToJsonString()).ToArray())));

    static int[] Ids(IReadOnlyList<NoteItem> list) => list.Select(n => n.Id).ToArray();

    // A broken item (id 50) between two valid ones: only it goes.
    static void Dropped(string brokenJson, string because)
    {
        var list = OnlineJson.Notes(200, U(Body(Road(100).ToJsonString(), brokenJson, Memo(101).ToJsonString())));
        Assert.True(list is not null, because);
        Assert.True(Ids(list!.Roadmap).SequenceEqual(new[] { 100 }), because + ": roadmap " + string.Join(",", Ids(list.Roadmap)));
        Assert.True(Ids(list.Murkoff).SequenceEqual(new[] { 101 }), because + ": murkoff " + string.Join(",", Ids(list.Murkoff)));
    }

    static void Dropped(JsonObject broken, string because) => Dropped(broken.ToJsonString(), because);

    static NoteItem Kept(JsonObject item, string because)
    {
        var list = Parse(item);
        Assert.True(list is not null, because);
        var all = list!.Roadmap.Concat(list.Murkoff).ToArray();
        Assert.True(all.Length == 1, because);
        return all[0];
    }

    static string A(int n) => new('a', n);

    [Fact] public void Notes_ParsesBothKindsInTheirOrder()
    {
        var list = Parse(Memo(10), Road(3), With(Road(1), "state", "planned"), Memo(7))!;
        Assert.Equal(new[] { 3, 1 }, Ids(list.Roadmap));
        Assert.Equal(new[] { 10, 7 }, Ids(list.Murkoff));
        Assert.Equal(new NoteItem(3, NoteKind.Roadmap, "Notlar sayfası", "Notes page", "Güncellemeler ve yakında gelecekler.", null, NoteState.Doing,
            null, null, null), list.Roadmap[0]);
        Assert.Equal(NoteState.Planned, list.Roadmap[1].State);
        Assert.Equal(new NoteItem(10, NoteKind.Murkoff, null, null, "Örnek not metni.\nİkinci satır.", "Sample note text.\nSecond line.",
            null, "Örnek kaynak", "#0000", new DateOnly(2026, 12, 7)), list.Murkoff[0]);
    }

    [Fact] public void Notes_NormalisesBeforeChecking()
    {
        // CRLF and CR become LF, then the ends are trimmed; an optional field that is absent, null or "" is null.
        var memo = Kept(With(With(Memo(1), "text", "  a\r\nb\rc \n"), "source", "  "), "murkoff text");
        Assert.Equal("a\nb\nc", memo.Text);
        Assert.Null(memo.Source);
        var road = Kept(Without(With(With(Road(2), "title", "  Başlık  "), "titleEn", ""), "text"), "roadmap without text");
        Assert.Equal("Başlık", road.Title);
        Assert.Null(road.TitleEn);
        Assert.Equal("", road.Text);
        Assert.Equal("", Kept(With(Road(3), "text", null), "roadmap text null").Text);
        Assert.Equal("", Kept(With(Road(4), "text", "   "), "roadmap text blank").Text);
        // A null-only field may come as "" or blank (it normalises to null).
        Assert.Null(Kept(With(Road(5), "who", " "), "roadmap who blank").Who);
        Assert.Equal(new DateOnly(2026, 12, 7), Kept(With(Memo(6), "date", " 2026-12-07 "), "date with spaces").Date);
    }

    [Fact] public void Notes_KeepsTheEdgesOfEveryRule()
    {
        Assert.Equal(120, Kept(With(Road(1), "title", A(120)), "title 120").Title!.Length);
        Assert.Equal(120, Kept(With(Road(1), "title", "  " + A(120) + "  "), "title 120 after trim").Title!.Length);
        Assert.Equal(120, Kept(With(Road(1), "titleEn", A(120)), "titleEn 120").TitleEn!.Length);
        Assert.Equal(600, Kept(With(Road(1), "text", A(600)), "roadmap text 600").Text.Length);
        Assert.Equal(600, Kept(With(Road(1), "textEn", A(600)), "roadmap textEn 600").TextEn!.Length);
        Assert.Equal(1000, Kept(With(Memo(1), "text", A(1000)), "murkoff text 1000").Text.Length);
        Assert.Equal(1000, Kept(With(Memo(1), "text", A(499) + "\r\n" + A(500)), "CRLF counts once").Text.Length);
        Assert.Equal(1000, Kept(With(Memo(1), "textEn", A(1000)), "murkoff textEn 1000").TextEn!.Length);
        Assert.Equal(80, Kept(With(Memo(1), "who", A(80)), "who 80").Who!.Length);
        Assert.Equal(200, Kept(With(Memo(1), "source", A(200)), "source 200").Source!.Length);
        Assert.Equal(new DateOnly(2000, 1, 1), Kept(With(Memo(1), "date", "2000-01-01"), "date 2000").Date);
        Assert.Equal(new DateOnly(2099, 12, 31), Kept(With(Memo(1), "date", "2099-12-31"), "date 2099").Date);
        Assert.Equal(new DateOnly(2028, 2, 29), Kept(With(Memo(1), "date", "2028-02-29"), "leap day").Date);
        // A well-formed surrogate pair is fine; so is a murkoff line break.
        Assert.Equal("a\U0001F600b", Kept(With(Road(1), "title", "a\U0001F600b"), "surrogate pair").Title);
        Assert.Null(Kept(Without(Memo(1), "textEn"), "no textEn").TextEn);
    }

    [Fact] public void Notes_DropsItemsThatBreakARule()
    {
        // Each G5 row just past its edge.
        Dropped(With(Road(50), "title", A(121)), "title 121");
        Dropped(With(Road(50), "titleEn", A(121)), "titleEn 121");
        Dropped(With(Road(50), "text", A(601)), "roadmap text 601");
        Dropped(With(Road(50), "textEn", A(601)), "roadmap textEn 601");
        Dropped(With(Memo(50), "text", A(1001)), "murkoff text 1001");
        Dropped(With(Memo(50), "textEn", A(1001)), "murkoff textEn 1001");
        Dropped(With(Memo(50), "who", A(81)), "who 81");
        Dropped(With(Memo(50), "source", A(201)), "source 201");
        // Required fields missing or empty.
        Dropped(Without(Road(50), "title"), "no title");
        Dropped(With(Road(50), "title", "   "), "blank title");
        Dropped(Without(Road(50), "state"), "no state");
        Dropped(Without(Memo(50), "text"), "no murkoff text");
        Dropped(With(Memo(50), "text", ""), "empty murkoff text");
        Dropped(Without(Memo(50), "who"), "no who");
        Dropped(Without(Memo(50), "date"), "no date");
        // A field the kind does not have.
        Dropped(With(Road(50), "who", "Red Barrels"), "roadmap who");
        Dropped(With(Road(50), "source", "#1"), "roadmap source");
        Dropped(With(Road(50), "date", "2026-12-07"), "roadmap date");
        Dropped(With(Memo(50), "title", "Başlık"), "murkoff title");
        Dropped(With(Memo(50), "titleEn", "Title"), "murkoff titleEn");
        Dropped(With(Memo(50), "state", "planned"), "murkoff state");
        // Bad values.
        Dropped(With(Road(50), "state", "done"), "state done");
        Dropped(With(Road(50), "state", "Planned"), "state Planned");
        Dropped(With(Memo(50), "date", "2026-02-30"), "no such day");
        Dropped(With(Memo(50), "date", "1999-12-31"), "year 1999");
        Dropped(With(Memo(50), "date", "2100-01-01"), "year 2100");
        Dropped(With(Memo(50), "date", "2026-12-7"), "short day");
        Dropped(With(Memo(50), "date", "2026-12-07T00:00:00"), "a time");
        Dropped(With(Memo(50), "date", "٢٠٢٦-١٢-٠٧"), "Arabic digits");
        Dropped(With(Memo(50), "date", 20261207), "date as a number");
        Dropped(With(Road(50), "title", 5), "title as a number");
        Dropped(With(Road(50), "text", false), "text as a boolean");
        Dropped(With(Road(50), "id", 0), "id 0");
        Dropped(With(Road(50), "id", -1), "id -1");
        Dropped(With(Road(50), "id", 1.5), "id 1.5");
        Dropped(With(Road(50), "id", "50"), "id as a string");
        Dropped(Without(Road(50), "id"), "no id");
        Dropped(With(Road(50), "kind", "other"), "kind other");
        Dropped(Without(Road(50), "kind"), "no kind");
        Dropped("5", "not an object");
        Dropped("[]", "an array");
        Dropped("null", "null");
        // Line breaks only where the table allows them.
        Dropped(With(Road(50), "title", "a\nb"), "LF in title");
        Dropped(With(Road(50), "titleEn", "a\r\nb"), "CRLF in titleEn");
        Dropped(With(Road(50), "text", "a\nb"), "LF in roadmap text");
        Dropped(With(Road(50), "textEn", "a\rb"), "CR in roadmap textEn");
        Dropped(With(Memo(50), "who", "a\nb"), "LF in who");
        Dropped(With(Memo(50), "source", "a\nb"), "LF in source");
        // Refused characters.
        Dropped(With(Road(50), "title", "a\u202Eb"), "U+202E");
        Dropped(With(Memo(50), "text", "a\u0007b"), "U+0007");
        Dropped(With(Memo(50), "text", "a\tb"), "tab");
        Dropped(With(Memo(50), "text", "a\u0000b"), "U+0000");
        Dropped(With(Memo(50), "who", "a\u007Fb"), "U+007F");
        Dropped(With(Memo(50), "source", "a\u0085b"), "U+0085");
        Dropped(With(Memo(50), "text", "a\u2028b"), "U+2028");
        Dropped(With(Memo(50), "textEn", "a\u2029b"), "U+2029");
        Dropped(With(Road(50), "text", "a\u202Ab"), "U+202A");
        Dropped(With(Road(50), "textEn", "a\u2066b"), "U+2066");
        Dropped(With(Road(50), "title", "a\u2069b"), "U+2069");
        Dropped("{\"id\":50,\"kind\":\"roadmap\",\"title\":\"a\\ud800b\",\"state\":\"planned\"}", "a lone high surrogate");
        Dropped("{\"id\":50,\"kind\":\"murkoff\",\"text\":\"a\\udc00b\",\"who\":\"x\",\"date\":\"2026-12-07\"}", "a lone low surrogate");
    }

    [Fact] public void Notes_KeepsAtMost100PerKind()
    {
        var items = new List<JsonObject> { With(Road(9999), "state", "done") };
        for (var i = 1; i <= 105; i++)
        {
            items.Add(Road(i));
            items.Add(Memo(1000 + i));
        }
        var list = Parse(items.ToArray())!;
        Assert.Equal(NoteRules.MaxPerKind, list.Roadmap.Count);
        Assert.Equal(Enumerable.Range(1, 100), Ids(list.Roadmap));
        Assert.Equal(Enumerable.Range(1001, 100), Ids(list.Murkoff));
    }

    [Theory]
    [InlineData(404, "{\"ok\":true,\"notes\":[]}")]
    [InlineData(500, "{\"ok\":true,\"notes\":[]}")]
    [InlineData(0, "")]
    [InlineData(200, "{\"ok\":false,\"notes\":[]}")]
    [InlineData(200, "{\"ok\":false,\"reason\":\"invalid\"}")]
    [InlineData(200, "{\"notes\":[]}")]
    [InlineData(200, "{\"ok\":true}")]
    [InlineData(200, "{\"ok\":true,\"notes\":{}}")]
    [InlineData(200, "{\"ok\":true,\"notes\":null}")]
    [InlineData(200, "not json")]
    [InlineData(200, "[]")]
    [InlineData(200, "\"notes\"")]
    [InlineData(200, "")]
    public void Notes_NullForAnyFailure(int status, string body) => Assert.Null(OnlineJson.Notes(status, U(body)));

    [Fact] public void Notes_NullOverTheSizeCap()
    {
        var body = Body(Road(1).ToJsonString());
        Assert.NotNull(OnlineJson.Notes(200, U(body.PadRight(OnlineJson.MaxNotesBytes))));
        Assert.Null(OnlineJson.Notes(200, U(body.PadRight(OnlineJson.MaxNotesBytes + 1))));
        Assert.Equal(2 * 1024 * 1024, OnlineJson.MaxNotesBytes);
    }

    [Fact] public void Notes_EmptyListIsNotAFailure()
    {
        var list = OnlineJson.Notes(200, U("{\"ok\":true,\"notes\":[]}"))!;
        Assert.Empty(list.Roadmap);
        Assert.Empty(list.Murkoff);
    }

    [Fact] public void NoteItem_PicksTheLanguage()
    {
        var both = new NoteItem(1, NoteKind.Roadmap, "Başlık", "Title", "Metin", "Text", NoteState.Planned, null, null, null);
        Assert.Equal("Başlık", both.TitleFor(true));
        Assert.Equal("Title", both.TitleFor(false));
        Assert.Equal("Metin", both.TextFor(true));
        Assert.Equal("Text", both.TextFor(false));
        var turkishOnly = both with { TitleEn = null, TextEn = null };
        Assert.Equal("Başlık", turkishOnly.TitleFor(false));
        Assert.Equal("Metin", turkishOnly.TextFor(false));
        var memo = new NoteItem(2, NoteKind.Murkoff, null, null, "Metin", null, null, "Kim", null, new DateOnly(2026, 12, 7));
        Assert.Null(memo.TitleFor(true));
        Assert.Null(memo.TitleFor(false));
    }

    [Fact] public void NoteList_SameAs_ComparesTheNotesNotTheLists()
    {
        var a = new NoteItem(1, NoteKind.Roadmap, "Başlık", null, "Metin", null, NoteState.Planned, null, null, null);
        var b = new NoteItem(2, NoteKind.Murkoff, null, null, "Metin", null, null, "Kim", null, new DateOnly(2026, 12, 7));
        var list = new NoteList(new[] { a }, new[] { b });
        // Equal content in other list objects is the same; the record's own equality would say different.
        var copy = new NoteList(new List<NoteItem> { a with { } }, new List<NoteItem> { b with { } });
        Assert.NotEqual(list, copy);
        Assert.True(list.SameAs(copy));
        Assert.True(list.SameAs(list));
        Assert.False(list.SameAs(null));
        Assert.False(list.SameAs(new NoteList(new[] { a with { Text = "Başka" } }, new[] { b })));
        Assert.False(list.SameAs(new NoteList(new[] { a }, new[] { b with { Who = "Biri" } })));
        Assert.False(list.SameAs(new NoteList(new[] { a }, Array.Empty<NoteItem>())));
        Assert.False(list.SameAs(new NoteList(new[] { a, a }, new[] { b })));
        var empty = new NoteList(Array.Empty<NoteItem>(), Array.Empty<NoteItem>());
        Assert.True(empty.SameAs(new NoteList(new List<NoteItem>(), new List<NoteItem>())));
    }

    [Fact] public void NoteRules_Limits()
    {
        Assert.Equal((120, 600, 1000, 80, 200, 100),
            (NoteRules.MaxTitle, NoteRules.MaxRoadmapText, NoteRules.MaxMurkoffText, NoteRules.MaxWho, NoteRules.MaxSource, NoteRules.MaxPerKind));
        Assert.True(NoteRules.IsClean("Satır bir\nSatır iki", true));
        Assert.False(NoteRules.IsClean("Satır bir\nSatır iki", false));
        Assert.True(NoteRules.IsClean("", false));
        Assert.True(NoteRules.IsClean("a\U0001F600b", false));
        Assert.False(NoteRules.IsClean("a\uD800", true));
        Assert.False(NoteRules.IsClean("\uDC00a", true));
        Assert.False(NoteRules.IsClean("a\rb", true));
        foreach (var c in new[] { 0x00, 0x09, 0x0B, 0x1F, 0x7F, 0x9F, 0x2028, 0x2029, 0x202A, 0x202E, 0x2066, 0x2069 })
            Assert.False(NoteRules.IsClean("a" + (char)c + "b", true), c.ToString("X4"));
        foreach (var c in new[] { 0x20, 0x7E, 0xA0, 0x2027, 0x202F, 0x2065, 0x206A, 0xFFFD })
            Assert.True(NoteRules.IsClean("a" + (char)c + "b", false), c.ToString("X4"));
    }
}
