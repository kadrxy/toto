using System.Text;
using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

/// <summary>Trial names per language: the locale file's root <c>trials</c> group, then the catalog's English name.</summary>
[Collection("Language")]
public class TrialNamesTests
{
    static byte[] J(string json) => Encoding.UTF8.GetBytes(json.Replace('\'', '"'));

    const string Head = "{'meta':{'language':'Türkçe','translators':[]},'app':{}";

    [Fact]
    public void Parse_reads_the_root_trials_group()
    {
        var data = LocaleFile.Parse(J(Head + ",'trials':{'RES_MT01':'Cinayeti Çöz','TS_Trial':null}}"));
        Assert.NotNull(data);
        Assert.Equal("Cinayeti Çöz", data.Trials["RES_MT01"]);
        Assert.False(data.Trials.ContainsKey("TS_Trial"));
    }

    [Fact]
    public void Parse_without_trials_has_none() => Assert.Empty(LocaleFile.Parse(J(Head + "}"))!.Trials);

    [Theory]
    [InlineData(",'trials':{'RES_MT01':5}}")]
    [InlineData(",'trials':['Cinayeti Çöz']}")]
    [InlineData(",'trials':'Cinayeti Çöz'}")]
    public void Parse_a_bad_trials_group_fails_the_file(string tail) => Assert.Null(LocaleFile.Parse(J(Head + tail)));

    static StringTable Table(string? selectedTrial, string? englishTrial)
    {
        static LocaleData Data(string? name) => new("x", Array.Empty<string>(), new Dictionary<string, string>(),
            new Dictionary<string, string>(), new Dictionary<string, string>())
        {
            Trials = name is null ? new Dictionary<string, string>() : new Dictionary<string, string> { ["RES_MT01"] = name },
        };
        return StringTable.Build(Locales.Turkish, Data(selectedTrial), Data(englishTrial));
    }

    [Fact]
    public void Trial_selected_then_english_file_then_null()
    {
        Assert.Equal("Cinayeti Çöz", Table("Cinayeti Çöz", "Solve It").Trial("RES_MT01"));
        Assert.Equal("Solve It", Table(null, "Solve It").Trial("RES_MT01"));
        Assert.Equal("Solve It", Table("  ", "Solve It").Trial("RES_MT01"));
        Assert.Null(Table(null, null).Trial("RES_MT01"));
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
    public void TrialName_follows_the_active_language_and_any_id_case()
    {
        var turkish = Table("Cinayeti Çöz", null);
        Assert.Equal("Cinayeti Çöz", With(turkish, () => TrialCatalog.TrialName("RES_MT01")));
        Assert.Equal("Cinayeti Çöz", With(turkish, () => TrialCatalog.TrialName("res_mt01")));
        Assert.Equal("Cancel the Broadcast", With(turkish, () => TrialCatalog.TrialName("TSR_MT01")));
        Assert.Equal("NOT_A_TRIAL", With(turkish, () => TrialCatalog.TrialName("NOT_A_TRIAL")));
        Assert.Equal("Solve The Murder", With(StringTable.EnglishOnly, () => TrialCatalog.TrialName("RES_MT01")));
    }

    [Fact]
    public void Turkish_file_names_every_catalog_trial_and_level_and_nothing_else()
    {
        var trials = TestLanguage.Load(Locales.Turkish)!.Trials;
        Assert.Equal(TrialCatalog.Ids.Concat(MapNames.LevelNames).OrderBy(i => i, StringComparer.Ordinal), trials.Keys.OrderBy(i => i, StringComparer.Ordinal));
        Assert.Equal("Malikâne", trials["release2_havana"]);
        Assert.Equal("Malikâne", trials["release2_saigon"]);
        Assert.Equal("Malikâne", trials["release2_morphogenic"]);
        Assert.All(trials.Values, name => Assert.False(string.IsNullOrWhiteSpace(name)));
        Assert.Equal("Cinayeti Çöz", trials["RES_MT01"]);
        Assert.Equal("Yayını İptal Et", trials["TSR_MT01"]);
    }

    [Theory]
    [InlineData("PFC_MT01", "Hapishaneden Kaç")]
    [InlineData("RES_MT03", "Sevilenlerden Kaç")]
    [InlineData("BL_Trial", "Kan Torbasını Kirlet")]
    public void Turkish_file_gives_the_season8_trials_the_games_own_names(string id, string name)
        => Assert.Equal(name, TestLanguage.Load(Locales.Turkish)!.Trials[id]);

    [Fact]
    public void Other_files_name_only_catalog_trials_and_levels()
    {
        foreach (var id in Locales.All)
        {
            var data = TestLanguage.Load(id);
            Assert.NotNull(data);
            Assert.All(data.Trials.Keys, key => Assert.Contains(key, TrialCatalog.Ids.Concat(MapNames.LevelNames)));
        }
    }
}
