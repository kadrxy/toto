using System.Globalization;

namespace TrialsOverlay.Core.Tests;

public class CodeStatsTests
{
    static readonly DateTimeOffset At = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    static AnswerTable Table(params (string Trial, int Count)[] groups)
    {
        var table = AnswerTable.Empty;
        foreach (var (trial, count) in groups)
            for (var n = 0; n < count; n++)
                table = table.Put(new AnswerEntry(trial, $"{n}{n}", "123", null, At));
        return table;
    }

    [Fact]
    public void For_EmptyTable()
    {
        var s = CodeStats.For(AnswerTable.Empty);
        Assert.Equal(0, s.Total);
        Assert.Equal(8, s.CodeTrials);
        Assert.Equal(0, s.WithCodes);
        Assert.Empty(s.Rows);
        Assert.Equal(8, s.Missing.Count);
        Assert.Equal("FPI_MT01", s.Missing[0]);
        Assert.Equal("FPI_MT02", s.Missing[1]);
        Assert.Equal("CHJ_MT02", s.Missing[2]);
        Assert.Equal("TSR_MT01", s.Missing[^1]);
    }

    [Fact]
    public void For_SortsByCountThenCatalog()
    {
        var s = CodeStats.For(Table(("TSR_MT01", 3), ("RES_MT01", 3), ("FPI_MT01", 1)));
        Assert.Equal(new[] { "RES_MT01", "TSR_MT01", "FPI_MT01" }, s.Rows.Select(r => r.TrialId));
        Assert.Equal(3, s.WithCodes);
        Assert.Equal(5, s.Missing.Count);
        Assert.Equal("Cinayeti Çöz", s.Rows[0].Name);
        Assert.Equal(0.003, s.Rows[0].Share);
    }

    [Fact]
    public void For_GroupsIdsCaseInsensitively()
    {
        var table = AnswerTable.Empty
            .Put(new AnswerEntry("res_mt01", "11", "1", null, At))
            .Put(new AnswerEntry("RES_MT01", "22", "1", null, At));
        var s = CodeStats.For(table);
        var row = Assert.Single(s.Rows);
        Assert.Equal("RES_MT01", row.TrialId);
        Assert.Equal(2, row.Count);
    }

    [Fact]
    public void For_UnknownIdIsItsOwnRow()
    {
        var s = CodeStats.For(Table(("XYZ_MT09", 1), ("RES_MT01", 1)));
        Assert.Equal(new[] { "RES_MT01", "XYZ_MT09" }, s.Rows.Select(r => r.TrialId));
        Assert.Equal("XYZ_MT09", s.Rows[1].Name);
        Assert.Equal(1, s.WithCodes);
    }

    [Fact]
    public void For_UnknownIdAloneDoesNotCount()
    {
        var s = CodeStats.For(Table(("XYZ_MT09", 1)));
        Assert.Equal(0, s.WithCodes);
        Assert.Equal(8, s.Missing.Count);
    }

    [Fact]
    public void For_NoneTrialRowDoesNotCount()
    {
        var s = CodeStats.For(Table(("TSR_MT02", 1)));
        Assert.Single(s.Rows);
        Assert.Equal(0, s.WithCodes);
        Assert.Equal(8, s.Missing.Count);
    }

    [Fact]
    public void For_SoonTrialsAreNotCodeTrials()
    {
        var s = CodeStats.For(Table(("SRR_MT01", 1)));
        Assert.Equal(0, s.WithCodes);
        Assert.DoesNotContain("SR_Trial", s.Missing);
        Assert.DoesNotContain("SRR_MT01", s.Missing);
    }

    [Fact]
    public void For_DecoderTrialCounts()
    {
        var s = CodeStats.For(Table(("CHJ_MT02", 2)));
        Assert.Equal(8, s.CodeTrials);
        Assert.Equal(1, s.WithCodes);
        Assert.Equal("CHJ_MT02", s.Rows[0].TrialId);
    }

    // The owner's record (2026-12-24): a Win the Truth code saved with no seed, round 1 empty. "seed girilmese bile sen kaydet":
    // it is one code of its trial, so the trial has a row, leaves the missing list and the total counts it.
    [Fact]
    public void For_SeedlessCodeCounts()
    {
        var code = "4||Showroom.brushteeth.3 KitchenStorage.water.6 UpsideChurch.sharing.5 ChildDorm.book.1|WallOfEyes.dumbbells.8 CarrotStorage.sleep.2 SpaceStation.washhands.7 Storm.cleaning.4";
        var s = CodeStats.For(AnswerTable.Empty.Put(new AnswerEntry("FPI_MT02", "", code, null, At)));
        Assert.Equal(1, s.Total);
        var row = Assert.Single(s.Rows);
        Assert.Equal(("FPI_MT02", 1), (row.TrialId, row.Count));
        Assert.Equal(0.001, row.Share);
        Assert.Equal(1, s.WithCodes);
        Assert.DoesNotContain("FPI_MT02", s.Missing);
    }

