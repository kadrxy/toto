namespace TrialsOverlay.Core.Tests;

public class SlotCursorTests
{
    static SlotCursor<string?> Four(params string?[] values)
    {
        var cursor = new SlotCursor<string?>(4);
        if (values.Length > 0) cursor.Load(values);
        return cursor;
    }

    [Fact] public void New_AllEmpty_FirstActive()
    {
        var cursor = new SlotCursor<int?>(3);
        Assert.Equal(3, cursor.Count);
        Assert.Equal(0, cursor.Active);
        Assert.Equal(new int?[] { null, null, null }, cursor.Values);
        Assert.False(cursor.IsComplete);
    }

    [Fact] public void Put_SetsActive_MovesToNextEmpty()
    {
        var cursor = new SlotCursor<int?>(3);
        cursor.Put(4);
        Assert.Equal(new int?[] { 4, null, null }, cursor.Values);
        Assert.Equal(1, cursor.Active);
    }

    [Fact] public void Put_WrapsToFirstEmpty()
    {
        var cursor = Four(null, null, "a", null);
        cursor.Select(3);
        cursor.Put("b");
        Assert.Equal(0, cursor.Active);
        cursor.Put("c");
        Assert.Equal(1, cursor.Active);
    }

    [Fact] public void Put_SkipsFilledSlots()
    {
        var cursor = Four(null, "a", "b", null);
        cursor.Put("c");
        Assert.Equal(3, cursor.Active);
    }

    [Fact] public void Put_LastEmpty_StaysAndCompletes()
    {
        var cursor = Four("a", "b", "c", null);
        Assert.Equal(3, cursor.Active);
        cursor.Put("d");
        Assert.Equal(3, cursor.Active);
        Assert.True(cursor.IsComplete);
    }

    [Fact] public void Put_OnFullCode_ReplacesAndStays()
    {
        var cursor = Four("a", "b", "c", "d");
        cursor.Select(1);
        cursor.Put("x");
        Assert.Equal(new[] { "a", "x", "c", "d" }, cursor.Values);
        Assert.Equal(1, cursor.Active);
    }

    [Fact] public void Backspace_SetActive_ClearsItAndStays()
    {
        var cursor = Four("a", "b", "c", "d");
        cursor.Select(2);
        Assert.True(cursor.Backspace());
        Assert.Equal(new[] { "a", "b", null, "d" }, cursor.Values);
        Assert.Equal(2, cursor.Active);
    }

    [Fact] public void Backspace_EmptyActive_ClearsPreviousFilledAndMovesThere()
    {
        var cursor = Four("a", null, null, null);
        cursor.Select(3);
        Assert.True(cursor.Backspace());
        Assert.Equal(new string?[] { null, null, null, null }, cursor.Values);
        Assert.Equal(0, cursor.Active);
    }

    [Fact] public void Backspace_AfterPut_ClearsWhatWasJustPut()
    {
        var cursor = new SlotCursor<int?>(3);
        cursor.Put(4);
        cursor.Put(7);
        Assert.Equal(2, cursor.Active);
        Assert.True(cursor.Backspace());
        Assert.Equal(new int?[] { 4, null, null }, cursor.Values);
        Assert.Equal(1, cursor.Active);
    }

    [Fact] public void Backspace_AtSlotZeroEmpty_DoesNothing()
    {
        var cursor = Four(null, null, null, "d");
        Assert.Equal(0, cursor.Active);
        Assert.False(cursor.Backspace());
        Assert.Equal(new string?[] { null, null, null, "d" }, cursor.Values);
        Assert.Equal(0, cursor.Active);
    }

    [Fact] public void Backspace_NothingFilledBefore_DoesNotWrap()
    {
        var cursor = Four(null, null, null, "d");
        cursor.Select(2);
        Assert.False(cursor.Backspace());
        Assert.Equal(2, cursor.Active);
        Assert.Equal("d", cursor.Values[3]);
    }

