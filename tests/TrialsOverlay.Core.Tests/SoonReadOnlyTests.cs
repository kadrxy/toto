using System.Collections.Immutable;

namespace TrialsOverlay.Core.Tests;

// The final fix wave of spec 2026-12-22-season8-trials (ruling 1(b)): a Soon trial in a run with a real seed whose (trial, seed) has a
// stored code (own or community) shows that code read-only; with no code for the seed, or with no seed, it keeps the soon panel. A
// no-code trial always shows the panel. One rule (PuzzleCatalog.ReadOnlyCode / ShowsPanel / HasEntry) that the strip, the island, quick
// entry and the REF go through.
[Collection("Language")]
public class SoonReadOnlyTests
{
    static readonly DateTime T0 = new(2026, 12, 23, 20, 0, 0);
    static readonly NetworkInfo Net = new("eu-central-1", 56);
    static readonly DateTimeOffset At = new(2026, 12, 23, 19, 0, 0, TimeSpan.Zero);
    static AnswerEntry E(string trial, string seed, string code) => new(trial, seed, code, null, At);

    // Locksock The Warden's archive shape (seed 8008 -> 4601), an own code under 396396, a seedless own code, and a no-code trial's old code.
    static readonly AnswerEntry Own = E("PF_Trial", "396396", "Taç 1, Kupa 5");
    static readonly AnswerEntry Seedless = E("PF_Trial", "", "1234");
    static readonly AnswerEntry NoCodeOld = E("ORS_MT01", "296296", "Taç 1");
    static readonly AnswerEntry Murder = E("RES_MT01", "296296", "266");
    static readonly AnswerTable Table = AnswerTable.Empty.Put(Own).Put(Seedless).Put(NoCodeOld).Put(Murder).Put(E("ZZ_MT01", "5005", "ABC"));

    static AnswerStore CommunityStore()
    {
        var store = new AnswerStore(AnswerTable.Empty, _ => null);
        store.SetCommunity(CommunityCodes.Create("v", new (AnswerEntry, CodeMeta?)[]
        {
            (E("PF_Trial", "8008", "4601"), new CodeMeta(new PlayerCard("Rook", 5, 0, 23), 2, 1, CodeVote.None)),
        }));
        return store;
    }

    static TrialState Run(string trial, string? seed) =>
        new(true, trial, "Hard", seed, T0.AddMinutes(-2), null, ImmutableList<string>.Empty, RunStart: T0.AddMinutes(-3));

    static LastTrial Ended(string trial, string? seed) => new(Run(trial, seed) with { EndedAt = T0.AddMinutes(-1) }, Net);

    [Fact]
    public void ReadOnlyCode_SoonWithARealSeedAndAStoredCode_IsThatCode()
    {
        Assert.Equal(Own, PuzzleCatalog.ReadOnlyCode("PF_Trial", "396396", Table));
        Assert.Equal(Own, PuzzleCatalog.ReadOnlyCode("pf_trial", "396396", Table));
        // A community code counts as stored: the store's table is the community overlaid by the own codes.
        Assert.Equal("4601", PuzzleCatalog.ReadOnlyCode("PF_Trial", "8008", CommunityStore().Table)?.Code);
        // An id the catalog does not know is Soon too.
        Assert.Equal("ABC", PuzzleCatalog.ReadOnlyCode("ZZ_MT01", "5005", Table)?.Code);
    }

    [Theory]
    [InlineData("PF_Trial", "8008")]     // no code stored for this seed
    [InlineData("PF_Trial", null)]       // a seedless run: its seedless entry never shows
    [InlineData("PF_Trial", "")]
    [InlineData("PF_Trial", "123456")]   // not a real seed (not n x 1001)
    [InlineData("ORS_MT01", "296296")]   // a no-code trial: its old code stays hidden
    [InlineData("RES_MT01", "296296")]   // a designed trial shows its code with its own entry, not read-only
    public void ReadOnlyCode_EverywhereElse_IsNull(string trial, string? seed)
    {
        var table = Table.Put(E("PF_Trial", "123456", "9999"));
        Assert.Null(PuzzleCatalog.ReadOnlyCode(trial, seed, table));
    }

    [Fact]
    public void ShowsPanel_NoneAlways_SoonUnlessReadOnly_DesignedNever()
    {
        Assert.True(PuzzleCatalog.ShowsPanel("ORS_MT01", "296296", Table));
        Assert.True(PuzzleCatalog.ShowsPanel("ORS_MT01", null, Table));
        Assert.False(PuzzleCatalog.ShowsPanel("PF_Trial", "396396", Table));
        Assert.True(PuzzleCatalog.ShowsPanel("PF_Trial", "8008", Table));
        Assert.True(PuzzleCatalog.ShowsPanel("PF_Trial", null, Table));
        Assert.True(PuzzleCatalog.ShowsPanel("CH_Trial", "396396", Table));
        Assert.False(PuzzleCatalog.ShowsPanel("RES_MT01", "296296", Table));
        Assert.False(PuzzleCatalog.ShowsPanel("RES_MT01", "555555", AnswerTable.Empty));
        Assert.False(PuzzleCatalog.ShowsPanel("RES_MT01", null, AnswerTable.Empty));
    }

