namespace TrialsOverlay.Core.Tests;

[Collection("Language")]
public class ModifierNamesTests
{
    // The overlay shows a modifier as the game term of the active language, upper-cased with its culture.
    [Theory][InlineData("TrappedDoors", "FAZLADAN KAPI TUZAĞI")][InlineData("ExitRush", "ACİL ÇIKIŞ")][InlineData("BurningBarrelSecondaryObjective", "BURNING BARREL SECONDARY OBJECTIVE")]
    public void Text_GameTermOrHumanized(string id, string text) => Assert.Equal(text, ModifierNames.Text(id));

    [Fact] public void Text_NullInSelected_TakesEnglishFileUpperCased()
    {
        var previous = Strings.Current;
        try
        {
            var selected = LocaleFile.Parse("""{"meta":{"language":"Türkçe","translators":["Kadrxy"]},"app":{},"game":{"variators":{"TrappedDoors":null}}}"""u8);
            Assert.NotNull(selected);
            Strings.Use(StringTable.Build(Locales.Turkish, selected, TestLanguage.Load(Locales.English)));
            Assert.Equal("EXTRA DOOR TRAPS", ModifierNames.Text("TrappedDoors"));
        }
        finally { Strings.Use(previous); }
    }

    [Theory]
    [InlineData("BarricadedDoors", "BARRICADED DOORS")][InlineData("Inventory_Minus2", "INVENTORY MINUS 2")][InlineData("ExitRush", "EXIT RUSH")]
    [InlineData("StrongerEnemies1", "STRONGER ENEMIES 1")][InlineData("RollingGates_Sound", "ROLLING GATES SOUND")][InlineData("NoPlaceToHide2", "NO PLACE TO HIDE 2")]
    [InlineData("Bundle_NPC2", "BUNDLE NPC 2")][InlineData("NPCTraps", "NPC TRAPS")][InlineData("Rigs_InfiniteCooldown", "RIGS INFINITE COOLDOWN")]
    public void Display_Humanizes(string id, string text) => Assert.Equal(text, ModifierNames.Display(id));

    [Theory][InlineData("Escalation")][InlineData("ExtractEscapePlan")][InlineData("None")][InlineData("HudImmersion_Escalation")][InlineData("Invasion_Global")][InlineData("Bundle_Traps2")][InlineData("WE_Bundle_DualMandatorySecondaryObjectives")]
    public void IsHidden_Markers(string id) => Assert.True(ModifierNames.IsHidden(id));

    [Theory][InlineData("ExitRush")][InlineData("BarricadedDoors")]
    public void IsHidden_RealModifiers_False(string id) => Assert.False(ModifierNames.IsHidden(id));

    [Theory] [InlineData("RebirthVariator")] [InlineData("RebirthMysteryVariator")] [InlineData("Bundle_NPC")] [InlineData("Bundle_Traps")]
    public void IsHidden_RebirthMarkersAndBundles(string id) => Assert.True(ModifierNames.IsHidden(id));
    [Theory] [InlineData("MirrorWorld")] [InlineData("NOJaeger")] [InlineData("LimitedIntel")]
    public void IsHidden_RealModifiersShown(string id) => Assert.False(ModifierNames.IsHidden(id));

    [Theory] [InlineData("invasion_global")] [InlineData("ESCALATION")] [InlineData("bundle_npc")] [InlineData("we_bundle_x")]
    public void IsHidden_IgnoresCase(string id) => Assert.True(ModifierNames.IsHidden(id));
}
