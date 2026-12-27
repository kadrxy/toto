using System.Text;

namespace TrialsOverlay.Core.Tests;

// notes.json (format trials-overlay-notes, version 1).
public sealed class NoteFileTests
{
    static readonly DateTimeOffset T = new(2026, 12, 28, 18, 30, 5, TimeSpan.Zero);
    static readonly DateTimeOffset Now = new(2026, 12, 29, 0, 0, 0, TimeSpan.Zero);

    static IReadOnlyList<TrialNote>? Parse(string text) => NoteFile.Parse(Encoding.UTF8.GetBytes(text), Now);
    static string Doc(string notes) => "{\"format\":\"trials-overlay-notes\",\"version\":1,\"notes\":" + notes + "}";

    [Fact] public void RoundTrip()
    {
        var notes = new[] { new TrialNote("RES_MT01", "İki çıkış:\n\tsol, \"sağ\" 😀", T), new TrialNote("TSR_MT01", "b", T.AddDays(1)) };
        Assert.Equal(notes, NoteFile.Parse(NoteFile.Serialize(notes), Now));
    }

    [Fact] public void Serialize_IsSortedPlainJson()
    {
        var text = Encoding.UTF8.GetString(NoteFile.Serialize([new TrialNote("TSR_MT01", "b", T), new TrialNote("RES_MT01", "a", T.ToOffset(TimeSpan.FromHours(3)))]));
        Assert.StartsWith("{", text, StringComparison.Ordinal);
        Assert.Contains("\"format\": \"trials-overlay-notes\"", text, StringComparison.Ordinal);
        Assert.Contains("\"version\": 1", text, StringComparison.Ordinal);
        Assert.Contains("\"savedAt\": \"2026-12-28T18:30:05Z\"", text, StringComparison.Ordinal);
        Assert.True(text.IndexOf("RES_MT01", StringComparison.Ordinal) < text.IndexOf("TSR_MT01", StringComparison.Ordinal));
    }

    [Fact] public void NoNotes_IsAnEmptyList() => Assert.Empty(NoteFile.Parse(NoteFile.Serialize([]), Now)!);

    [Fact] public void Parse_AcceptsABom() =>
        Assert.Single(NoteFile.Parse([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(Doc("[{\"trial\":\"A\",\"text\":\"x\"}]"))], Now)!);

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"format\":\"other\",\"version\":1,\"notes\":[]}")]
    [InlineData("{\"format\":\"trials-overlay-notes\",\"version\":2,\"notes\":[]}")]
    [InlineData("{\"format\":\"trials-overlay-notes\",\"version\":\"1\",\"notes\":[]}")]
    [InlineData("{\"format\":\"trials-overlay-notes\",\"version\":1}")]
    [InlineData("{\"format\":\"trials-overlay-notes\",\"version\":1,\"notes\":{}}")]
    [InlineData("{\"format\":\"trials-overlay-notes\",\"version\":1,\"notes\":[")]
    [InlineData("{\"format\":\"\\uD800\",\"version\":1,\"notes\":[]}")]
    public void Parse_AnotherFileIsNull(string text) => Assert.Null(Parse(text));

    [Fact] public void Parse_BytesThatAreNotUtf8AreNull() => Assert.Null(NoteFile.Parse([0xFF, 0xFE, 0x00], Now));

    [Fact] public void Parse_AFileOverTheLimitIsNull() => Assert.Null(NoteFile.Parse(new byte[NoteFile.MaxBytes + 1], Now));

    [Fact] public void Parse_ABadNoteIsLeftOut_TheRestStays()
    {
        var notes = Parse(Doc("[5,null,{},{\"trial\":\"RES_MT01\"},{\"trial\":\"a\\nb\",\"text\":\"x\"},{\"trial\":\"RES_MT01\",\"text\":\"  \"},{\"trial\":5,\"text\":\"x\"},"
            + "{\"trial\":\"TSR_MT01\",\"text\":\"kept\",\"savedAt\":\"2026-12-28T18:30:05Z\",\"more\":1}]"));
        Assert.Equal(new[] { new TrialNote("TSR_MT01", "kept", T) }, notes);
    }

    [Fact] public void Parse_KeepsANoteOfAnyIdTheGameWrites() =>
        Assert.Equal("NEW-TRIAL 9", Assert.Single(Parse(Doc("[{\"trial\":\"NEW-TRIAL 9\",\"text\":\"x\"}]"))!).Trial);

    [Theory, InlineData("\"yesterday\""), InlineData("5"), InlineData("null")]
    public void Parse_AnUnreadableTimeIsNow(string at) =>
        Assert.Equal(Now, Assert.Single(Parse(Doc("[{\"trial\":\"A\",\"text\":\"x\",\"savedAt\":" + at + "}]"))!).SavedAt);

    [Fact] public void Parse_ATextIsCleanedLikeATypedOne()
    {
        var note = Assert.Single(Parse(Doc("[{\"trial\":\"A\",\"text\":\"a\\r\\nb\\u0000" + new string('x', 5000) + "\"}]"))!);
        Assert.StartsWith("a\nbxx", note.Text, StringComparison.Ordinal);
        Assert.Equal(NoteBook.MaxLength, note.Text.Length);
    }
}
