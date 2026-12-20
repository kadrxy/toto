namespace TrialsOverlay.Core;

/// <summary>The ink family of a modifier symbol (the tint table of the island designs).</summary>
public enum SymbolTint { None, Fire, Cold, Psy, Toxic, Deadly, Prime, Off }

/// <summary>One modifier's symbol: a glyph name (see <see cref="ModifierGlyphs"/>), its tint and its level (0 draws no digit).</summary>
public sealed record ModifierSymbol(string Glyph, SymbolTint Tint, int Level);

/// <summary>
/// The modifier id to symbol table. The data is tools/modifier-glyphs.json (made by tools/make-glyphs.py from lucide-static 1.85.0, ISC);
/// the tests pin this file to it. Lookup is without case; an id ending in a number of 2 or more whose base is in the table takes the
/// base's glyph and tint with that level; anything else gets the fallback.
/// </summary>
public static class ModifierIcons
{
    public const string Fallback = "circle-help";

    static readonly (string Id, string Glyph, SymbolTint Tint, int Level)[] Rows =
    {
        ("BadTrip1", "pill", SymbolTint.Psy, 0),
        ("BadTrip2", "pill", SymbolTint.Psy, 2),
        ("BarricadedDoors", "fence", SymbolTint.None, 0),
        ("Bleeding", "droplet", SymbolTint.Deadly, 0),
        ("BlockedDoors", "door-closed", SymbolTint.None, 0),
        ("BlockedPaths", "construction", SymbolTint.None, 0),
        ("BlockedRollingGates", "square-x", SymbolTint.None, 0),
        ("BloodDonations", "droplets", SymbolTint.Deadly, 0),
        ("BombStrapped", "alarm-clock", SymbolTint.Deadly, 0),
        ("BreakTVs", "monitor-x", SymbolTint.None, 0),
        ("BurningBarrelSecondaryObjective", "flame-kindling", SymbolTint.Fire, 0),
        ("ChemicalShock", "biohazard", SymbolTint.Toxic, 0),
        ("ColdMines", "bomb", SymbolTint.Cold, 0),
        ("ColdSnap", "cloud-snow", SymbolTint.Cold, 0),
        ("ColdTraps", "triangle-alert", SymbolTint.Cold, 0),
        ("ColdTrial", "thermometer-snowflake", SymbolTint.Cold, 0),
        ("CollectFromCorpses", "heart", SymbolTint.Deadly, 0),
        ("CollectFromCorpsesHUNT", "heart", SymbolTint.Deadly, 0),
        ("CollectGenericSchematics", "scroll-text", SymbolTint.None, 0),
        ("CollectGifts", "gift", SymbolTint.None, 0),
        ("CollectPendants", "gem", SymbolTint.None, 0),
        ("CollectPosters", "image", SymbolTint.None, 0),
        ("CollectRats", "rat", SymbolTint.None, 0),
        ("DamageDisableRigs", "zap-off", SymbolTint.None, 0),
        ("DamageRestartRigs", "rotate-ccw", SymbolTint.None, 0),
        ("DeadlyPrimeAsset", "crown", SymbolTint.Deadly, 0),
        ("DeadlyTraps", "skull", SymbolTint.Deadly, 0),
        ("DeepBurn", "flame", SymbolTint.Fire, 0),
        ("DontMakeNoise", "volume-x", SymbolTint.None, 0),
        ("DualRandomSecondaryObjective", "list-todo", SymbolTint.None, 0),
        ("EasyMode", "armchair", SymbolTint.None, 0),
        ("EnragedEnemies", "angry", SymbolTint.Deadly, 0),
        ("ExitRush", "siren", SymbolTint.Deadly, 0),
        ("ExplosiveMines", "bomb", SymbolTint.None, 0),
        ("FindTheRadio", "radio", SymbolTint.None, 0),
        ("FindTheTelevision", "tv", SymbolTint.None, 0),
        ("FireMines", "bomb", SymbolTint.Fire, 0),
        ("FireTraps", "triangle-alert", SymbolTint.Fire, 0),
        ("FlameThrowerTraps", "flame", SymbolTint.Fire, 0),
        ("FrancoTime", "crown", SymbolTint.Prime, 0),
        ("GenericCollectBoxesSecondaryObjective", "package", SymbolTint.None, 0),
        ("GenericFrequencyMatchSecondaryObjective", "audio-waveform", SymbolTint.None, 0),
        ("GlassDamage", "slice", SymbolTint.Deadly, 0),
        ("HealthSickness", "heart-crack", SymbolTint.Deadly, 0),
        ("HighDoorVariators", "door-open", SymbolTint.None, 0),
        ("HighEnemyDensity", "users-round", SymbolTint.None, 0),
        ("HudImmersion", "user-x", SymbolTint.None, 0),
        ("Hunt", "swords", SymbolTint.Deadly, 0),
        ("Insane1", "brain", SymbolTint.Deadly, 0),
        ("Insane_TrialMaker", "brain", SymbolTint.Deadly, 0),
        ("Inventory_Minus1", "backpack", SymbolTint.None, 0),
        ("Inventory_Minus2", "backpack", SymbolTint.None, 2),
        ("Jaeger", "crosshair", SymbolTint.Deadly, 0),
        ("KressTime", "crown", SymbolTint.Prime, 0),
        ("LargeGiftsSecondaryObj", "gift", SymbolTint.None, 0),
        ("LevelOne", "gauge", SymbolTint.None, 0),
        ("LiliyaTime", "crown", SymbolTint.Prime, 0),
        ("LimitedIntel", "eye-off", SymbolTint.None, 0),
        ("LimitedItems", "package-minus", SymbolTint.None, 0),
        ("LimitedItems2", "package-minus", SymbolTint.None, 2),
        ("LockedItems", "lock", SymbolTint.None, 0),
        ("LowEnemyDensity", "user-round", SymbolTint.None, 0),
        ("MandatorySecondaryObjective", "list-checks", SymbolTint.None, 0),
        ("MirrorWorld", "flip-horizontal-2", SymbolTint.None, 0),
        ("MoreImposters", "drama", SymbolTint.None, 0),
        ("MorePitchers", "target", SymbolTint.None, 0),
        ("MorePushers", "hand", SymbolTint.None, 0),
        ("MoreTraps", "triangle-alert", SymbolTint.None, 0),
        ("MoreTraps2", "triangle-alert", SymbolTint.None, 2),
        ("NOJaeger", "crosshair", SymbolTint.Off, 0),
        ("NPCTraps", "triangle-alert", SymbolTint.Prime, 0),
        ("NauseaTraps", "triangle-alert", SymbolTint.Toxic, 0),
        ("NoIntel", "eye-off", SymbolTint.None, 0),
        ("NoItems", "package-x", SymbolTint.None, 0),
        ("NoJaeger", "crosshair", SymbolTint.Off, 0),
        ("NoPerks", "circle-slash", SymbolTint.Off, 0),
        ("NoPlaceToHide", "eye", SymbolTint.None, 0),
        ("NoPlaceToHide2", "eye", SymbolTint.None, 2),
        ("NoPlayerUpgrades", "scroll", SymbolTint.Off, 0),
        ("NoRadio", "mic-off", SymbolTint.None, 0),
        ("NoRadio_Escalation", "mic-off", SymbolTint.None, 0),
        ("NoRigUpgrades", "wrench", SymbolTint.None, 0),
        ("NoRigs", "wrench", SymbolTint.Off, 0),
        ("NoRunning", "footprints", SymbolTint.Off, 0),
        ("NoTechItems", "cpu", SymbolTint.Off, 0),
        ("PadLockedDoors", "lock-keyhole", SymbolTint.None, 0),
        ("PadlockedDoors", "lock-keyhole", SymbolTint.None, 0),
        ("PermanentDamage", "heart-off", SymbolTint.Deadly, 0),
        ("PermanentHallucinations", "ghost", SymbolTint.Psy, 0),
        ("PermanentMines", "bomb", SymbolTint.Deadly, 0),
        ("PrimeAssetTraps", "triangle-alert", SymbolTint.Prime, 0),
        ("PrimeRoulette", "dices", SymbolTint.Prime, 0),
        ("PrimeTime", "crown", SymbolTint.Prime, 0),
        ("PsychosisDamage", "brain", SymbolTint.Psy, 0),
        ("PsychosisMines", "bomb", SymbolTint.Psy, 0),
        ("Psychosis_Hard", "brain", SymbolTint.Psy, 0),
        ("RigsOnCorpses", "bone", SymbolTint.None, 0),
        ("Rigs_ExtendedCooldown", "timer", SymbolTint.None, 0),
        ("Rigs_InfiniteCooldown", "timer-off", SymbolTint.None, 0),
        ("RollingGates_CloseAfterPassage", "arrow-down-to-line", SymbolTint.None, 0),
        ("RollingGates_Sound", "volume-2", SymbolTint.None, 0),
        ("RollingGates_Timed", "timer", SymbolTint.None, 0),
        ("RollingGates_Toaster", "zap", SymbolTint.Fire, 0),
        ("RollingGates_Unlockable", "radio-receiver", SymbolTint.None, 0),
        ("SanitizationProcess", "biohazard", SymbolTint.Toxic, 0),
        ("SecurityCameras", "cctv", SymbolTint.None, 0),
        ("ShutTheValves", "circle-gauge", SymbolTint.None, 0),
        ("SoundTraps", "volume-2", SymbolTint.Deadly, 0),
        ("StrongerEnemies1", "biceps-flexed", SymbolTint.None, 0),
        ("StrongerEnemies2", "biceps-flexed", SymbolTint.None, 2),
        ("TogetherWeAreStronger", "handshake", SymbolTint.None, 0),
        ("TrappedDoors", "door-closed-locked", SymbolTint.Deadly, 0),
        ("Ultimate", "star", SymbolTint.Prime, 0),
        ("Ultimate2", "star", SymbolTint.Prime, 2),
        ("Ultimate3", "star", SymbolTint.Prime, 3),
        ("VoiceDisturbance", "ear-off", SymbolTint.Psy, 0),
        ("VoiceDisturbance_Escalation", "ear-off", SymbolTint.Psy, 0),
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
                return baseSymbol with { Level = level };
        }
        return new ModifierSymbol(Fallback, SymbolTint.None, 0);
    }

    static Dictionary<string, ModifierSymbol> Build()
    {
        var table = new Dictionary<string, ModifierSymbol>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, glyph, tint, level) in Rows) table[id] = new ModifierSymbol(glyph, tint, level);
        return table;
    }
}
