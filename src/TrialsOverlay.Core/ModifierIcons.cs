namespace TrialsOverlay.Core;

/// <summary>The ink family of a modifier symbol (the tint table of the island designs).</summary>
public enum SymbolTint { None, Fire, Cold, Psy, Toxic, Deadly, Prime, Off }

/// <summary>
/// One modifier's symbol: a glyph name (see <see cref="ModifierGlyphs"/>), its tint and its level (0 draws no digit), and the game's own
/// art name when it has one (<see cref="ArtNames"/>). <see cref="ArtShowsLevel"/>: the art alone tells the level apart (no other level of
/// the modifier shares this art), so no digit is drawn on it.
/// </summary>
public sealed record ModifierSymbol(string Glyph, SymbolTint Tint, int Level, string? Art = null, bool ArtShowsLevel = false)
{
    /// <summary>The level to draw as a digit: 0 when the art shows the level itself.</summary>
    public int DigitLevel => Art is not null && ArtShowsLevel ? 0 : Level;
}

/// <summary>
/// The modifier id to symbol table. The data is tools/modifier-glyphs.json (made by tools/make-glyphs.py from lucide-static 1.85.0, ISC);
/// the tests pin this file to it. Lookup is without case; an id ending in a number of 2 or more whose base is in the table takes the
/// base's glyph and tint with that level; anything else gets the fallback. A row may also name the game's own art
/// (<see cref="ModifierSymbol.Art"/>, an <see cref="ArtNames"/> image the panel draws in place of the glyph); when that art alone
/// tells the level apart (<see cref="ModifierSymbol.ArtShowsLevel"/>) <see cref="ModifierSymbol.DigitLevel"/> is 0 and no digit is drawn.
/// </summary>
public static class ModifierIcons
{
    public const string Fallback = "circle-help";

