using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class KeyChordTests
{
    const KeyMods C = KeyMods.Ctrl, S = KeyMods.Shift, A = KeyMods.Alt, N = KeyMods.None;

    static IEnumerable<(uint Vk, string Name)> Named()
    {
        for (uint i = 0; i < 11; i++) yield return (0x70 + i, "F" + (i + 1));
        for (uint i = 0; i < 26; i++) yield return (0x41 + i, ((char)('A' + i)).ToString());
        for (uint i = 0; i < 10; i++) yield return (0x30 + i, i.ToString());
        for (uint i = 0; i < 10; i++) yield return (0x60 + i, "Num " + i);
        yield return (0x2D, "Ins");
        yield return (0x24, "Home");
        yield return (0x23, "End");
        yield return (0x21, "PgUp");
        yield return (0x22, "PgDn");
    }

    [Theory]
    [InlineData(0x48u, C | S, "Ctrl+Shift+H")]
    [InlineData(0x71u, N, "F2")]
    [InlineData(0x22u, A | S | C, "Ctrl+Shift+Alt+PgDn")]
    [InlineData(0x60u, C | A, "Ctrl+Alt+Num 0")]
    [InlineData(0x30u, S | A, "Shift+Alt+0")]
    [InlineData(0x2Du, C | S, "Ctrl+Shift+Ins")]
    [InlineData(0x24u, C | A, "Ctrl+Alt+Home")]
    public void Text_ModifiersInOrder_ThenName(uint key, KeyMods mods, string text) => Assert.Equal(text, new KeyChord(key, mods).Text);

    [Fact]
    public void Name_EveryNamedKey()
    {
        foreach (var (vk, name) in Named()) Assert.Equal(name, KeyChord.Name(vk));
    }

    [Theory]
    [InlineData(0x7Bu)] [InlineData(0x1Bu)] [InlineData(0x09u)] [InlineData(0x0Du)] [InlineData(0x20u)] [InlineData(0x08u)] [InlineData(0x2Eu)]
    [InlineData(0x25u)] [InlineData(0x5Bu)] [InlineData(0x10u)] [InlineData(0xBAu)] [InlineData(0xDEu)] [InlineData(0u)]
    public void Name_Unnamed_IsNull(uint vk) => Assert.Null(KeyChord.Name(vk));

    [Fact]
    public void TryParse_EveryKeyWithAName_Parses()
    {
        for (uint vk = 0; vk <= 0xFF; vk++)
            if (KeyChord.Name(vk) is { } name)
            {
                Assert.True(KeyChord.TryParse(name, out var chord), name);
                Assert.Equal(new KeyChord(vk, KeyMods.None), chord);
            }
    }

    [Fact]
    public void TryParse_RoundTripsEveryNamedChord()
    {
        foreach (var (vk, _) in Named())
            for (var m = 0; m < 8; m++)
            {
                var chord = new KeyChord(vk, (KeyMods)m);
                Assert.True(KeyChord.TryParse(chord.Text, out var parsed), chord.Text);
                Assert.Equal(chord, parsed);
            }
    }

    [Theory]
    [InlineData("ctrl + shift + h", 0x48u, C | S)]
    [InlineData(" f2 ", 0x71u, N)]
    [InlineData("num 5", 0x65u, N)]
    [InlineData("NUM5", 0x65u, N)]
    [InlineData("alt+ctrl+pgdn", 0x22u, C | A)]
    public void TryParse_IgnoresCaseAndSpaces(string text, uint key, KeyMods mods)
    {
        Assert.True(KeyChord.TryParse(text, out var chord));
        Assert.Equal(new KeyChord(key, mods), chord);
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("+")] [InlineData("Ctrl+")] [InlineData("Ctrl")] [InlineData("Ctrl+Ctrl+H")]
    [InlineData("H+Ctrl")] [InlineData("Ctrl++H")] [InlineData("Ctrl+Shift+H+J")] [InlineData("F12")] [InlineData("Win+H")]
    [InlineData("Ctrl+Shift+Ğ")] [InlineData("?")] [InlineData("Ctrl+?")]
    public void TryParse_Rejects(string? text) => Assert.False(KeyChord.TryParse(text, out _));

    [Theory]
    [InlineData(0x70u, N, KeyRule.Ok)]
    [InlineData(0x7Au, C, KeyRule.Ok)]
    [InlineData(0x74u, C | S | A, KeyRule.Ok)]
    [InlineData(0x73u, N, KeyRule.Ok)]
    [InlineData(0x73u, A, KeyRule.Reserved)]
    [InlineData(0x73u, C | A, KeyRule.Ok)]
    [InlineData(0x7Bu, N, KeyRule.Reserved)]
    [InlineData(0x7Bu, C | S, KeyRule.Reserved)]
    [InlineData(0x41u, N, KeyRule.NeedsTwo)]
    [InlineData(0x57u, S, KeyRule.NeedsTwo)]
    [InlineData(0x41u, C | S, KeyRule.Ok)]
    [InlineData(0x30u, C | A, KeyRule.Ok)]
    [InlineData(0x65u, C, KeyRule.NeedsTwo)]
    [InlineData(0x22u, C | S, KeyRule.Ok)]
    [InlineData(0x2Du, A, KeyRule.NeedsTwo)]
    [InlineData(0x24u, S | A, KeyRule.Ok)]
    [InlineData(0x1Bu, C | S, KeyRule.Reserved)]
    [InlineData(0x09u, C | S, KeyRule.Reserved)]
    [InlineData(0x0Du, C | S, KeyRule.Reserved)]
    [InlineData(0x20u, C | S, KeyRule.Reserved)]
    [InlineData(0x08u, C | S, KeyRule.Reserved)]
    [InlineData(0x2Eu, C | S, KeyRule.Reserved)]
    [InlineData(0x25u, C | S, KeyRule.Reserved)]
    [InlineData(0x26u, C | S, KeyRule.Reserved)]
    [InlineData(0x5Bu, C | S, KeyRule.Reserved)]
    [InlineData(0xBAu, C | S, KeyRule.Reserved)]
    [InlineData(0x10u, C | S, KeyRule.Reserved)]
    [InlineData(0u, C | S, KeyRule.Reserved)]
    [InlineData(0x73u, A | (KeyMods)8, KeyRule.Reserved)]
    [InlineData(0x70u, (KeyMods)8, KeyRule.Reserved)]
    [InlineData(0x41u, C | S | (KeyMods)16, KeyRule.Reserved)]
    [InlineData(0x41u, C | (KeyMods)0x100, KeyRule.Reserved)]
    public void Check_Table(uint key, KeyMods mods, KeyRule rule) => Assert.Equal(rule, new KeyChord(key, mods).Check());

    [Theory]
    [InlineData(C | S, 0x4006u)] [InlineData(N, 0x4000u)] [InlineData(A, 0x4001u)] [InlineData(C | S | A, 0x4007u)]
    public void Modifiers_AlwaysNoRepeat(KeyMods mods, uint expected) => Assert.Equal(expected, new KeyChord(0x48, mods).Modifiers);

    [Fact]
    public void Pending_HeldModifiers()
    {
        Assert.Equal("", KeyChord.Pending(N));
        Assert.Equal("Ctrl+…", KeyChord.Pending(C));
        Assert.Equal("Ctrl+Shift+…", KeyChord.Pending(S | C));
        Assert.Equal("Ctrl+Shift+Alt+…", KeyChord.Pending(C | S | A));
        Assert.Equal("Alt+…", KeyChord.Pending(A));
    }

    [Fact]
    public void Text_UnnamedKey_NeverParses()
    {
        var chord = new KeyChord(0x7B, C);
        Assert.Equal("Ctrl+?", chord.Text);
        Assert.False(KeyChord.TryParse(chord.Text, out _));
    }

    // Final fix wave I1: the chords a keycap must hold. F1-F11 with any of the eight modifier sets but Alt+F4 (87), every other named key
    // with two or three of Ctrl, Shift and Alt (51 x 4): each once, each Ok, and nothing Ok left out.
    [Fact]
    public void Bindable_IsEveryOkChord()
    {
        var bindable = KeyChord.Bindable;
        Assert.Equal(87 + 51 * 4, bindable.Count);
        Assert.Equal(bindable.Count, bindable.Distinct().Count());
        Assert.All(bindable, chord => Assert.Equal(KeyRule.Ok, chord.Check()));
        var all = new HashSet<KeyChord>(bindable);
        foreach (var (vk, _) in Named())
            for (var mods = N; mods <= (C | S | A); mods++)
                Assert.Equal(new KeyChord(vk, mods).Check() == KeyRule.Ok, all.Contains(new KeyChord(vk, mods)));
        Assert.Contains(new KeyChord(0x60, C | S | A), bindable);
        Assert.DoesNotContain(new KeyChord(0x73, A), bindable);
    }
}
