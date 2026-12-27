namespace TrialsOverlay.Core;

/// <summary>The modifier keys of a chord. Build one flag by flag from the keys held, never by a cast: Ctrl 1, Shift 2, Alt 4 differ from WPF's ModifierKeys and the MOD_* values.</summary>
[Flags]
public enum KeyMods
{
    None = 0,
    Ctrl = 1,
    Shift = 2,
    Alt = 4,
}

/// <summary>Whether a chord may be a system-wide shortcut: Ok, NeedsTwo (a letter, digit, numpad or navigation key needs two modifiers) or Reserved (a key the game or Windows needs).</summary>
public enum KeyRule
{
    Ok,
    NeedsTwo,
    Reserved,
}

/// <summary>
/// A system-wide shortcut: a virtual key and the modifiers held with it. F1-F11 take any modifiers (Alt+F4 alone is reserved); a letter, digit, numpad digit,
/// Ins, Home, End, PgUp or PgDn needs at least two of Ctrl, Shift and Alt; every other key is reserved so the shortcut never takes a key the game needs.
/// Reads only its own fields.
/// </summary>
public readonly record struct KeyChord(uint Key, KeyMods Mods)
{
    const uint F1 = 0x70, F4 = 0x73, F11 = 0x7A;

    /// <summary>The chord as text: Ctrl, Shift, Alt (the held ones, in that order), then the key's name, joined by "+"; "?" for a key with no name.</summary>
    public string Text => Prefix(Mods) + (Name(Key) ?? "?");

    /// <summary>The held modifiers, each followed by "+" (Ctrl, Shift, Alt in that order); "" when none is held.</summary>
    static string Prefix(KeyMods mods) =>
        (mods.HasFlag(KeyMods.Ctrl) ? "Ctrl+" : "") + (mods.HasFlag(KeyMods.Shift) ? "Shift+" : "") + (mods.HasFlag(KeyMods.Alt) ? "Alt+" : "");

    /// <summary>The RegisterHotKey modifiers as held, always with no-repeat (Ctrl+Shift+H: 0x4006).</summary>
    public uint Modifiers =>
        (Mods.HasFlag(KeyMods.Ctrl) ? IslandKeys.ModControl : 0) | (Mods.HasFlag(KeyMods.Shift) ? IslandKeys.ModShift : 0)
        | (Mods.HasFlag(KeyMods.Alt) ? IslandKeys.ModAlt : 0) | IslandKeys.ModNoRepeat;

    /// <summary>The rule for this chord: see the type's summary. A chord with a modifier bit outside Ctrl, Shift and Alt is Reserved.</summary>
    public KeyRule Check()
    {
        if (Name(Key) is null || ((int)Mods & ~(int)(KeyMods.Ctrl | KeyMods.Shift | KeyMods.Alt)) != 0) return KeyRule.Reserved;
        if (Key is >= F1 and <= F11) return Key == F4 && Mods == KeyMods.Alt ? KeyRule.Reserved : KeyRule.Ok;
        var held = ((int)Mods & 1) + (((int)Mods >> 1) & 1) + (((int)Mods >> 2) & 1);
        return held >= 2 ? KeyRule.Ok : KeyRule.NeedsTwo;
    }

    /// <summary>The name of a key the shortcuts can use, or null: F1-F11, A-Z, 0-9, Num 0-9, Ins, Home, End, PgUp, PgDn.</summary>
    public static string? Name(uint virtualKey) => virtualKey switch
    {
        >= 0x70 and <= 0x7A => "F" + (virtualKey - 0x70 + 1),
        >= 0x41 and <= 0x5A => ((char)virtualKey).ToString(),
        >= 0x30 and <= 0x39 => ((char)virtualKey).ToString(),
        >= 0x60 and <= 0x69 => "Num " + (virtualKey - 0x60),
        0x2D => "Ins",
        0x24 => "Home",
        0x23 => "End",
        0x21 => "PgUp",
        0x22 => "PgDn",
        _ => null,
    };

    /// <summary>
    /// Reads a chord's text: whitespace ignored, case ignored, parts split on "+"; the last part is a key name, the parts before it each one of ctrl, shift or alt
    /// (any order, each at most once). Anything else (an empty part, an unknown key, a modifier as the key or after it) is false.
    /// </summary>
    public static bool TryParse(string? text, out KeyChord chord)
    {
        chord = default;
        if (string.IsNullOrEmpty(text)) return false;
        var parts = new string(text.Where(c => !char.IsWhiteSpace(c)).ToArray()).Split('+');
        var mods = KeyMods.None;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            var mod = parts[i].ToLowerInvariant() switch
            {
                "ctrl" => KeyMods.Ctrl,
                "shift" => KeyMods.Shift,
                "alt" => KeyMods.Alt,
                _ => KeyMods.None,
            };
            if (mod == KeyMods.None || mods.HasFlag(mod)) return false;
            mods |= mod;
        }
        var key = parts[^1];
        if (key.Length == 0) return false;
        foreach (var vk in Named)
            if (string.Equals(Name(vk)!.Replace(" ", ""), key, StringComparison.OrdinalIgnoreCase))
            {
                chord = new KeyChord(vk, mods);
                return true;
            }
        return false;
    }

    /// <summary>The held modifiers followed by an ellipsis ("Ctrl+Shift+…") while a chord is being captured; "" when none is held.</summary>
    public static string Pending(KeyMods held) => held == KeyMods.None ? "" : Prefix(held) + "…";

    static readonly uint[] Named = BuildNamed();

    /// <summary>
    /// Every chord a user can bind (<see cref="Check"/> gives Ok): the named keys in virtual-key order, each with its modifier sets in
    /// <see cref="KeyMods"/> order. A keycap that must hold any of them measures these texts.
    /// </summary>
    public static IReadOnlyList<KeyChord> Bindable { get; } = BuildBindable();

    static uint[] BuildNamed()
    {
        var keys = new List<uint>();
        for (uint vk = 0; vk <= 0xFF; vk++)
            if (Name(vk) is not null) keys.Add(vk);
        return [.. keys];
    }

    static KeyChord[] BuildBindable()
    {
        var chords = new List<KeyChord>();
        foreach (var vk in Named)
            for (var mods = KeyMods.None; mods <= (KeyMods.Ctrl | KeyMods.Shift | KeyMods.Alt); mods++)
                if (new KeyChord(vk, mods).Check() == KeyRule.Ok) chords.Add(new KeyChord(vk, mods));
        return [.. chords];
    }
}
