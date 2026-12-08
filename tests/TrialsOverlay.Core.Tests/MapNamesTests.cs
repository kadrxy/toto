using System.Globalization;
using System.Text;
using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

/// <summary>Map names per language: the locale file's root <c>maps</c> group (by map code), then the English name.</summary>
[Collection("Language")]
public class MapNamesTests
{
    static byte[] J(string json) => Encoding.UTF8.GetBytes(json.Replace('\'', '"'));

    const string Head = "{'meta':{'language':'Türkçe','translators':[]},'app':{}";

    [Fact]
    public void Parse_reads_the_root_maps_group()
    {
        var data = LocaleFile.Parse(J(Head + ",'maps':{'SR':'BANLİYÖLER','AE':null}}"));
        Assert.NotNull(data);
        Assert.Equal("BANLİYÖLER", data.Maps["SR"]);
        Assert.False(data.Maps.ContainsKey("AE"));
    }

    [Fact]
    public void Parse_without_maps_has_none() => Assert.Empty(LocaleFile.Parse(J(Head + "}"))!.Maps);

    [Theory]
    [InlineData(",'maps':{'SR':5}}")]
    [InlineData(",'maps':['BANLİYÖLER']}")]
    [InlineData(",'maps':'BANLİYÖLER'}")]
    public void Parse_a_bad_maps_group_fails_the_file(string tail) => Assert.Null(LocaleFile.Parse(J(Head + tail)));

    static StringTable Table(string? selectedMap, string? englishMap)
    {
        static LocaleData Data(string? name) => new("x", Array.Empty<string>(), new Dictionary<string, string>(),
            new Dictionary<string, string>(), new Dictionary<string, string>())
        {
            Maps = name is null ? new Dictionary<string, string>() : new Dictionary<string, string> { ["SR"] = name },
        };
        return StringTable.Build(Locales.Turkish, Data(selectedMap), Data(englishMap));
    }

    [Fact]
    public void Map_selected_then_english_file_then_null()
    {
        Assert.Equal("BANLİYÖLER", Table("BANLİYÖLER", "SUBURBS").Map("SR"));
        Assert.Equal("SUBURBS", Table(null, "SUBURBS").Map("SR"));
        Assert.Equal("SUBURBS", Table("  ", "SUBURBS").Map("SR"));
        Assert.Null(Table(null, null).Map("SR"));
    }

    static T With<T>(StringTable table, Func<T> read)
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(table);
            return read();
        }
        finally { Strings.Use(previous); }
    }

    [Fact]
    public void For_follows_the_active_language_and_any_id_case()
    {
        var turkish = Table("BANLİYÖLER", null);
        Assert.Equal("BANLİYÖLER", With(turkish, () => MapNames.For("SRR_MT01")));
        Assert.Equal("BANLİYÖLER", With(turkish, () => MapNames.For("sr_trial")));
        Assert.Equal("RESORT", With(turkish, () => MapNames.For("RES_MT01")));
        Assert.Null(With(turkish, () => MapNames.For("ZZ_MT01")));
        Assert.Null(With(turkish, () => MapNames.For("S")));
        Assert.Equal("SUBURB", With(StringTable.EnglishOnly, () => MapNames.For("SRR_MT01")));
    }

    [Fact]
    public void Codes_cover_every_catalog_trial()
    {
        Assert.Equal(13, MapNames.Codes.Count);
        Assert.All(TrialCatalog.Ids, id => Assert.Contains(id[..2].ToUpperInvariant(), MapNames.Codes));
    }

    // The views upper-case the name with the invariant culture (a dotless I for a Turkish i), so the file keeps it upper case.
    [Fact]
    public void Turkish_file_names_every_map_in_upper_case_and_nothing_else()
    {
        var maps = TestLanguage.Load(Locales.Turkish)!.Maps;
        Assert.Equal(MapNames.Codes.OrderBy(c => c, StringComparer.Ordinal), maps.Keys.OrderBy(c => c, StringComparer.Ordinal));
        var turkish = CultureInfo.GetCultureInfo("tr-TR");
        Assert.All(maps.Values, name => Assert.Equal(name.ToUpper(turkish), name));
        Assert.All(maps.Values, name => Assert.Equal(name, name.ToUpperInvariant()));
        Assert.Equal("BANLİYÖLER", maps["SR"]);
        Assert.Equal("TATİL YERİ", maps["RE"]);
    }

    [Fact]
    public void Other_files_name_only_known_maps()
    {
        foreach (var id in Locales.All)
        {
            var data = TestLanguage.Load(id);
            Assert.NotNull(data);
            Assert.All(data.Maps.Keys, key => Assert.Contains(key, MapNames.Codes));
        }
    }
}
