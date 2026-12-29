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
        Assert.Equal(15, MapNames.Codes.Count);
        Assert.Equal("HAVANA", MapNames.Codes.Last());
        Assert.All(TrialCatalog.Ids, id => Assert.Contains(id[..2].ToUpperInvariant(), MapNames.Codes));
    }

    [Fact]
    public void Season8_Maps()
    {
        Assert.Equal("BUNKER LABORATORY", With(StringTable.EnglishOnly, () => MapNames.For("BL_Trial")));
        Assert.Equal("PRISON FARM", With(StringTable.EnglishOnly, () => MapNames.For("PFC_MT01")));
        Assert.Equal("RESORT", With(StringTable.EnglishOnly, () => MapNames.For("RES_MT03")));
        Assert.Null(With(StringTable.EnglishOnly, () => MapNames.For("ZZ_MT01")));
        Assert.Equal("SIĞINAK LABORATUVARI", MapNames.For("BL_Trial"));
    }

    // Final fix wave, Minor 4: a map only for an id the catalog knows (any case) or an id shaped like a trial (upper-case letters, an
    // underscore, then Trial or MT and two digits); a level name or any other string that happens to start with a map code names none.
    [Theory]
    [InlineData("CH_MT09", "COURTHOUSE")]   // not in the catalog, shaped like a trial
    [InlineData("PF_Trial", "PRISON FARM")]
    [InlineData("pfc_mt01", "PRISON FARM")] // a catalog id in another case
    [InlineData("BL_Trial", "BUNKER LABORATORY")]
    [InlineData("SRR_MT07", "SUBURB")]
    [InlineData("DT_MT12", "DOWN TOWN")]
    public void For_a_catalog_or_trial_shaped_id_names_its_map(string id, string map) =>
        Assert.Equal(map, With(StringTable.EnglishOnly, () => MapNames.For(id)));

    // The owner, 2026-12-24: the level the log names release2_havana_hard (the id the game logs in place of a trial id there) is the
    // Malikane map (the name had been put on release2_congo by mistake on 2026-12-23). Any difficulty suffix, any case; the level code
    // HAVANA never matches a trial id's two-letter prefix.
    [Theory]
    [InlineData("release2_havana_hard")]
    [InlineData("release2_havana_easy")]
    [InlineData("Release2_Havana_Hard")]
    [InlineData("release2_havana")]
    [InlineData("release2_saigon_hard")]   // Malikane too (the owner, 2026-12-28)
    [InlineData("release2_morphogenic_hard")]   // the same stage in the log as Saigon
    [InlineData("Release2_Saigon")]
    public void For_a_mansion_level_names_the_mansion(string id)
    {
        Assert.Equal("MANSION", With(StringTable.EnglishOnly, () => MapNames.For(id)));
        Assert.Equal("MALİKÂNE", With(Turkish(), () => MapNames.For(id)));
    }

    [Theory]
    [InlineData("release2_havana_hard")]
    [InlineData("release2_havana_easy")]
    [InlineData("Release2_Havana_Hard")]
    [InlineData("release2_havana")]
    [InlineData("release2_saigon_hard")]
    [InlineData("release2_morphogenic_hard")]
    [InlineData("Release2_Saigon")]
    public void A_mansion_level_is_titled_the_mansion_and_a_Rebirth(string id)
    {
        Assert.Equal("Mansion · Rebirth", With(StringTable.EnglishOnly, () => TrialCatalog.TrialName(id)));
        Assert.Equal("Malikâne · Rebirth", With(Turkish(), () => TrialCatalog.TrialName(id)));
    }

    // The owner's match of 2026-12-26: the island showed PSB_hunt. The game's menu names the map and the mode (POLİS KARAKOLU, AV).
    [Theory]
    [InlineData("PSB_hunt", "Police Station · Hunt", "Polis Karakolu · Av", "photo_PS_Trial")]
    [InlineData("SMC_Hunt", "Shopping Mall · Hunt", "Alışveriş Merkezi · Av", "photo_SM_Trial")]
    [InlineData("ORS_Hunt", "Orphanage · Hunt", "Yetimhane · Av", "photo_OR_Trial")]
    [InlineData("TFS_Hunt", "Toy Factory · Hunt", "Oyuncak Fabrikası · Av", "photo_TF_Trial")]
    [InlineData("SRR_Hunt", "Suburb · Hunt", "Banliyöler · Av", "photo_SR_Trial")]
    [InlineData("PSB_QuarantineLight_Hunt", "Police Station · Hunt", "Polis Karakolu · Av", "photo_PS_Trial")]
    public void A_hunt_run_is_titled_by_its_map_and_the_mode(string id, string english, string turkish, string photo)
    {
        Assert.Equal(english, With(StringTable.EnglishOnly, () => TrialCatalog.TrialName(id)));
        Assert.Equal(turkish, With(Turkish(), () => TrialCatalog.TrialName(id)));
        Assert.Equal(photo, ArtNames.Photo(id));
        Assert.Null(With(Turkish(), () => MapNames.For(id)));   // the title names the map already
    }

    [Theory]
    [InlineData("ZZ_Hunt")]
    [InlineData("PSBX_Hunt")]
    [InlineData("P5B_Hunt")]
    [InlineData("PSBHunt")]
    [InlineData("PSB_Hunter")]
    [InlineData("congo_hunt")]
    public void Any_other_id_with_hunt_in_it_keeps_its_id_and_has_no_photo(string id)
    {
        Assert.Equal(id, With(Turkish(), () => TrialCatalog.TrialName(id)));
        Assert.Null(ArtNames.Photo(id));
    }

    [Theory]
    [InlineData("xrelease2_havana_hard")]
    [InlineData("release2-havana-hard")]
    public void An_unknown_level_keeps_its_id_as_the_title(string id) =>
        Assert.Equal(id, With(Turkish(), () => TrialCatalog.TrialName(id)));

    // The owner, 2026-12-28: whatever starts with release is a Rebirth.
    [Theory]
    [InlineData("release2_havanax_hard")]
    [InlineData("release2_other_hard")]
    [InlineData("release2_beijing_hard")]
    [InlineData("Release2_Congo")]
    public void A_Rebirth_on_a_level_without_a_name_is_titled_Rebirth(string id)
    {
        Assert.Equal("Rebirth", With(StringTable.EnglishOnly, () => TrialCatalog.TrialName(id)));
        Assert.Equal("Rebirth", With(Turkish(), () => TrialCatalog.TrialName(id)));
    }

    [Fact]
    public void The_level_names_are_the_mansion_levels() => Assert.Equal(new[] { "release2_havana", "release2_saigon", "release2_morphogenic" }, MapNames.LevelNames);

    // release2_congo carried the Malikane name by mistake (2026-12-23 to 2026-12-24): it is no level any more, in any case and with any
    // suffix, so it names no map; its run is titled Rebirth like every other release level without a name.
    [Theory]
    [InlineData("release2_congo")]
    [InlineData("release2_congo_hard")]
    [InlineData("Release2_Congo_Easy")]
    [InlineData("RELEASE2_CONGO_HARD")]
    public void The_congo_level_is_no_level(string id)
    {
        Assert.Null(With(StringTable.EnglishOnly, () => MapNames.For(id)));
        Assert.Null(With(Turkish(), () => MapNames.For(id)));
        Assert.Equal("Rebirth", With(Turkish(), () => TrialCatalog.TrialName(id)));
    }

    static StringTable Turkish() => StringTable.Build(Locales.Turkish, TestLanguage.Load(Locales.Turkish), TestLanguage.Load(Locales.English));

    [Fact]
    public void A_trial_id_never_reads_as_the_havana_level() =>
        Assert.Null(With(StringTable.EnglishOnly, () => MapNames.For("HA_MT01")));

    [Theory]
    [InlineData("release2_havanax_hard")]
    [InlineData("release2_saigonx_hard")]
    [InlineData("release2_other_hard")]
    [InlineData("xrelease2_havana_hard")]
    [InlineData("release2-havana-hard")]
    [InlineData("release2_congo_hard")]
    [InlineData("PFC_MT1")]
    [InlineData("PFC_MT012")]
    [InlineData("pfc_mt09")]   // not the catalog's, and not upper case
    [InlineData("CH_Trials")]
    [InlineData("AE_trial")]   // not the catalog's (it has no AE_Trial), and "trial" in lower case
    [InlineData("CH-MT01")]
    [InlineData("C_MT01")]
    [InlineData("RESX_MT01")]
    [InlineData("RE5_MT01")]
    [InlineData("CH_MTAB")]
    [InlineData("CH")]
    [InlineData("")]
    [InlineData("ZZ_MT01")]    // shaped like a trial, but no map has the code ZZ
    public void For_any_other_id_names_no_map(string id) =>
        Assert.Null(With(StringTable.EnglishOnly, () => MapNames.For(id)));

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
        Assert.Equal("MALİKÂNE", maps["HAVANA"]);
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
