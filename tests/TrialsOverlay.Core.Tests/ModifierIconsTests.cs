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
        Assert.Equal(new ModifierSymbol("bomb", SymbolTint.Fire, 0, "variator_firemines", true), ModifierIcons.For("FireMines"));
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
        Assert.Equal(new ModifierSymbol("biceps-flexed", SymbolTint.None, 3, "variator_enemy01"), ModifierIcons.For("StrongerEnemies3"));
        Assert.Equal(new ModifierSymbol("pill", SymbolTint.Psy, 3, "variator_badtrip"), ModifierIcons.For("BadTrip3"));
        Assert.Equal(new ModifierSymbol("brain", SymbolTint.Deadly, 2), ModifierIcons.For("Insane2"));
    }

    [Fact] public void For_NumberOne_HasNoLevel() =>
        Assert.Equal(new ModifierSymbol("pill", SymbolTint.Psy, 0, "variator_badtrip", true), ModifierIcons.For("BadTrip1"));

    [Theory, InlineData("SomethingNew"), InlineData("Thing7"), InlineData(""), InlineData("7"), InlineData("MoreTraps99999999999999")]
    public void For_Unknown_GivesFallback(string id) =>
        Assert.Equal(new ModifierSymbol("circle-help", SymbolTint.None, 0), ModifierIcons.For(id));

    [Fact] public void Table_MatchesToolsJson()
    {
        var mods = Json().GetProperty("modifiers");
        Assert.Equal(121, mods.EnumerateObject().Count());
        Assert.Equal(121, ModifierIcons.Ids.Count);
        foreach (var m in mods.EnumerateObject())
        {
            var tint = Enum.Parse<SymbolTint>(m.Value.GetProperty("tint").GetString()!, ignoreCase: true);
            var level = m.Value.TryGetProperty("level", out var l) ? l.GetInt32() : 0;
            var sym = ModifierIcons.For(m.Name);
            Assert.Equal((m.Value.GetProperty("glyph").GetString()!, tint, level), (sym.Glyph, sym.Tint, sym.Level));
            Assert.Contains(m.Name, ModifierIcons.Ids);
        }
    }

    [Fact] public void For_Art_ComesFromTheTable() => Assert.Equal("variator_badtrip", ModifierIcons.For("BadTrip1").Art);
    [Fact] public void For_Art_IgnoresCase() => Assert.Equal("variator_doorpadlocked", ModifierIcons.For("padlockeddoors").Art);
    [Fact] public void For_Art_StrongerEnemies1() => Assert.Equal("variator_enemy01", ModifierIcons.For("StrongerEnemies1").Art);
    [Fact] public void For_NoArt_IsNull() => Assert.Null(ModifierIcons.For("Ultimate").Art);
    [Fact] public void For_Unknown_HasNoArt() => Assert.Null(ModifierIcons.For("NoSuchModifier").Art);
    [Fact] public void DigitLevel_OwnArtShowsTheLevel() => Assert.Equal(0, ModifierIcons.For("BadTrip2").DigitLevel);
    [Fact] public void DigitLevel_SharedArtDrawsTheDigit() => Assert.Equal(2, ModifierIcons.For("NoPlaceToHide2").DigitLevel);
    [Fact] public void DigitLevel_NoArtDrawsTheDigit() => Assert.Equal(3, ModifierIcons.For("Ultimate3").DigitLevel);
    [Fact] public void For_NumberedUnknown_TakesBaseArtAndDrawsTheDigit()
    {
        var s = ModifierIcons.For("StrongerEnemies3");
        Assert.Equal(("variator_enemy01", 3), (s.Art, s.DigitLevel));
    }

    // Every json row's "art" (or its absence) is the table's, for all 121 ids.
    [Fact] public void Art_MatchesToolsJson()
    {
        var mods = Json().GetProperty("modifiers");
        Assert.Equal(121, mods.EnumerateObject().Count());
        foreach (var m in mods.EnumerateObject())
        {
            var expected = m.Value.TryGetProperty("art", out var a) ? a.GetString() : null;
            Assert.Equal(expected, ModifierIcons.For(m.Name).Art);
        }
    }

    // The spec's Appendix A and its owner's live test (the four bundles): 85 ids with art, and CollectFromCorpsesHUNT with the
    // art of its base (the owner's Hunt match, 2026-12-26: the game draws the same coin), the other 35 without.
    static readonly string[] NoArt =
    {
        "BlockedPaths",
        "BlockedRollingGates",
        "BurningBarrelSecondaryObjective",
        "ChemicalShock",
        "ColdTraps",
        "DeadlyPrimeAsset",
        "DeadlyTraps",
        "DontMakeNoise",
        "DualRandomSecondaryObjective",
        "EasyMode",
        "EnragedEnemies",
        "HighDoorVariators",
        "Insane1",
        "LargeGiftsSecondaryObj",
        "LimitedIntel",
        "MoreImposters",
        "MoreTraps",
        "NOJaeger",
        "NPCTraps",
        "NoJaeger",
        "NoPerks",
        "NoRadio",
        "NoRadio_Escalation",
        "NoRigs",
        "PermanentMines",
        "PsychosisDamage",
        "PsychosisMines",
        "RollingGates_Timed",
        "SanitizationProcess",
        "ShutTheValves",
        "TrappedDoors",
        "Ultimate",
        "Ultimate2",
        "Ultimate3",
        "VoiceDisturbance_Escalation"
    };

    [Fact] public void Art_IsExactlyAppendixA()
    {
        var withArt = ModifierIcons.Ids.Where(id => ModifierIcons.For(id).Art is not null).ToList();
        Assert.Equal(86, withArt.Count);
        var without = ModifierIcons.Ids.Where(id => ModifierIcons.For(id).Art is null).ToList();
        Assert.Equal(35, without.Count);
        Assert.Equal(NoArt.OrderBy(x => x, StringComparer.Ordinal), without.OrderBy(x => x, StringComparer.Ordinal));
    }

    [Fact] public void ModifierArt_IsTheTablesDistinctArt_AndEveryNameIsAConst()
    {
        var distinct = ModifierIcons.Ids.Select(id => ModifierIcons.For(id).Art).Where(a => a is not null).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
        Assert.Equal(79, distinct.Count);
        Assert.Equal(distinct, ArtNames.ModifierArt.OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal(79, ArtNames.ModifierArt.Distinct().Count());
        var consts = typeof(ArtNames).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f is { IsLiteral: true } && f.FieldType == typeof(string)).Select(f => (string)f.GetRawConstantValue()!).ToHashSet();
        foreach (var name in ArtNames.ModifierArt) Assert.Contains(name, consts);
    }

    // The owner's live test (2026-12-22): the bundles the game's ESC menu shows, with the art it draws for them (variator_bundle_trap
    // carries a baked "II", variator_highdensity is the game's ARTAN TEHDİT II icon). No level: the label says it, no digit is drawn.
    [Theory]
    [InlineData("Bundle_NPC", "users-round", "variator_bundle_npc")]
    [InlineData("Bundle_NPC2", "users-round", "variator_highdensity")]
    [InlineData("Bundle_Traps", "triangle-alert", "variator_bundle_trap2")]
    [InlineData("Bundle_Traps2", "triangle-alert", "variator_bundle_trap")]
    public void Bundle_rows(string id, string glyph, string art)
    {
        var symbol = ModifierIcons.For(id);
        Assert.Equal((glyph, SymbolTint.Deadly, 0, art, 0), (symbol.Glyph, symbol.Tint, symbol.Level, symbol.Art, symbol.DigitLevel));
        Assert.Contains(id, ModifierIcons.Ids);
        var row = Json().GetProperty("modifiers").GetProperty(id);
        Assert.Equal(glyph, row.GetProperty("glyph").GetString());
        Assert.Equal("deadly", row.GetProperty("tint").GetString());
        Assert.Equal(art, row.GetProperty("art").GetString());
        Assert.False(row.TryGetProperty("level", out _));
    }

    // tools/make-glyphs.py is how the json was made: its MAP and ART name the four bundles as the json does.
    [Fact] public void Bundle_rows_are_in_the_script()
    {
        var script = File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "tools", "make-glyphs.py"));
        foreach (var line in new[]
        {
            "\"Bundle_NPC\": (\"users-round\", \"deadly\")", "\"Bundle_NPC2\": (\"users-round\", \"deadly\")",
            "\"Bundle_Traps\": (\"triangle-alert\", \"deadly\")", "\"Bundle_Traps2\": (\"triangle-alert\", \"deadly\")",
            "\"Bundle_NPC\": \"variator_bundle_npc\"", "\"Bundle_NPC2\": \"variator_highdensity\"",
            "\"Bundle_Traps\": \"variator_bundle_trap2\"", "\"Bundle_Traps2\": \"variator_bundle_trap\"",
        })
            Assert.Contains(line, script);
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
