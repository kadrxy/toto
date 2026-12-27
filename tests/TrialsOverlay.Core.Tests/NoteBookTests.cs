namespace TrialsOverlay.Core.Tests;

// The player's own notes: one text per trial, saved through the function the book is given.
public sealed class NoteBookTests
{
    static readonly DateTimeOffset T = new(2026, 12, 28, 18, 0, 0, TimeSpan.Zero);

    readonly List<TrialNote[]> saves = [];
    string? error;
    DateTimeOffset now = T;

    NoteBook Book(params TrialNote[] notes) => new(notes, all => { saves.Add(all.ToArray()); return error; }, () => now);

    [Fact] public void ATrialWithoutANote_HasAnEmptyText()
    {
        var book = Book();
        Assert.Equal("", book.Text("RES_MT01"));
        Assert.Null(book.SavedAt("RES_MT01"));
    }

    [Fact] public void Set_KeepsSavesAndTells()
    {
        var book = Book();
        var changed = new List<string>();
        book.Changed += changed.Add;
        Assert.Null(book.Set("RES_MT01", "Two exits on the left."));
        Assert.Equal("Two exits on the left.", book.Text("RES_MT01"));
        Assert.Equal(T, book.SavedAt("RES_MT01"));
        Assert.Equal(new[] { "RES_MT01" }, changed);
        Assert.Equal(new[] { new TrialNote("RES_MT01", "Two exits on the left.", T) }, Assert.Single(saves));
    }

    [Fact] public void TheTrialsIdComparesWithoutCase()
    {
        var book = Book(new TrialNote("RES_MT01", "a", T));
        Assert.Equal("a", book.Text("res_mt01"));
        book.Set("res_mt01", "b");
        Assert.Equal("b", book.Text("RES_MT01"));
        Assert.Single(saves[^1]);
    }

    [Fact] public void OneTrialsNoteLeavesTheOthersAlone()
    {
        var book = Book(new TrialNote("RES_MT01", "a", T), new TrialNote("TSR_MT01", "b", T));
        book.Set("RES_MT01", "c");
        Assert.Equal(("c", "b"), (book.Text("RES_MT01"), book.Text("TSR_MT01")));
        Assert.Equal(2, saves[^1].Length);
    }

    [Fact] public void TheSameTextAgain_SavesNothing()
    {
        var book = Book(new TrialNote("RES_MT01", "a", T));
        now = T.AddHours(1);
        Assert.Null(book.Set("RES_MT01", "a"));
        Assert.Empty(saves);
        Assert.Equal(T, book.SavedAt("RES_MT01"));
        Assert.Null(book.Set("TSR_MT01", ""));
        Assert.Empty(saves);
    }

    [Theory, InlineData(""), InlineData("  \r\n\t ")]
    public void AnEmptyText_TakesTheNoteAway(string text)
    {
        var book = Book(new TrialNote("RES_MT01", "a", T));
        Assert.Null(book.Set("RES_MT01", text));
        Assert.Equal("", book.Text("RES_MT01"));
        Assert.Empty(Assert.Single(saves));
    }

    [Fact] public void AFailedSave_KeepsTheNote_AndTheNextCallTriesAgain()
    {
        var book = Book();
        error = "disk full";
        Assert.Equal("disk full", book.Set("RES_MT01", "a"));
        Assert.Equal("a", book.Text("RES_MT01"));
        error = null;
        // The same text would save nothing, but the last save failed.
        Assert.Null(book.Set("RES_MT01", "a"));
        Assert.Equal(2, saves.Count);
        Assert.Null(book.Set("RES_MT01", "a"));
        Assert.Equal(2, saves.Count);
    }

    // Every field shows the same line about the last save, whichever of them wrote.
    [Fact] public void Problem_IsTheLastSavesError_AndEveryFieldHearsOfIt()
    {
        var book = Book();
        var told = new List<string?>();
        book.Changed += _ => told.Add(book.Problem);
        Assert.Null(book.Problem);
        error = "disk full";
        book.Set("RES_MT01", "a");
        Assert.Equal("disk full", book.Problem);
        error = null;
        Assert.Null(book.Retry());
        Assert.Null(book.Problem);
        Assert.Equal(new[] { "disk full", null }, told);
        Assert.Null(book.Retry());
        Assert.Equal(2, saves.Count);
    }

    [Fact] public void Trials_AreThoseWithANote()
    {
        var book = Book(new TrialNote("RES_MT01", "a", T), new TrialNote("TSR_MT01", "b", T));
        book.Set("RES_MT01", "");
        Assert.Equal(new[] { "TSR_MT01" }, book.Trials);
    }

