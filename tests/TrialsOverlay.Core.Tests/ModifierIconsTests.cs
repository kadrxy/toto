using System.Text.Json;

namespace TrialsOverlay.Core.Tests;

// The modifier symbols: the id to glyph, tint and level table, and the glyph drawings. The C# tables are pinned to
// tools/modifier-glyphs.json (made by tools/make-glyphs.py from lucide-static 1.85.0, ISC).
public class ModifierIconsTests
{
    static JsonElement Json()
    {
        var path = Path.Combine(SafetyGuardTests.RepoRoot(), "tools", "modifier-glyphs.json");
        return JsonDocument.Parse(File.ReadAllText(path)).RootElement.Clone();
    }

    [Fact] public void For_KnownId_GivesTableSymbol()
    {
        Assert.Equal(new ModifierSymbol("bomb", SymbolTint.Fire, 0), ModifierIcons.For("FireMines"));
        Assert.Equal(new ModifierSymbol("armchair", SymbolTint.None, 0), ModifierIcons.For("EasyMode"));
        Assert.Equal(new ModifierSymbol("star", SymbolTint.Prime, 2), ModifierIcons.For("Ultimate2"));
    }

    // Ids that differ only in case (PadLockedDoors / PadlockedDoors, NOJaeger / NoJaeger) are the same modifier: one symbol.
    [Fact] public void CaseOnlyDuplicates_MapToTheSameSymbol()
    {
        Assert.Equal(ModifierIcons.For("PadLockedDoors"), ModifierIcons.For("PadlockedDoors"));
        Assert.Equal(ModifierIcons.For("NOJaeger"), ModifierIcons.For("NoJaeger"));
        // The lookup keeps the first row of a pair, so a second row that disagrees would be dead data: the table itself must agree.
        var rows = Json().GetProperty("modifiers").EnumerateObject().ToList();
        var pairs = rows.GroupBy(r => r.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).ToList();
        Assert.NotEmpty(pairs);
        foreach (var group in pairs)
            Assert.Single(group.Select(r => r.Value.GetRawText()).Distinct());
    }

    [Fact] public void For_IgnoresCase() => Assert.Equal(ModifierIcons.For("FireMines"), ModifierIcons.For("firemines"));

    [Fact] public void For_NumberedUnknown_TakesBaseWithLevel()
    {
        Assert.Equal(new ModifierSymbol("triangle-alert", SymbolTint.None, 3), ModifierIcons.For("MoreTraps3"));
        Assert.Equal(new ModifierSymbol("star", SymbolTint.Prime, 4), ModifierIcons.For("Ultimate4"));
    }

    // Families whose first row is numbered (no bare base): a higher level the table does not list takes the "1" row's glyph and tint.
    [Fact] public void For_NumberedFamilyWithoutBase_TakesTheLevelOneRowWithTheLevel()
    {
        Assert.Equal(new ModifierSymbol("biceps-flexed", SymbolTint.None, 3), ModifierIcons.For("StrongerEnemies3"));
        Assert.Equal(new ModifierSymbol("pill", SymbolTint.Psy, 3), ModifierIcons.For("BadTrip3"));
        Assert.Equal(new ModifierSymbol("brain", SymbolTint.Deadly, 2), ModifierIcons.For("Insane2"));
    }

    [Fact] public void For_NumberOne_HasNoLevel() =>
        Assert.Equal(new ModifierSymbol("pill", SymbolTint.Psy, 0), ModifierIcons.For("BadTrip1"));

    [Theory, InlineData("SomethingNew"), InlineData("Thing7"), InlineData(""), InlineData("7"), InlineData("MoreTraps99999999999999")]
    public void For_Unknown_GivesFallback(string id) =>
        Assert.Equal(new ModifierSymbol("circle-help", SymbolTint.None, 0), ModifierIcons.For(id));

    [Fact] public void Table_MatchesToolsJson()
    {
        var mods = Json().GetProperty("modifiers");
        Assert.Equal(117, mods.EnumerateObject().Count());
        Assert.Equal(117, ModifierIcons.Ids.Count);
        foreach (var m in mods.EnumerateObject())
        {
            var tint = Enum.Parse<SymbolTint>(m.Value.GetProperty("tint").GetString()!, ignoreCase: true);
            var level = m.Value.TryGetProperty("level", out var l) ? l.GetInt32() : 0;
            Assert.Equal(new ModifierSymbol(m.Value.GetProperty("glyph").GetString()!, tint, level), ModifierIcons.For(m.Name));
            Assert.Contains(m.Name, ModifierIcons.Ids);
        }
    }

    [Fact] public void Figures_MatchToolsJson()
    {
        var glyphs = Json().GetProperty("glyphs");
        Assert.Equal(81, glyphs.EnumerateObject().Count());
        Assert.Equal(81, ModifierGlyphs.Names.Count);
        foreach (var g in glyphs.EnumerateObject())
            Assert.Equal(g.Value.EnumerateArray().Select(f => f.GetString()!).ToArray(), ModifierGlyphs.Figures(g.Name));
        Assert.Equal(ModifierIcons.Fallback, Json().GetProperty("fallback").GetString());
    }

    [Fact] public void Figures_UnknownName_GivesTheFallbacks() =>
        Assert.Equal(ModifierGlyphs.Figures(ModifierIcons.Fallback), ModifierGlyphs.Figures("no-such-glyph"));

    [Fact] public void EveryTableGlyph_HasFigures()
    {
        foreach (var id in ModifierIcons.Ids)
        {
            var glyph = ModifierIcons.For(id).Glyph;
            Assert.Contains(glyph, ModifierGlyphs.Names);
            Assert.NotEmpty(ModifierGlyphs.Figures(glyph));
        }
        Assert.Contains(ModifierIcons.Fallback, ModifierGlyphs.Names);
    }

    [Fact] public void Figures_UsePathDataCharactersOnly()
    {
        const string allowed = "MmLlHhVvCcSsQqTtAaZz0123456789 .,-";
        foreach (var name in ModifierGlyphs.Names)
            foreach (var figure in ModifierGlyphs.Figures(name))
                Assert.True(figure.All(allowed.Contains), name + ": " + figure);
    }
}
