namespace TrialsOverlay.Core.Tests;

[Collection("Language")]
public class ModifierNamesTests
{
    // The overlay shows a modifier as the game term of the active language, upper-cased with its culture.
    [Theory][InlineData("TrappedDoors", "FAZLADAN KAPI TUZAĞI")][InlineData("ExitRush", "ACİL ÇIKIŞ")][InlineData("BurningBarrelSecondaryObjective", "VARİLLERİ YAK")][InlineData("BrandNewModifier", "BRAND NEW MODIFIER")]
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

    [Theory][InlineData("Escalation")][InlineData("ExtractEscapePlan")][InlineData("None")][InlineData("HudImmersion_Escalation")][InlineData("Invasion_Global")][InlineData("WE_Bundle_DualMandatorySecondaryObjectives")]
    public void IsHidden_Markers(string id) => Assert.True(ModifierNames.IsHidden(id));

    [Theory][InlineData("ExitRush")][InlineData("BarricadedDoors")]
    public void IsHidden_RealModifiers_False(string id) => Assert.False(ModifierNames.IsHidden(id));

    [Theory] [InlineData("RebirthVariator")] [InlineData("RebirthMysteryVariator")]
    public void IsHidden_RebirthMarkers(string id) => Assert.True(ModifierNames.IsHidden(id));
    [Theory] [InlineData("MirrorWorld")] [InlineData("NOJaeger")] [InlineData("LimitedIntel")]
    public void IsHidden_RealModifiersShown(string id) => Assert.False(ModifierNames.IsHidden(id));

    [Theory] [InlineData("invasion_global")] [InlineData("ESCALATION")] [InlineData("we_bundle_x")] [InlineData("WE_BUNDLE_HUNT")]
    public void IsHidden_IgnoresCase(string id) => Assert.True(ModifierNames.IsHidden(id));

    // The owner's live test (2026-12-22): the game's ESC menu lists the bundles (ARTAN TEHDİT II, DAHA FAZLA VE ÖLÜMCÜL TUZAKLAR II);
    // only the WE_Bundle_ groupings and the fixed markers stay hidden.
    [Fact] public void Bundle_ids_are_shown()
    {
        Assert.False(ModifierNames.IsHidden("Bundle_NPC2"));
        Assert.False(ModifierNames.IsHidden("Bundle_Traps"));
        Assert.False(ModifierNames.IsHidden("Bundle_NPC"));
        Assert.False(ModifierNames.IsHidden("Bundle_Traps2"));
        Assert.False(ModifierNames.IsHidden("bundle_npc2"));
        Assert.True(ModifierNames.IsHidden("WE_Bundle_Hunt"));
        Assert.True(ModifierNames.IsHidden("Escalation"));
    }

    static void InLanguage(string language, Action test)
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(language, TestLanguage.Load(language), TestLanguage.Load(Locales.English)));
            test();
        }
        finally { Strings.Use(previous); }
    }

    // The four modifiers of the owner's trial, as the game's ESC menu wrote them.
    [Fact] public void Level_rule_tr() => InLanguage(Locales.Turkish, () =>
    {
        Assert.Equal("AYNA", ModifierNames.Text("MirrorWorld"));
        Assert.Equal("ARTAN TEHDİT II", ModifierNames.Text("Bundle_NPC2"));
        Assert.Equal("SINIRLI EŞYA II", ModifierNames.Text("LimitedItems2"));
        Assert.Equal("DAHA FAZLA VE ÖLÜMCÜL TUZAKLAR II", ModifierNames.Text("Bundle_Traps2"));
        Assert.Equal("SINIRLI EŞYA III", ModifierNames.Text("LimitedItems3"));
        Assert.Equal("SINIRLI EŞYA IV", ModifierNames.Text("LimitedItems4"));
        Assert.Equal("SINIRLI EŞYA V", ModifierNames.Text("LimitedItems5"));
    });

    // The owner, 2026-12-23: the game's Turkish menu calls BloodDonations "Organ Bağışı"; the game's export has no term for it.
    [Fact] public void BloodDonations_tr_is_organ_donation() => InLanguage(Locales.Turkish, () =>
        Assert.Equal("ORGAN BAĞIŞI", ModifierNames.Text("BloodDonations")));

    [Fact] public void BloodDonations_en() => InLanguage(Locales.English, () =>
        Assert.Equal("ORGAN DONATION", ModifierNames.Text("BloodDonations")));

    // The owner, 2026-12-23: two more Turkish names the game's export lacks; English keeps the id in words.
    [Fact] public void Owner_named_tr() => InLanguage(Locales.Turkish, () =>
    {
        Assert.Equal("DAHA GÜÇLÜ DÜŞMANLAR", ModifierNames.Text("StrongerEnemies1"));
        Assert.Equal("HEDİYENİ TESLİM AL", ModifierNames.Text("LargeGiftsSecondaryObj"));
    });

    // The owner, 2026-12-23: a modifier the game's export does not name gets our own translation (players correct them), never the id
    // in words. The level rule still names the levels of a translated base (Ultimate2: NİHAİ II).
    [Fact] public void Own_translations_tr() => InLanguage(Locales.Turkish, () =>
    {
        Assert.Equal("AFİŞLERİ TOPLA", ModifierNames.Text("CollectPosters"));
        Assert.Equal("TEÇHİZAT BEKLEME SÜRESİ UZAR", ModifierNames.Text("Rigs_ExtendedCooldown"));
        Assert.Equal("PSİKOZ MAYINLARI", ModifierNames.Text("PsychosisMines"));
        Assert.Equal("NİHAİ II", ModifierNames.Text("Ultimate2"));
    });

    [Fact] public void Own_translations_en() => InLanguage(Locales.English, () =>
    {
        Assert.Equal("STRONGER ENEMIES", ModifierNames.Text("StrongerEnemies1"));
        Assert.Equal("CLAIM YOUR GIFT", ModifierNames.Text("LargeGiftsSecondaryObj"));
        Assert.Equal("COLLECT THE POSTERS", ModifierNames.Text("CollectPosters"));
        Assert.Equal("EXTENDED RIG COOLDOWN", ModifierNames.Text("Rigs_ExtendedCooldown"));
        Assert.Equal("PSYCHOSIS MINES", ModifierNames.Text("PsychosisMines"));
    });

    [Fact] public void Level_rule_en() => InLanguage(Locales.English, () =>
    {
        Assert.Equal("LIMITED ITEMS II", ModifierNames.Text("LimitedItems2"));
        Assert.Equal("INCREASED THREAT II", ModifierNames.Text("Bundle_NPC2"));
        Assert.Equal("MIRROR WORLD", ModifierNames.Text("MirrorWorld"));
    });

    // Only one trailing digit from 2 to 5 makes a level; a base without a term, or an id with its own term, keeps the old rule.
    [Fact] public void Level_rule_limits() => InLanguage(Locales.Turkish, () =>
    {
        Assert.Equal("LIMITED ITEMS 7", ModifierNames.Text("LimitedItems7"));
        Assert.Equal("LIMITED ITEMS 1", ModifierNames.Text("LimitedItems1"));
        Assert.Equal("BAD TRIP 12", ModifierNames.Text("BadTrip12"));
        Assert.Equal("LIMITED ITEMS 22", ModifierNames.Text("LimitedItems22"));
        Assert.Equal("NO SUCH THING 3", ModifierNames.Text("NoSuchThing3"));
        Assert.Equal("TERS TEPKİ II", ModifierNames.Text("BadTrip2"));
        Assert.Equal("2", ModifierNames.Text("2"));
    });
}
