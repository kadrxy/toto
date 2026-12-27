namespace TrialsOverlay.Core.Tests;

// What is in a note field between the keys and the notes: saved half a second after the last key, and at once when it has to be.
public sealed class NoteDraftTests
{
    readonly List<TrialNote[]> saves = [];
    string? error;
    long clock = 10_000;

    readonly NoteBook book;
    readonly NoteDraft draft;

    public NoteDraftTests()
    {
        book = new([new TrialNote("RES_MT01", "Two exits.", DateTimeOffset.UnixEpoch)], all => { saves.Add(all.ToArray()); return error; });
        draft = new(book, () => clock);
    }

    [Fact] public void Open_GivesTheTrialsNote_AndSavesNothing()
    {
        Assert.Equal("Two exits.", draft.Open("RES_MT01"));
        Assert.Equal("", draft.Open("TSR_MT01"));
        Assert.Equal("TSR_MT01", draft.Trial);
        Assert.Empty(saves);
        Assert.False(draft.Saved);
        Assert.Null(draft.Left);
    }

    [Fact] public void AKey_IsSavedHalfASecondLater()
    {
        draft.Open("TSR_MT01");
        draft.Type("a");
        Assert.Equal(TimeSpan.FromMilliseconds(500), draft.Left);
        clock += 499;
        Assert.False(draft.Tick());
        Assert.Equal(TimeSpan.FromMilliseconds(1), draft.Left);
        Assert.Empty(saves);
        clock += 1;
        Assert.True(draft.Tick());
        Assert.Null(draft.Left);
        Assert.Equal("a", book.Text("TSR_MT01"));
        Assert.Single(saves);
        Assert.True(draft.Saved);
    }

    [Fact] public void EveryKeyStartsTheHalfSecondAgain()
    {
        draft.Open("TSR_MT01");
        foreach (var text in new[] { "a", "ab", "abc" })
        {
            draft.Type(text);
            clock += 400;
            Assert.False(draft.Tick());
        }
        Assert.Empty(saves);
        clock += 100;
        Assert.True(draft.Tick());
        Assert.Equal("abc", book.Text("TSR_MT01"));
        Assert.Single(saves);
    }

    [Fact] public void Save_KeepsTheTextAtOnce_AndOnlyOnce()
    {
        draft.Open("TSR_MT01");
        draft.Type("a");
        draft.Save();
        Assert.Equal("a", book.Text("TSR_MT01"));
        clock += 500;
        Assert.False(draft.Tick());
        draft.Save();
        Assert.Single(saves);
    }

    [Fact] public void AnotherTrial_SavesTheOneOnShowFirst()
    {
        draft.Open("TSR_MT01");
        draft.Type("a");
        Assert.Equal("Two exits.", draft.Open("RES_MT01"));
        Assert.Equal("a", book.Text("TSR_MT01"));
        Assert.Equal("Two exits.", book.Text("RES_MT01"));
        clock += 500;
        Assert.False(draft.Tick());
        Assert.Single(saves);
    }

    [Fact] public void Saved_GoesWithTheNextKeyAndWithAnotherTrial()
    {
        draft.Open("TSR_MT01");
        draft.Type("a");
        draft.Save();
        Assert.True(draft.Saved);
        draft.Type("ab");
        Assert.False(draft.Saved);
        draft.Save();
        Assert.True(draft.Saved);
        draft.Open("RES_MT01");
        Assert.False(draft.Saved);
    }

    // Typed and taken back: the note is what it was, nothing is written, and it is saved all the same.
    [Fact] public void TheSameTextAgain_WritesNothing_AndCountsAsSaved()
    {
        draft.Open("RES_MT01");
        draft.Type("Two exits.!");
        draft.Type("Two exits.");
        draft.Save();
        Assert.Empty(saves);
        Assert.True(draft.Saved);
    }

    [Fact] public void AFailedSave_SaysSo_KeepsTheText_AndIsTriedAgain()
    {
        draft.Open("TSR_MT01");
        error = "disk full";
        draft.Type("a");
        draft.Save();
        Assert.False(draft.Saved);
        Assert.Equal("disk full", book.Problem);
        Assert.Equal("a", book.Text("TSR_MT01"));

        // Another trial, another page or the end of the app tries again, though nothing was typed since.
        error = null;
        draft.Save();
        Assert.Equal(2, saves.Count);
        Assert.Null(book.Problem);
        Assert.True(draft.Saved);
        draft.Save();
        Assert.Equal(2, saves.Count);
    }

    // The other field saved this trial's note: this one reads it and writes nothing.
    [Fact] public void Read_GivesWhatAnotherFieldSaved()
    {
        draft.Open("RES_MT01");
        book.Set("RES_MT01", "Three exits.");
        saves.Clear();
        Assert.Equal("Three exits.", draft.Read());
        Assert.False(draft.Saved);
        draft.Save();
        Assert.Empty(saves);
    }

    // A trial no note can be kept for: the field says so and never that it is saved, whatever the file does meanwhile.
    [Fact] public void ATrialNoNoteCanBeKeptFor_IsNeverSaved()
    {
        draft.Open("RES\nMT01");
        Assert.Null(draft.Problem);
        draft.Type("a");
        draft.Save();
        Assert.False(draft.Saved);
        Assert.Equal(WindowText.NoteTrialUnfit, draft.Problem);
        error = "disk full";
        book.Set("RES_MT01", "Three exits.");
        Assert.Equal("disk full", draft.Problem);
        error = null;
        draft.Save();
        Assert.False(draft.Saved);
        Assert.Equal(WindowText.NoteTrialUnfit, draft.Problem);
        draft.Open("TSR_MT01");
        Assert.Null(draft.Problem);
    }

    [Fact] public void WithoutATrial_NothingIsKept()
    {
        draft.Type("a");
        Assert.Null(draft.Left);
        clock += 500;
        Assert.False(draft.Tick());
        draft.Save();
        Assert.Empty(saves);
    }
}