    static AnswerEntry Entry(string trial, string seed, string code) => new(trial, seed, code, null, At);

    static AnswerTable Of(params AnswerEntry[] entries) => entries.Aggregate(AnswerTable.Empty, (t, e) => t.Put(e));

    // A stranger's code without a seed names none of the trial's 1000 seeds (L28).
    [Fact]
    public void For_CommunitySeedlessCode_IsNotCounted()
    {
        var s = CodeStats.For(Of(Entry("RES_MT01", "", "714")), AnswerTable.Empty);
        Assert.Equal(0, s.Total);
        Assert.Empty(s.Rows);
        Assert.Contains("RES_MT01", s.Missing);
    }

    [Fact]
    public void For_OwnSeedlessCode_Counts()
    {
        var own = Of(Entry("RES_MT01", "", "714"));
        var s = CodeStats.For(own, own);
        Assert.Equal(1, s.Total);
        Assert.DoesNotContain("RES_MT01", s.Missing);
    }

    [Fact]
    public void For_SeedlessEqualToASeededCode_CountsOnce()
    {
        var own = Of(Entry("TSR_MT01", "", "c01 i14 l25"));
        var table = Of(Entry("TSR_MT01", "215215", "C01 I14 L25"), Entry("TSR_MT01", "", "c01 i14 l25"));
        Assert.Equal(1, CodeStats.For(table, own).Total);
    }

    [Fact]
    public void For_SeedlessEqualToAnotherTrialsCode_Counts()
    {
        var own = Of(Entry("TSR_MT01", "", "714"));
        var table = Of(Entry("RES_MT01", "296296", "714"), Entry("TSR_MT01", "", "714"));
        Assert.Equal(2, CodeStats.For(table, own).Total);
    }

    [Fact]
    public void For_SeedlessUnderAnAliasOfTheTrial_CountsOnce()
    {
        var own = Of(Entry("res_mt01", "", "714"));
        var table = Of(Entry("RES_MT01", "296296", "714"), Entry("res_mt01", "", "714"));
        var s = CodeStats.For(table, own);
        Assert.Equal(1, s.Total);
        Assert.Equal(1, Assert.Single(s.Rows).Count);
    }

    [Fact]
    public void For_WithoutOwn_CountsEverySeedlessCode()
    {
        var s = CodeStats.For(Of(Entry("RES_MT01", "", "714"), Entry("RES_MT01", "", "266"), Entry("TSR_MT01", "", "C01 I14 L25")));
        Assert.Equal(3, s.Total);
    }

    [Fact]
    public void Share_CapsAtOne()
    {
        var s = CodeStats.For(Table(("RES_MT01", 1200)));
        Assert.Equal(1200, s.Rows[0].Count);
        Assert.Equal(1.0, s.Rows[0].Share);
    }

    [Theory]
    [InlineData(916, "tr-TR", "%91,6")]
    [InlineData(916, "en-US", "91.6%")]
    [InlineData(11, "tr-TR", "%1,1")]
    [InlineData(1200, "tr-TR", "%100,0")]
    public void PercentText_UsesCulture(int count, string culture, string expected) =>
        Assert.Equal(expected, CodeStats.PercentText(count, CultureInfo.GetCultureInfo(culture)));

    // Review N4 (R5): the ar culture's percent format carries the Arabic letter mark, an invisible format character the
    // bundled font draws as a box; the shown percent holds no format character in any language.
    [Fact]
    public void PercentText_Arabic_HasNoFormatCharacters()
    {
        foreach (var culture in new[] { CultureInfo.GetCultureInfo("ar-SA"), Locales.Culture("ar-SA") })
        {
            var text = CodeStats.PercentText(882, culture);
            Assert.DoesNotContain(text, c => char.GetUnicodeCategory(c) == UnicodeCategory.Format);
            Assert.StartsWith("88", text);
        }
    }

    [Fact]
    public void PercentText_EveryLanguage_HasNoFormatCharacters()
    {
        foreach (var id in Locales.All)
            Assert.DoesNotContain(CodeStats.PercentText(916, Locales.Culture(id)), c => char.GetUnicodeCategory(c) == UnicodeCategory.Format);
    }

    [Fact] public void CountText_IsDataText() => Assert.Equal("916 / 1000", CodeStats.CountText(916));
}