    static readonly (string Id, string Glyph, SymbolTint Tint, int Level, string? Art)[] Rows =
    {
        ("BadTrip1", "pill", SymbolTint.Psy, 0, "variator_badtrip"),
        ("BadTrip2", "pill", SymbolTint.Psy, 2, "variator_badtrip2"),
        ("BarricadedDoors", "fence", SymbolTint.None, 0, "variator_doorbarricaded"),
        ("Bleeding", "droplet", SymbolTint.Deadly, 0, "variator_bleeding"),
        ("BlockedDoors", "door-closed", SymbolTint.None, 0, "variator_blocked_door"),
        ("BlockedPaths", "construction", SymbolTint.None, 0, null),
        ("BlockedRollingGates", "square-x", SymbolTint.None, 0, null),
        ("BloodDonations", "droplets", SymbolTint.Deadly, 0, "variator_blooddonations"),
        ("BombStrapped", "alarm-clock", SymbolTint.Deadly, 0, "variator_bombstrapped"),
        ("BreakTVs", "monitor-x", SymbolTint.None, 0, "variator_breaktv"),
        ("Bundle_NPC", "users-round", SymbolTint.Deadly, 0, "variator_bundle_npc"),
        ("Bundle_NPC2", "users-round", SymbolTint.Deadly, 0, "variator_highdensity"),
        ("Bundle_Traps", "triangle-alert", SymbolTint.Deadly, 0, "variator_bundle_trap2"),
        ("Bundle_Traps2", "triangle-alert", SymbolTint.Deadly, 0, "variator_bundle_trap"),
        ("BurningBarrelSecondaryObjective", "flame-kindling", SymbolTint.Fire, 0, null),
        ("ChemicalShock", "biohazard", SymbolTint.Toxic, 0, null),
        ("ColdMines", "bomb", SymbolTint.Cold, 0, "variator_coldmines"),
        ("ColdSnap", "cloud-snow", SymbolTint.Cold, 0, "variator_coldsnap"),
        ("ColdTraps", "triangle-alert", SymbolTint.Cold, 0, null),
        ("ColdTrial", "thermometer-snowflake", SymbolTint.Cold, 0, "variator_coldtrial"),
        ("CollectFromCorpses", "heart", SymbolTint.Deadly, 0, "variator_collectfromcorpses"),
        ("CollectFromCorpsesHUNT", "heart", SymbolTint.Deadly, 0, "variator_collectfromcorpses"),
        ("CollectGenericSchematics", "scroll-text", SymbolTint.None, 0, "variator_findtheschematics"),
        ("CollectGifts", "gift", SymbolTint.None, 0, "variator_collectgifts"),
        ("CollectPendants", "gem", SymbolTint.None, 0, "variator_collectpendants"),
        ("CollectPosters", "image", SymbolTint.None, 0, "variator_collectposters"),
        ("CollectRats", "rat", SymbolTint.None, 0, "variator_collectrats"),
        ("DamageDisableRigs", "zap-off", SymbolTint.None, 0, "variator_damagedisablerigs"),
        ("DamageRestartRigs", "rotate-ccw", SymbolTint.None, 0, "variator_damagerestartrigs"),
        ("DeadlyPrimeAsset", "crown", SymbolTint.Deadly, 0, null),
        ("DeadlyTraps", "skull", SymbolTint.Deadly, 0, null),
        ("DeepBurn", "flame", SymbolTint.Fire, 0, "variator_deepburn"),
        ("DontMakeNoise", "volume-x", SymbolTint.None, 0, null),
        ("DualRandomSecondaryObjective", "list-todo", SymbolTint.None, 0, null),
        ("EasyMode", "armchair", SymbolTint.None, 0, null),
        ("EnragedEnemies", "angry", SymbolTint.Deadly, 0, null),
        ("ExitRush", "siren", SymbolTint.Deadly, 0, "variator_exitrush"),
        ("ExplosiveMines", "bomb", SymbolTint.None, 0, "variator_explosivemines"),
        ("FindTheRadio", "radio", SymbolTint.None, 0, "variator_findtheradio"),
        ("FindTheTelevision", "tv", SymbolTint.None, 0, "variator_findthetelevision_amelia"),
        ("FireMines", "bomb", SymbolTint.Fire, 0, "variator_firemines"),
        ("FireTraps", "triangle-alert", SymbolTint.Fire, 0, "variator_firetraps"),
        ("FlameThrowerTraps", "flame", SymbolTint.Fire, 0, "variator_flamethrowertraps"),
        ("FrancoTime", "crown", SymbolTint.Prime, 0, "variator_franco"),
        ("GenericCollectBoxesSecondaryObjective", "package", SymbolTint.None, 0, "variator_secondary_collectlargeevidence"),
        ("GenericFrequencyMatchSecondaryObjective", "audio-waveform", SymbolTint.None, 0, "variator_secondary_decryptbroadcast"),
        ("GlassDamage", "slice", SymbolTint.Deadly, 0, "variator_glassdamage"),
        ("HealthSickness", "heart-crack", SymbolTint.Deadly, 0, "variator_healthsickness"),
        ("HighDoorVariators", "door-open", SymbolTint.None, 0, null),
        ("HighEnemyDensity", "users-round", SymbolTint.None, 0, "variator_highdensity"),
        ("HudImmersion", "user-x", SymbolTint.None, 0, "variator_immersion"),
        ("Hunt", "swords", SymbolTint.Deadly, 0, "variator_hunt"),
        ("Insane1", "brain", SymbolTint.Deadly, 0, null),
        ("Insane_TrialMaker", "brain", SymbolTint.Deadly, 0, "variator_psychosurgery"),
        ("Inventory_Minus1", "backpack", SymbolTint.None, 0, "variator_inventory_minus1"),
        ("Inventory_Minus2", "backpack", SymbolTint.None, 2, "variator_inventory_minus2"),
        ("Jaeger", "crosshair", SymbolTint.Deadly, 0, "variator_jaeger"),
        ("KressTime", "crown", SymbolTint.Prime, 0, "variator_kresstime"),
        ("LargeGiftsSecondaryObj", "gift", SymbolTint.None, 0, null),
        ("LevelOne", "gauge", SymbolTint.None, 0, "variator_levelone"),
        ("LiliyaTime", "crown", SymbolTint.Prime, 0, "variator_liliya"),
        ("LimitedIntel", "eye-off", SymbolTint.None, 0, null),
        ("LimitedItems", "package-minus", SymbolTint.None, 0, "variator_limiteditems"),
        ("LimitedItems2", "package-minus", SymbolTint.None, 2, "variator_limiteditems"),
        ("LockedItems", "lock", SymbolTint.None, 0, "variator_lockedcontainer"),
        ("LowEnemyDensity", "user-round", SymbolTint.None, 0, "variator_lowenemydensity"),
        ("MandatorySecondaryObjective", "list-checks", SymbolTint.None, 0, "variator_mandatorysecondary"),
        ("MirrorWorld", "flip-horizontal-2", SymbolTint.None, 0, "variator_mirrorworld"),
        ("MoreImposters", "drama", SymbolTint.None, 0, null),
        ("MorePitchers", "target", SymbolTint.None, 0, "variator_morepitchers"),
        ("MorePushers", "hand", SymbolTint.None, 0, "variator_morepushers"),
        ("MoreTraps", "triangle-alert", SymbolTint.None, 0, null),
        ("MoreTraps2", "triangle-alert", SymbolTint.None, 2, "variator_traps"),
        ("NOJaeger", "crosshair", SymbolTint.Off, 0, null),
        ("NPCTraps", "triangle-alert", SymbolTint.Prime, 0, null),
        ("NauseaTraps", "triangle-alert", SymbolTint.Toxic, 0, "variator_nauseatraps"),
        ("NoIntel", "eye-off", SymbolTint.None, 0, "variator_nointel"),
        ("NoItems", "package-x", SymbolTint.None, 0, "variator_noitems"),
        ("NoJaeger", "crosshair", SymbolTint.Off, 0, null),
        ("NoPerks", "circle-slash", SymbolTint.Off, 0, null),
        ("NoPlaceToHide", "eye", SymbolTint.None, 0, "variator_lesshidespot"),
        ("NoPlaceToHide2", "eye", SymbolTint.None, 2, "variator_lesshidespot"),
        ("NoPlayerUpgrades", "scroll", SymbolTint.Off, 0, "variator_noupgrades"),
        ("NoRadio", "mic-off", SymbolTint.None, 0, null),
        ("NoRadio_Escalation", "mic-off", SymbolTint.None, 0, null),
        ("NoRigUpgrades", "wrench", SymbolTint.None, 0, "variator_norigupgrades"),
        ("NoRigs", "wrench", SymbolTint.Off, 0, null),
        ("NoRunning", "footprints", SymbolTint.Off, 0, "variator_norun"),
        ("NoTechItems", "cpu", SymbolTint.Off, 0, "variator_notechnicals"),
        ("PadLockedDoors", "lock-keyhole", SymbolTint.None, 0, "variator_doorpadlocked"),
        ("PadlockedDoors", "lock-keyhole", SymbolTint.None, 0, "variator_doorpadlocked"),
        ("PermanentDamage", "heart-off", SymbolTint.Deadly, 0, "variator_permanentdamage"),
        ("PermanentHallucinations", "ghost", SymbolTint.Psy, 0, "variator_permahallucination"),
        ("PermanentMines", "bomb", SymbolTint.Deadly, 0, null),
        ("PrimeAssetTraps", "triangle-alert", SymbolTint.Prime, 0, "variator_primeassettraps"),
        ("PrimeRoulette", "dices", SymbolTint.Prime, 0, "variator_primeroulette"),
        ("PrimeTime", "crown", SymbolTint.Prime, 0, "variator_primetime"),
        ("PsychosisDamage", "brain", SymbolTint.Psy, 0, null),
        ("PsychosisMines", "bomb", SymbolTint.Psy, 0, null),
        ("Psychosis_Hard", "brain", SymbolTint.Psy, 0, "variator_psychosishard"),
        ("RigsOnCorpses", "bone", SymbolTint.None, 0, "variator_rigsoncorpses"),
        ("Rigs_ExtendedCooldown", "timer", SymbolTint.None, 0, "variator_rigs_extendedcooldown"),
        ("Rigs_InfiniteCooldown", "timer-off", SymbolTint.None, 0, "variator_rigs_extendedcooldown"),
        ("RollingGates_CloseAfterPassage", "arrow-down-to-line", SymbolTint.None, 0, "variator_rollinggates"),
        ("RollingGates_Sound", "volume-2", SymbolTint.None, 0, "variator_rollinggates_sound"),
        ("RollingGates_Timed", "timer", SymbolTint.None, 0, null),
        ("RollingGates_Toaster", "zap", SymbolTint.Fire, 0, "variator_rollinggates_toaster"),
        ("RollingGates_Unlockable", "radio-receiver", SymbolTint.None, 0, "variator_rollinggates"),
        ("SanitizationProcess", "biohazard", SymbolTint.Toxic, 0, null),
        ("SecurityCameras", "cctv", SymbolTint.None, 0, "variator_securitycameras"),
        ("ShutTheValves", "circle-gauge", SymbolTint.None, 0, null),
        ("SoundTraps", "volume-2", SymbolTint.Deadly, 0, "variator_soundtraps"),
        ("StrongerEnemies1", "biceps-flexed", SymbolTint.None, 0, "variator_enemy01"),
        ("StrongerEnemies2", "biceps-flexed", SymbolTint.None, 2, "variator_enemy02"),
        ("TogetherWeAreStronger", "handshake", SymbolTint.None, 0, "variator_together"),
        ("TrappedDoors", "door-closed-locked", SymbolTint.Deadly, 0, null),
        ("Ultimate", "star", SymbolTint.Prime, 0, null),
        ("Ultimate2", "star", SymbolTint.Prime, 2, null),
        ("Ultimate3", "star", SymbolTint.Prime, 3, null),
        ("VoiceDisturbance", "ear-off", SymbolTint.Psy, 0, "variator_voicedisturbance"),
        ("VoiceDisturbance_Escalation", "ear-off", SymbolTint.Psy, 0, null),
    };

