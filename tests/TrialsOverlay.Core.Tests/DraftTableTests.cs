using TrialsOverlay.Core;

namespace TrialsOverlay.Core.Tests;

public class DraftTableTests
{
    static readonly DateTimeOffset T0 = new(2026, 12, 7, 9, 39, 11, 347, TimeSpan.Zero);

    static DateTimeOffset At(int minutes) => T0.AddMinutes(minutes);

    static string[] Keys(DraftTable table) => table.Entries.Select(e => e.Key).ToArray();

    [Fact]
    public void Put_NewestFirst()
    {
        var table = DraftTable.Empty
            .Put("RES_MT01|296296", "16_", At(0))
            .Put("TSR_MT01|123123", "_14 K__", At(1))
            .Put("FPI_MT01|88088", "moon _ _ _", At(2));
        Assert.Equal(new[] { "FPI_MT01|88088", "TSR_MT01|123123", "RES_MT01|296296" }, Keys(table));
        Assert.Equal("16_", table.Find("RES_MT01|296296"));
        Assert.Equal(new DraftEntry("FPI_MT01|88088", "moon _ _ _", At(2)), table.Entries[0]);
        Assert.Null(table.Find("RES_MT01|978978"));
        Assert.Null(table.Find(null));
    }

    [Fact]
    public void Put_SameKey_MovesToFront()
    {
        var table = DraftTable.Empty
            .Put("A|1", "1__", At(0))
            .Put("B|2", "2__", At(1))
            .Put("A|1", "12_", At(2));
        Assert.Equal(new[] { "A|1", "B|2" }, Keys(table));
        Assert.Equal("12_", table.Find("A|1"));
        Assert.Equal(At(2), table.Entries[0].At);
    }

    [Fact]
    public void Put_SameDraftAtFront_ChangesNothing()
    {
        var table = DraftTable.Empty.Put("A|1", "1__", At(0));
        Assert.Same(table, table.Put("A|1", "1__", At(5)));
    }

    [Theory, InlineData(null), InlineData(""), InlineData("   ")]
    public void Put_NullOrBlank_Removes(string? draft)
    {
        var table = DraftTable.Empty.Put("A|1", "1__", At(0)).Put("B|2", "2__", At(1));
        var after = table.Put("A|1", draft, At(2));
        Assert.Equal(new[] { "B|2" }, Keys(after));
        Assert.Null(after.Find("A|1"));
        // Nothing to remove: the same table.
        Assert.Same(after, after.Put("C|3", draft, At(3)));
    }

    [Fact]
    public void Put_NullKey_NeverHasADraft()
    {
        var table = DraftTable.Empty.Put("A|1", "1__", At(0));
        Assert.Same(table, table.Put(null, "16_", At(1)));
        Assert.Same(table, table.Remove(null));
    }

    [Fact]
    public void Put_21st_DropsOldest()
    {
        var table = DraftTable.Empty;
        for (var i = 0; i <= DraftTable.Max; i++) table = table.Put("K|" + i, "1__", At(i));
        Assert.Equal(20, DraftTable.Max);
        Assert.Equal(DraftTable.Max, table.Entries.Count);
        Assert.Equal("K|20", table.Entries[0].Key);
        Assert.Equal("K|1", table.Entries[^1].Key);
        Assert.Null(table.Find("K|0"));
    }

    [Fact]
    public void Remove_And_Clear()
    {
        var table = DraftTable.Empty.Put("A|1", "1__", At(0)).Put("B|2", "2__", At(1));
        var removed = table.Remove("A|1");
        Assert.Equal(new[] { "B|2" }, Keys(removed));
        Assert.Equal(new[] { "B|2", "A|1" }, Keys(table)); // immutable: the old table is unchanged
        Assert.Same(removed, removed.Remove("A|1"));
        Assert.Same(DraftTable.Empty, removed.Remove("B|2"));

        var saved = new List<DraftTable>();
        var store = new DraftStore(table, t => { saved.Add(t); return null; });
        store.Clear();
        Assert.Empty(store.Table.Entries);
        Assert.Single(saved);
        store.Clear();
        Assert.Single(saved); // already empty: nothing to write
    }

    [Fact]
    public void SeedlessRunKey_RoundTrips()
    {
        const string key = "RES_MT01|run:20261207T093911347";
        var table = DraftTable.Empty.Put(key, "16_", At(0)).Put("RES_MT01|run:20261207T100205010", "2__", At(1));
        Assert.Equal("16_", table.Find(key));
        var back = DraftFile.Parse(DraftFile.Serialize(table));
        Assert.Equal("16_", back.Find(key));
        Assert.Equal(Keys(table), Keys(back));
    }
}
