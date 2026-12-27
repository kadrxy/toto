namespace TrialsOverlay.Core.Tests;

// The order of the Not defteri page's list.
public sealed class NoteOrderTests
{
    static readonly DateTimeOffset T = new(2026, 12, 28, 18, 0, 0, TimeSpan.Zero);
    static readonly string[] Game = ["A_01", "A_02", "B_01", "B_02"];

    static NoteBook Book(params (string Trial, int Minute)[] notes) =>
        new(notes.Select(n => new TrialNote(n.Trial, "x", T.AddMinutes(n.Minute))), _ => null);

    [Fact] public void WithoutNotes_TheGamesOrder() => Assert.Equal(Game, NoteOrder.Of(Game, Book(), null));

    [Fact] public void TrialsWithANoteFirst_TheNewestFirst() =>
        Assert.Equal(new[] { "B_01", "A_02", "A_01", "B_02" }, NoteOrder.Of(Game, Book(("A_02", 1), ("B_01", 2)), null));

    [Fact] public void NotesOfTheSameTime_InTheGamesOrder() =>
        Assert.Equal(new[] { "A_02", "B_02", "A_01", "B_01" }, NoteOrder.Of(Game, Book(("B_02", 1), ("A_02", 1)), null));

    [Fact] public void TheIdsCompareWithoutCase_AndKeepTheGamesSpelling() =>
        Assert.Equal(new[] { "B_01", "A_01", "A_02", "B_02" }, NoteOrder.Of(Game, Book(("b_01", 1)), "a_02"));

    // A trial the app does not know yet (a new one, a hunt) keeps its note in reach.
    [Fact] public void ANoteForAnUnknownTrial_IsInTheList() =>
        Assert.Equal(new[] { "NEW_01", "A_01", "A_02", "B_01", "B_02" }, NoteOrder.Of(Game, Book(("NEW_01", 1)), null));

    [Fact] public void AnUnknownTrialBeingPlayed_StandsBeforeTheOthers() =>
        Assert.Equal(new[] { "A_02", "NEW_01", "A_01", "B_01", "B_02" }, NoteOrder.Of(Game, Book(("A_02", 1)), "NEW_01"));

    [Fact] public void AnUnknownTrialBeingPlayed_WithANote_IsThereOnce() =>
        Assert.Equal(new[] { "NEW_01", "A_01", "A_02", "B_01", "B_02" }, NoteOrder.Of(Game, Book(("NEW_01", 1)), "new_01"));

    [Fact] public void AnIdNoNoteCanHave_IsLeftOut() => Assert.Equal(Game, NoteOrder.Of(Game, Book(), "NEW\n01"));

    [Fact] public void AnUnknownTrialOfAnyName_IsInTheList() => Assert.Contains("NEW-TRIAL 01", NoteOrder.Of(Game, Book(), "NEW-TRIAL 01"));

    [Fact] public void EveryTrialOfTheGame_IsInTheListOnce()
    {
        var order = NoteOrder.Of(TrialCatalog.Ids, Book(("RES_MT01", 1)), null);
        Assert.Equal(TrialCatalog.Ids.Count(), order.Count);
        Assert.Equal(order.Count, order.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal("RES_MT01", order[0], ignoreCase: true);
    }
}