    [Fact] public void Select_MovesActive_OutOfRangeIgnored()
    {
        var cursor = Four();
        cursor.Select(2);
        Assert.Equal(2, cursor.Active);
        cursor.Select(-1);
        cursor.Select(4);
        Assert.Equal(2, cursor.Active);
    }

    [Fact] public void Load_ActiveIsFirstEmpty()
    {
        var cursor = Four();
        cursor.Select(3);
        cursor.Load(new[] { "a", null, "c", null });
        Assert.Equal(1, cursor.Active);
    }

    [Fact] public void Load_Full_ActiveIsFirst()
    {
        var cursor = Four();
        cursor.Select(3);
        cursor.Load(new[] { "a", "b", "c", "d" });
        Assert.Equal(0, cursor.Active);
        Assert.True(cursor.IsComplete);
    }

    [Fact] public void Load_Null_EmptiesAll()
    {
        var cursor = Four("a", "b", "c", "d");
        cursor.Select(2);
        Assert.True(cursor.Load(null));
        Assert.Equal(new string?[] { null, null, null, null }, cursor.Values);
        Assert.Equal(0, cursor.Active);
        Assert.False(cursor.IsComplete);
    }

    [Fact] public void Load_ReportsWhetherTheValuesChanged()
    {
        var cursor = Four();
        Assert.False(cursor.Load(null));
        Assert.True(cursor.Load(new[] { "a", "b", "c", "d" }));
        Assert.False(cursor.Load(new[] { "a", "b", "c", "d" }));
        Assert.True(cursor.Load(new[] { "a", "b", "c", "x" }));
    }

    [Fact] public void Load_WrongCount_Throws() =>
        Assert.Throws<ArgumentException>(() => Four().Load(new[] { "a", "b" }));

    [Fact] public void Values_IsACopy()
    {
        var cursor = Four();
        var before = cursor.Values;
        cursor.Put("a");
        Assert.Null(before[0]);
    }

    // A slot can be filled without being complete (Win the Truth: room, sign and digit): Put moves on only once the
    // active slot is complete, and the next slot is the next incomplete one; Backspace still clears any filled slot.
    [Fact] public void CustomComplete_MovesOnlyWhenComplete()
    {
        var cursor = new SlotCursor<string?>(3, v => v is { Length: 3 });
        cursor.Put("ab");
        Assert.Equal(0, cursor.Active);
        cursor.Put("abc");
        Assert.Equal(1, cursor.Active);
        cursor.Put("x");
        Assert.Equal(1, cursor.Active);
        Assert.False(cursor.IsComplete);
        cursor.Select(2);
        Assert.True(cursor.Backspace());
        Assert.Equal(new[] { "abc", null, null }, cursor.Values);
        Assert.Equal(1, cursor.Active);
    }

    [Fact] public void CustomComplete_LoadActivatesFirstIncomplete()
    {
        var cursor = new SlotCursor<string?>(3, v => v is { Length: 3 });
        cursor.Load(new[] { "abc", "a", null });
        Assert.Equal(1, cursor.Active);
    }

    // Win the Truth: selecting a round makes its first incomplete slot active, else its first slot; nothing is changed.
    [Fact] public void SelectFirstIncomplete_ActivatesFirstIncomplete()
    {
        var cursor = new SlotCursor<string?>(4, v => v is { Length: 3 });
        cursor.Load(new[] { "abc", "a", null, "def" });
        cursor.Select(3);
        cursor.SelectFirstIncomplete();
        Assert.Equal(1, cursor.Active);
        Assert.Equal(new[] { "abc", "a", null, "def" }, cursor.Values);
    }

    [Fact] public void SelectFirstIncomplete_AllComplete_ActivatesFirst()
    {
        var cursor = Four("a", "b", "c", "d");
        cursor.Select(2);
        cursor.SelectFirstIncomplete();
        Assert.Equal(0, cursor.Active);
    }

    [Fact] public void NonNullableSlotType_Throws() => Assert.Throws<ArgumentException>(() => new SlotCursor<int>(3));

    [Fact] public void NoSlots_Throws() => Assert.Throws<ArgumentOutOfRangeException>(() => new SlotCursor<int?>(0));
}