    static readonly Dictionary<string, ModifierSymbol> Table = Build();

    /// <summary>Every id of the table, as written (two pairs differ only in case: they share one symbol each).</summary>
    public static IReadOnlyCollection<string> Ids { get; } = Rows.Select(r => r.Id).ToArray();

    public static ModifierSymbol For(string id)
    {
        if (Table.TryGetValue(id, out var symbol)) return symbol;
        var end = id.Length;
        while (end > 0 && id[end - 1] is >= '0' and <= '9') end--;
        if (end > 0 && end < id.Length && int.TryParse(id.AsSpan(end), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var level)
            && level >= 2)
        {
            // The bare base, else the family's first numbered row ("StrongerEnemies3" takes "StrongerEnemies1"'s glyph and tint).
            if (Table.TryGetValue(id[..end], out var baseSymbol) || Table.TryGetValue(id[..end] + "1", out baseSymbol))
                return baseSymbol with { Level = level, ArtShowsLevel = false };
        }
        return new ModifierSymbol(Fallback, SymbolTint.None, 0);
    }

    static Dictionary<string, ModifierSymbol> Build()
    {
        // Art tells the level apart when no row of another level uses the same file (case-only duplicate ids are one row).
        var levelsOfArt = Rows.Where(r => r.Art is not null).GroupBy(r => r.Art!).ToDictionary(g => g.Key, g => g.Select(r => r.Level).Distinct().Count());
        var table = new Dictionary<string, ModifierSymbol>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, glyph, tint, level, art) in Rows)
            table[id] = new ModifierSymbol(glyph, tint, level, art, art is not null && levelsOfArt[art] == 1);
        return table;
    }
}
