using TrialsOverlay.Core;

namespace TrialsOverlay.Core.Tests;

public class BroadcastNotesTests
{
    static BroadcastNotes Of(params object[] presses)
    {
        var n = new BroadcastNotes();
        foreach (var p in presses)
        {
            if (p is char c) n.PressLetter(c);
            else n.PressNumber((int)p);
        }
        return n;
    }

    static string Show(BroadcastNotes n) =>
        string.Join(' ', n.Entries.Select(s => (s.Letter?.ToString() ?? "_") + (s.Number is { } v ? v.ToString("00") : "__")));

    [Fact]
    public void LetterThenNumber_MakesPair_AsBefore()
    {
        var n = Of('C', 1);
        Assert.Equal("C01", Show(n));
    }

    [Fact]
    public void NumberFirst_ThenLetterOfItsRow_CompletesIt()
    {
        var n = Of(14, 'I');
        Assert.Equal("I14", Show(n));
    }

    [Fact]
    public void TwoNumbers_ThenLetters_MatchByRow()
    {
        var n = Of(14, 22, 'K', 'F');
        Assert.Equal("F14 K22", Show(n));
    }

    [Fact]
    public void LetterOfOtherRow_StartsNewSlot()
    {
        var n = Of(14, 'K');
        Assert.Equal("_14 K__", Show(n));
    }

    [Fact]
    public void ThreeComplete_CodeInSlotOrder()
    {
        var n = Of(14, 'C', 1, 'I', 'L', 25);
        Assert.Equal("I14 C01 L25", Show(n));
        Assert.Equal("I14 C01 L25", n.Code);
        var m = Of('C', 1, 'I', 14, 'L');
        Assert.Null(m.Code);
    }

    [Fact]
    public void PressUsedKey_RemovesThatPart()
    {
        var n = Of('C', 1, 14);
        Assert.True(n.PressNumber(14));
        Assert.Equal("C01", Show(n));
        Assert.True(n.PressLetter('C'));
        Assert.Equal("_01", Show(n));
        Assert.True(n.PressNumber(1));
        Assert.Empty(n.Entries);
    }

    [Fact]
    public void Backspace_UndoesLastPart()
    {
        var n = Of('C', 1, 14);
        Assert.True(n.Backspace());
        Assert.Equal("C01", Show(n));
        Assert.True(n.Backspace());
        Assert.Equal("C__", Show(n));
        Assert.True(n.Backspace());
        Assert.Empty(n.Entries);
        Assert.False(n.Backspace());
        // history follows toggles
        var m = Of('C', 1, 14);
        m.PressNumber(1);
        m.Backspace();
        Assert.Equal("C__", Show(m));
    }

    [Fact]
    public void FourthSlot_Ignored_AndDimmed()
    {
        var n = Of('A', 1, 'F', 11, 'K', 21);
        Assert.False(n.CanPress(true, 'B'));
        Assert.False(n.CanPress(false, 2));
        Assert.False(n.PressLetter('B'));
        Assert.False(n.PressNumber(2));
        Assert.Equal(3, n.Entries.Count);
        Assert.True(n.CanPress(true, 'A'));
        Assert.True(n.CanPress(false, 1));
        // three slots with an open one: a key that fits an open slot is not dimmed, one that does not is
        var m = Of('A', 'F', 'K');
        Assert.True(m.CanPress(false, 3));
        Assert.False(m.CanPress(true, 'B'));
    }

    [Fact]
    public void Column_UsesLatestOpenLetter()
    {
        var n = new BroadcastNotes();
        Assert.False(n.PressColumn(1));
        n.PressLetter('C');
        Assert.True(n.PressColumn(1));
        Assert.Equal("C01", Show(n));
        Assert.False(n.PressColumn(1));
        n.PressLetter('A');
        n.PressLetter('K');
        Assert.True(n.PressColumn(5));
        Assert.Equal("C01 A__ K25", Show(n));
    }

    [Fact]
    public void Load_ParsedCode_ThreeCompleteSlots()
    {
        var n = new BroadcastNotes();
        Assert.True(n.Load("C01 I14 L25"));
        Assert.Equal("C01 I14 L25", n.Code);
        Assert.False(n.Load("C01 I14 L25"));
        Assert.True(n.Backspace());
        Assert.Equal("C01 I14 L__", Show(n));
    }

    [Fact]
    public void Load_Invalid_Empty()
    {
        var n = Of('C', 1);
        Assert.True(n.Load("garbage"));
        Assert.Empty(n.Entries);
        Assert.False(n.Load(null));
        Assert.True(Of('C').Clear());
    }

    [Fact]
    public void Draft_SlotsInEntryOrder_NullWhenEmpty()
    {
        Assert.Null(new BroadcastNotes().Draft);
        Assert.Equal("_14 K__", Of(14, 'K').Draft);
        Assert.Equal("F14 K22 C__", Of(14, 22, 'K', 'F', 'C').Draft);
    }

    [Fact]
    public void LoadDraft_SlotsInOrder_HistoryLetterThenNumber()
    {
        var n = new BroadcastNotes();
        Assert.True(n.LoadDraft("F14 K22 C__"));
        Assert.Equal("F14 K22 C__", Show(n));
        Assert.Equal("F14 K22 C__", n.Draft);
        Assert.Equal(2, n.CursorSlot);
        Assert.False(n.LoadDraft("F14 K22 C__"));
        // The undo history is each slot's letter, then its number, slot by slot: C, then 22, then K, then 14, then F.
        Assert.True(n.Backspace());
        Assert.Equal("F14 K22", Show(n));
        Assert.True(n.Backspace());
        Assert.Equal("F14 K__", Show(n));
        Assert.True(n.Backspace());
        Assert.Equal("F14", Show(n));
        Assert.True(n.Backspace());
        Assert.Equal("F__", Show(n));
        // A loaded draft completes like a typed one.
        var m = new BroadcastNotes();
        m.LoadDraft("_14 K__");
        m.PressLetter('I');
        m.PressColumn(2);
        m.PressLetter('A');
        m.PressNumber(1);
        Assert.Equal("I14 K22 A01", m.Code);
    }

    [Fact]
    public void LoadDraft_InvalidOrNull_Empty()
    {
        var n = Of('C', 1);
        Assert.True(n.LoadDraft("A14"));
        Assert.Empty(n.Entries);
        Assert.False(n.LoadDraft(null));
        Assert.Null(n.Draft);
    }

    [Fact]
    public void CursorSlot_Rules()
    {
        var n = new BroadcastNotes();
        Assert.Equal(0, n.CursorSlot);
        n.PressNumber(14);
        Assert.Equal(0, n.CursorSlot);
        n.PressLetter('I');
        Assert.Equal(1, n.CursorSlot);
        n.PressLetter('A');
        n.PressNumber(21);
        Assert.Equal(1, n.CursorSlot);
        n.PressNumber(2);
        Assert.Equal(2, n.CursorSlot);
        n.PressLetter('K');
        Assert.Equal(-1, n.CursorSlot);
    }

    [Fact]
    public void IsUsed_And_CanPress_Reflect_State()
    {
        var n = Of('C', 14);
        Assert.True(n.IsUsed(true, 'C'));
        Assert.True(n.IsUsed(false, 14));
        Assert.False(n.IsUsed(false, 1));
        Assert.True(n.CanPress(false, 1));
    }
}
