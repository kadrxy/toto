using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class KeyBindingsTests
{
    static readonly KeyChord F1 = new(0x70, KeyMods.None);
    static readonly KeyChord F6 = new(0x75, KeyMods.None);
    static readonly KeyChord F8 = new(0x77, KeyMods.None);

    [Fact]
    public void Default_IsTodaysKeys()
    {
        Assert.Equal(new KeyChord(0x48, KeyMods.Ctrl | KeyMods.Shift), KeyBindings.Default.Hide);
        Assert.Equal(new KeyChord(0x71, KeyMods.None), KeyBindings.Default.Info);
        Assert.Equal(new KeyChord(0x70, KeyMods.None), KeyBindings.Default.Quick);
    }

    [Theory, InlineData(KeyAction.Hide), InlineData(KeyAction.Info), InlineData(KeyAction.Quick)]
    public void Indexer_And_With(KeyAction action)
    {
        var chord = new KeyChord(0x4B, KeyMods.Ctrl | KeyMods.Alt);
        var changed = KeyBindings.Default.With(action, chord);
        Assert.Equal(chord, changed[action]);
        foreach (var other in new[] { KeyAction.Hide, KeyAction.Info, KeyAction.Quick }.Where(a => a != action))
            Assert.Equal(KeyBindings.Default[other], changed[other]);
    }

    [Fact]
    public void Holder_FindsTheOtherAction()
    {
        Assert.Equal(KeyAction.Quick, KeyBindings.Default.Holder(F1, KeyAction.Hide));
        Assert.Null(KeyBindings.Default.Holder(F1, KeyAction.Quick));
    }

    [Fact]
    public void Read_ParsesTheThreeTexts()
    {
        var k = KeyBindings.Read("Ctrl+Alt+K", "F7", "Ctrl+Shift+PgDn");
        Assert.Equal(new KeyChord(0x4B, KeyMods.Ctrl | KeyMods.Alt), k.Hide);
        Assert.Equal(new KeyChord(0x76, KeyMods.None), k.Info);
        Assert.Equal(new KeyChord(0x22, KeyMods.Ctrl | KeyMods.Shift), k.Quick);
    }

    [Theory]
    [InlineData("A")] [InlineData("Shift+W")] [InlineData("F12")] [InlineData("garbage")] [InlineData("")] [InlineData(null)] [InlineData("Alt+F4")]
    public void Read_BadOrNotOk_TakesThatDefault(string? bad)
    {
        var d = KeyBindings.Default;
        var hide = KeyBindings.Read(bad, "F7", "F8");
        Assert.Equal((d.Hide, new KeyChord(0x76, KeyMods.None), F8), (hide.Hide, hide.Info, hide.Quick));
        var info = KeyBindings.Read("Ctrl+Alt+K", bad, "F8");
        Assert.Equal((new KeyChord(0x4B, KeyMods.Ctrl | KeyMods.Alt), d.Info, F8), (info.Hide, info.Info, info.Quick));
        var quick = KeyBindings.Read("Ctrl+Alt+K", "F7", bad);
        Assert.Equal((new KeyChord(0x4B, KeyMods.Ctrl | KeyMods.Alt), new KeyChord(0x76, KeyMods.None), d.Quick), (quick.Hide, quick.Info, quick.Quick));
    }

    [Fact]
    public void Read_SharedChord_AllDefaults()
    {
        Assert.Equal(KeyBindings.Default, KeyBindings.Read("F7", "F7", "F8"));
        Assert.Equal(KeyBindings.Default, KeyBindings.Read("A", "Ctrl+Shift+H", "F8"));
    }

    [Fact]
    public void Normalized_SameRules()
    {
        var bad = new KeyBindings(new KeyChord(0x41, KeyMods.None), F6, F8);
        Assert.Equal(new KeyBindings(KeyBindings.Default.Hide, F6, F8), bad.Normalized());
        Assert.Equal(KeyBindings.Default, new KeyBindings(KeyBindings.Default.Hide, F6, F6).Normalized());
        Assert.Equal(KeyBindings.Default, KeyBindings.Default.Normalized());
    }

    [Fact]
    public void Judge_Table()
    {
        var d = KeyBindings.Default;
        Assert.Equal((KeyVerdict.Same, (KeyAction?)null), KeyBindings.Judge(d, KeyAction.Quick, F1, _ => true));
        Assert.Equal((KeyVerdict.Ok, (KeyAction?)null), KeyBindings.Judge(d, KeyAction.Quick, F6, _ => true));
        Assert.Equal((KeyVerdict.Taken, (KeyAction?)null), KeyBindings.Judge(d, KeyAction.Quick, F6, _ => false));
        Assert.Equal((KeyVerdict.InUse, (KeyAction?)KeyAction.Quick), KeyBindings.Judge(d, KeyAction.Hide, F1, _ => true));
        Assert.Equal(KeyVerdict.NeedsTwo, KeyBindings.Judge(d, KeyAction.Info, new KeyChord(0x41, KeyMods.None), _ => true).Verdict);
        Assert.Equal(KeyVerdict.Reserved, KeyBindings.Judge(d, KeyAction.Info, new KeyChord(0x7B, KeyMods.None), _ => true).Verdict);
        Assert.Equal(KeyVerdict.Reserved, KeyBindings.Judge(d, KeyAction.Info, new KeyChord(0x73, KeyMods.Alt), _ => true).Verdict);
    }

    [Fact]
    public void Judge_ProbesOnlyAChordItWouldSave()
    {
        var d = KeyBindings.Default;
        var calls = 0;
        Func<KeyChord, bool> free = _ => { calls++; return true; };
        KeyBindings.Judge(d, KeyAction.Quick, F1, free);
        KeyBindings.Judge(d, KeyAction.Info, new KeyChord(0x41, KeyMods.None), free);
        KeyBindings.Judge(d, KeyAction.Info, new KeyChord(0x7B, KeyMods.None), free);
        KeyBindings.Judge(d, KeyAction.Hide, F1, free);
        Assert.Equal(0, calls);
        KeyBindings.Judge(d, KeyAction.Quick, F6, free);
        Assert.Equal(1, calls);
        KeyBindings.Judge(d, KeyAction.Quick, F6, _ => { calls++; return false; });
        Assert.Equal(2, calls);
    }
}
