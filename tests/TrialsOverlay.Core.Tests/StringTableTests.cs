using System.Globalization;
using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class StringTableTests
{
    internal static readonly IReadOnlyDictionary<string, string> Compiled = new Dictionary<string, string>
    {
        ["Hello"] = "Hello",
        ["Seed"] = "Seed {seed}",
        ["Only"] = "Only compiled",
    };

    internal static LocaleData Locale(Dictionary<string, string> app, Dictionary<string, string>? difficulties = null,
        Dictionary<string, string>? variators = null) =>
        new("Test", [], app, difficulties ?? new(), variators ?? new());

    static StringTable Build(LocaleData? selected, LocaleData? english, string language = "tr-TR") =>
        StringTable.Build(language, selected, english, Compiled);

    [Fact]
    public void Get_SelectedWins() => Assert.Equal("Merhaba",
        Build(Locale(new() { ["Hello"] = "Merhaba" }), Locale(new() { ["Hello"] = "Hello there" })).Get("Hello"));

    [Fact]
    public void Get_FallsBackToEnglishFile() => Assert.Equal("Hello there",
        Build(Locale(new() { ["Seed"] = "Tohum {seed}" }), Locale(new() { ["Hello"] = "Hello there" })).Get("Hello"));

    [Fact]
    public void Get_FallsBackToCompiled() => Assert.Equal("Only compiled",
        Build(Locale(new() { ["Hello"] = "Merhaba" }), Locale(new() { ["Hello"] = "Hello there" })).Get("Only"));

    [Fact]
    public void Get_WrongPlaceholdersCountAsMissing() => Assert.Equal("Seed: 978",
        Build(Locale(new() { ["Seed"] = "Tohum {sed}" }), Locale(new() { ["Seed"] = "Seed: {seed}" })).Format("Seed", ("seed", 978)));

    [Fact]
    public void Get_EmptyCountsAsMissing() => Assert.Equal("Hello",
        Build(Locale(new() { ["Hello"] = "" }), Locale(new() { ["Hello"] = " \t " })).Get("Hello"));

    [Fact]
    public void Get_UnknownKeyIsEmpty() => Assert.Equal("",
        Build(Locale(new() { ["Nope"] = "Hayır" }), Locale(new() { ["Nope"] = "No" })).Get("Nope"));

    [Fact]
    public void Format_InvariantNumbers()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
        try
        {
            var table = Build(Locale(new()), null);
            Assert.Equal("Seed 1234.5", table.Format("Seed", ("seed", 1234.5)));
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    [Fact]
    public void Difficulty_Chain()
    {
        var table = Build(Locale(new(), difficulties: new() { ["Easy"] = "Giriş" }),
            Locale(new(), difficulties: new() { ["Easy"] = "Entry", ["Hard"] = "Hard" }));
        Assert.Equal("Giriş", table.Difficulty("Easy"));
        Assert.Equal("Hard", table.Difficulty("Hard"));
        Assert.Null(table.Difficulty("Undefined"));
        Assert.Null(table.Difficulty(null));
    }

    [Fact]
    public void Variator_Chain()
    {
        var table = Build(Locale(new(), variators: new() { ["Fog"] = "Sis" }),
            Locale(new(), variators: new() { ["Fog"] = "Fog", ["Gas"] = "Gas" }));
        Assert.Equal("Sis", table.Variator("Fog"));
        Assert.Equal("Gas", table.Variator("Gas"));
        Assert.Null(table.Variator("Unknown"));
    }

    // The optional root "variators" group (terms the game's export lacks): the selected file's game group, then its root group,
    // then the English file's game group, then its root group; a blank value counts as missing.
    [Fact]
    public void Variator_ChainWithRootGroups()
    {
        var selected = Locale(new(), variators: new() { ["A"] = "game A", ["E"] = " " }) with
        {
            ExtraVariators = new Dictionary<string, string> { ["A"] = "root A", ["B"] = "root B", ["E"] = "root E", ["F"] = "" },
        };
        var english = Locale(new(), variators: new() { ["B"] = "en game B", ["C"] = "en game C", ["F"] = "\t" }) with
        {
            ExtraVariators = new Dictionary<string, string> { ["C"] = "en root C", ["D"] = "en root D", ["F"] = "en root F" },
        };
        var table = Build(selected, english);
        Assert.Equal("game A", table.Variator("A"));
        Assert.Equal("root B", table.Variator("B"));
        Assert.Equal("en game C", table.Variator("C"));
        Assert.Equal("en root D", table.Variator("D"));
        Assert.Equal("root E", table.Variator("E"));
        Assert.Equal("en root F", table.Variator("F"));
        Assert.Null(table.Variator("G"));
    }

    [Fact]
    public void Variator_RootGroupOfTheEnglishFileAlone()
    {
        var english = Locale(new()) with { ExtraVariators = new Dictionary<string, string> { ["MirrorWorld"] = "Mirror" } };
        Assert.Equal("Mirror", Build(null, english).Variator("MirrorWorld"));
        Assert.Equal("Mirror", Build(Locale(new()), english).Variator("MirrorWorld"));
    }

    [Fact]
    public void Build_NullFiles_IsCompiledOnly()
    {
        var table = Build(null, null);
        Assert.Equal("Hello", table.Get("Hello"));
        Assert.Equal("Seed 7", table.Format("Seed", ("seed", 7)));
        Assert.Null(table.Difficulty("Easy"));
        Assert.Null(table.Variator("Fog"));
    }

    [Fact]
    public void Culture_ArabicIsGregorian()
    {
        var table = Build(Locale(new()), null, "ar-SA");
        Assert.Equal("2026", new DateTime(2026, 12, 6).ToString("yyyy", table.Culture));
    }

    [Fact]
    public void RightToLeft_OnlyArabic()
    {
        foreach (var id in Locales.All)
            Assert.Equal(id == "ar-SA", Build(Locale(new()), null, id).RightToLeft);
    }

    [Fact]
    public void Build_MissingSelected_UsesEnglishCultureAndLtr()
    {
        var table = Build(null, Locale(new() { ["Hello"] = "Hello there" }), "ar-SA");
        Assert.Equal("ar-SA", table.Language);
        Assert.False(table.RightToLeft);
        Assert.Equal("en-US", table.Culture.Name);
        Assert.Equal("EDIT", "edit".ToUpper(Build(null, null, "tr-TR").Culture));
    }
}

[Collection("Language")]
public class StringTableCurrentTests
{
    [Fact]
    public void Strings_Use_Swaps()
    {
        var previous = Strings.Current;
        try
        {
            var table = StringTable.Build("tr-TR", StringTableTests.Locale(new() { ["Hello"] = "Merhaba" }), null, StringTableTests.Compiled);
            Strings.Use(table);
            Assert.Same(table, Strings.Current);
            Assert.Equal("Merhaba", Strings.Current.Get("Hello"));
        }
        finally { Strings.Use(previous); }
    }
}
