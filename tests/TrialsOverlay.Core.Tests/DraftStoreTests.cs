using TrialsOverlay.Core;

namespace TrialsOverlay.Core.Tests;

public class DraftStoreTests
{
    static readonly DateTimeOffset T0 = new(2026, 12, 7, 9, 39, 11, 347, TimeSpan.Zero);

    [Fact]
    public void Put_CallsSave_WithNewTable()
    {
        var saved = new List<DraftTable>();
        var store = new DraftStore(DraftTable.Empty, t => { saved.Add(t); return null; });
        store.Put("RES_MT01|296296", "16_", T0);
        Assert.Same(store.Table, Assert.Single(saved));
        Assert.Equal("16_", store.Find("RES_MT01|296296"));

        store.Put("RES_MT01|296296", "16_", T0.AddSeconds(1)); // unchanged: no write
        store.Put(null, "1__", T0);                              // a null run key never has a draft
        store.Remove("TSR_MT01|123123");                         // nothing to remove
        Assert.Single(saved);

        store.Remove("RES_MT01|296296");
        Assert.Equal(2, saved.Count);
        Assert.Same(store.Table, saved[1]);
        Assert.Null(store.Find("RES_MT01|296296"));
    }

    [Fact]
    public void SaveError_KeepsNewTable()
    {
        var calls = 0;
        var store = new DraftStore(DraftTable.Empty, _ => { calls++; return "disk dolu"; });
        store.Put("RES_MT01|296296", "16_", T0);
        Assert.Equal(1, calls);
        Assert.Equal("16_", store.Find("RES_MT01|296296"));
        store.Put("RES_MT01|296296", "166", T0);
        Assert.Equal(2, calls);
        Assert.Equal("166", store.Find("RES_MT01|296296"));
    }

    [Fact]
    public void Initial_TableIsKept()
    {
        var initial = DraftTable.Empty.Put("A|1", "1__", T0);
        var store = new DraftStore(initial, _ => null);
        Assert.Same(initial, store.Table);
        Assert.Equal("1__", store.Find("A|1"));
    }
}
