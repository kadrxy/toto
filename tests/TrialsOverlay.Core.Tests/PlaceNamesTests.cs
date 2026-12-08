using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

/// <summary>Place names stay English in every language (owner, 2026-12-08).</summary>
[Collection("Language")]
public class PlaceNamesTests
{
    [Fact]
    public void WindowText_Place_is_the_core_English_name()
    {
        var before = Strings.Current;
        try
        {
            Strings.Use(StringTable.EnglishOnly);
            Assert.Equal("Chem Co", WindowText.Place("ChemCo"));
            Assert.Equal("Nowhere", WindowText.Place("Nowhere"));
        }
        finally { Strings.Use(before); }
    }

    [Fact]
    public void Keys_are_unique_and_named()
    {
        Assert.Equal(new[] { "ShippingYard", "ChemCo", "TrainDepot" }, PlaceNames.Keys);
        Assert.Equal(PlaceNames.Keys.Count, PlaceNames.Keys.Select(k => k.ToLowerInvariant()).Distinct().Count());
        foreach (var k in PlaceNames.Keys) Assert.False(string.IsNullOrEmpty(PlaceNames.English(k)));
        Assert.Equal(PlaceNames.Keys, PlaceNames.ForTrial("mhs_mt01"));
        Assert.Empty(PlaceNames.ForTrial("RES_MT01"));
    }
}