    [Fact]
    public void HasEntry_OnlyTheEightDesignedTrials()
    {
        Assert.Equal(new[] { "RES_MT01", "MHS_MT01", "CHJ_MT02", "FPI_MT01", "FPI_MT02", "MH_Trial", "TSR_MT01", "PFC_MT01" }.OrderBy(i => i, StringComparer.Ordinal),
            TrialCatalog.Ids.Where(PuzzleCatalog.HasEntry).OrderBy(i => i, StringComparer.Ordinal));
        Assert.False(PuzzleCatalog.HasEntry("ZZ_MT01"));
        Assert.True(PuzzleCatalog.HasEntry("res_mt01"));
    }

    // The Son imtihan strip: a seeded Soon last trial with a stored code shows its code line as for a known code.
    [Fact]
    public void Strip_SoonWithAStoredCode_ShowsTheCodeLine()
    {
        Assert.Equal("Şifre: Taç 1, Kupa 5", LastTrialLine.For(Ended("PF_Trial", "396396"), Table, T0).CodeLine);
        Assert.Equal("Şifre: 4601", LastTrialLine.For(Ended("PF_Trial", "8008"), CommunityStore().Table, T0).CodeLine);
        Assert.Equal("Paylaşılacak bilgi yok", LastTrialLine.For(Ended("PF_Trial", "8008"), Table, T0).CodeLine);
        Assert.Equal("Paylaşılacak bilgi yok", LastTrialLine.For(Ended("ORS_MT01", "296296"), Table, T0).CodeLine);
        // Seedless: the title alone, even with the run's own seedless entry.
        var seedless = LastTrialLine.For(Ended("PF_Trial", null), Table, T0, Seedless);
        Assert.Equal((TrialCatalog.TrialName("PF_Trial"), (string?)null), (seedless.Summary, seedless.CodeLine));
    }

    // The island's lobby chip follows the strip.
    [Fact]
    public void LobbyChip_SoonWithAStoredCode_IsSaved()
    {
        IslandModel? Lobby(LastTrial last, AnswerTable table, AnswerEntry? own = null) =>
            IslandView.For(new IslandInput(TrialState.Inactive, Net, last, T0, null, table) { LastRunEntry = own });
        Assert.Equal("kayıtlı", Lobby(Ended("PF_Trial", "396396"), Table)!.SavedChip);
        Assert.Equal("kayıtlı", Lobby(Ended("PF_Trial", "8008"), CommunityStore().Table)!.SavedChip);
        Assert.Null(Lobby(Ended("PF_Trial", "8008"), Table)!.SavedChip);
        Assert.Null(Lobby(Ended("ORS_MT01", "296296"), Table)!.SavedChip);
        Assert.Null(Lobby(Ended("PF_Trial", null), Table, Seedless)!.SavedChip);
    }

    // The island draws a read-only code as a known raw code: the code line as text, never tiles, never quick entry.
    [Fact]
    public void Island_ReadOnlyCode_IsAKnownRawCode()
    {
        var s = Run("PF_Trial", "8008");
        var snap = new CodeSnapshot(s.RunKey, "PF_Trial", "8008", false, null, "4601", null);
        var found = IslandView.For(new IslandInput(s, Net, null, T0, snap, CommunityStore().Table))!;
        Assert.Equal((IslandKind.Found, "4601", (IReadOnlyList<IslandTile>?)null, (string?)null), (found.Kind, found.CodeText, found.Tiles, found.OpenKey));
        var folded = IslandView.For(new IslandInput(s, Net, null, T0, snap, CommunityStore().Table) { Folded = true })!;
        Assert.Equal((IslandKind.Compact, "4601"), (folded.Kind, folded.CodeText));
        Assert.Null(QuickRules.Eligible(s, snap, null));
        Assert.False(QuickRules.TypesAlone("PF_Trial"));
        Assert.Empty(IslandKeys.ModeKeys(QuickKind.Code, "PF_Trial"));
    }

    // No REF for a trial without an entry, read-only code or not.
    [Fact]
    public void TakesRef_NeverForATrialWithoutAnEntry()
    {
        var seedless = Run("PF_Trial", null);
        Assert.False(TrialCard.TakesRef(seedless));
        Assert.False(TrialCard.TakesRef(seedless with { EndedAt = T0 }));
        Assert.Null(QuickRules.Eligible(seedless with { EndedAt = T0 }, null, null));
        Assert.Null(QuickRules.Eligible(TrialState.Inactive, null, Ended("PF_Trial", null)));
        Assert.True(TrialCard.TakesRef(Run("RES_MT01", null)));
        Assert.True(TrialCard.TakesRef(Run("PFC_MT01", null)));
    }
}