    // The game names its trials: whatever it writes on a line of its log is a trial a note can be kept for.
    [Theory, InlineData("RES_MT01"), InlineData("NEW-TRIAL_MT01"), InlineData("NEW_MT01 "), InlineData("Çaylak"), InlineData("x")]
    public void AnyIdOfTheGame_KeepsItsNote(string id)
    {
        var book = Book();
        Assert.True(NoteBook.IsTrialId(id));
        Assert.Null(book.Set(id, "a"));
        Assert.Equal("a", book.Text(id));
        Assert.Equal(new[] { new TrialNote(id, "a", T) }, NoteFile.Parse(NoteFile.Serialize(saves[^1]), T));
    }

    [Theory, InlineData(""), InlineData("RES_MT01\n"), InlineData("RES\u0000MT01"), InlineData("RES_\u0085")]
    public void AnIdNoNoteCanBeKeptUnder_IsAnError_NeverSaved(string id)
    {
        var book = Book();
        Assert.False(NoteBook.IsTrialId(id));
        Assert.Equal(WindowText.NoteTrialUnfit, book.Set(id, "a"));
        Assert.Equal("", book.Text(id));
        Assert.Empty(saves);
        // It is that trial's alone: the other notes are saved as before.
        Assert.Null(book.Problem);
        Assert.Null(book.Set("RES_MT01", "a"));
    }

    [Fact] public void IsTrialId_AtMost64Characters()
    {
        Assert.True(NoteBook.IsTrialId(new string('A', 64)));
        Assert.False(NoteBook.IsTrialId(new string('A', 65)));
    }

    // What the start found is told until a note is on the disk again.
    [Fact] public void Notice_TellsOfAFileThatWasSetAside_UntilASaveWorks()
    {
        Assert.Null(Book().Notice);
        var book = new NoteBook(new NoteStart([], Aside: "notes.broken-1.json"), all => { saves.Add(all.ToArray()); return error; }, () => now);
        Assert.Equal(WindowText.BrokenFile("notes.broken-1.json"), book.Notice);
        error = "disk full";
        book.Set("RES_MT01", "a");
        Assert.NotNull(book.Notice);
        error = null;
        book.Retry();
        Assert.Null(book.Notice);
    }

    [Fact] public void Notice_TellsOfAFileThatCouldNotBeRead()
    {
        var book = new NoteBook(new NoteStart([new TrialNote("RES_MT01", "a", T)]), _ => null);
        Assert.Null(book.Notice);
        Assert.Equal("a", book.Text("RES_MT01"));
        Assert.Equal(WindowText.DataLocked, new NoteBook(new NoteStart([], Unread: true), _ => WindowText.DataLocked).Notice);
    }

    [Fact] public void OfTwoSavedNotesForOneTrial_TheLaterOneCounts()
    {
        var older = new TrialNote("RES_MT01", "older", T);
        var newer = new TrialNote("res_mt01", "newer", T.AddMinutes(1));
        Assert.Equal("newer", Book(older, newer).Text("RES_MT01"));
        Assert.Equal("newer", Book(newer, older).Text("RES_MT01"));
    }

    [Fact] public void Clean_LineEndsAreOneCharacter_OtherControlCharactersGo() =>
        Assert.Equal("a\nb\nc\nd\te", NoteBook.Clean("a\r\nb\rc\nd\te\0\u0007"));

    [Fact] public void Clean_AtMost4000_NeverInsideACharacter()
    {
        Assert.Equal(4000, NoteBook.MaxLength);
        Assert.Equal(4000, NoteBook.Clean(new string('x', 5000)).Length);
        Assert.Equal(new string('x', 3999), NoteBook.Clean(new string('x', 3999) + "\U0001F600y"));
        Assert.Equal(new string('x', 3998) + "\U0001F600", NoteBook.Clean(new string('x', 3998) + "\U0001F600y"));
    }

    [Fact] public void Clean_HalfCharactersGo() => Assert.Equal("ab", NoteBook.Clean("a\ud83db\ude00"));

    [Fact] public void ATextLongerThanTheField_IsStoredAsTheFieldWouldKeepIt()
    {
        var book = Book();
        book.Set("RES_MT01", new string('x', 4100));
        Assert.Equal(4000, book.Text("RES_MT01").Length);
        saves.Clear();
        book.Set("RES_MT01", new string('x', 4100));
        Assert.Empty(saves);
    }
}
