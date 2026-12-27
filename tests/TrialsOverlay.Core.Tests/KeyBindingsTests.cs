using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class KeyBindingsTests
{
    static readonly KeyChord F2 = new(0x71, KeyMods.None);
    static readonly KeyChord F6 = new(0x75, KeyMods.None);
    static readonly KeyChord F7 = new(0x76, KeyMods.None);
    static readonly KeyChord CtrlAltK = new(0x4B, KeyMods.Ctrl | KeyMods.Alt);

    [Fact]
    public void Default_IsTodaysKeys()
    {
        Assert.Equal(new KeyChord(0x48, KeyMods.Ctrl | KeyMods.Shift), KeyBindings.Default.Hide);
        Assert.Equal(F2, KeyBindings.Default.Info);
    }

    [Theory, InlineData(KeyAction.Hide, KeyAction.Info), InlineData(KeyAction.Info, KeyAction.Hide)]
    public void Indexer_And_With(KeyAction action, KeyAction other)
    {
        var changed = KeyBindings.Default.With(action, CtrlAltK);
        Assert.Equal(CtrlAltK, changed[action]);
        Assert.Equal(KeyBindings.Default[other], changed[other]);
    }

    [Fact]
    public void Holder_FindsTheOtherAction()
    {
        Assert.Equal(KeyAction.Info, KeyBindings.Default.Holder(F2, KeyAction.Hide));
        Assert.Null(KeyBindings.Default.Holder(F2, KeyAction.Info));
    }

    [Fact]
    public void Read_ParsesTheTexts() => Assert.Equal(new KeyBindings(CtrlAltK, F7), KeyBindings.Read("Ctrl+Alt+K", "F7"));

    [Theory]
    [InlineData("A")] [InlineData("Shift+W")] [InlineData("F12")] [InlineData("garbage")] [InlineData("")] [InlineData(null)] [InlineData("Alt+F4")]
    public void Read_BadOrNotOk_TakesThatDefault(string? bad)
    {
        var d = KeyBindings.Default;
        Assert.Equal(new KeyBindings(d.Hide, F7), KeyBindings.Read(bad, "F7"));
        Assert.Equal(new KeyBindings(CtrlAltK, d.Info), KeyBindings.Read("Ctrl+Alt+K", bad));
    }

    [Fact]
    public void Read_SharedChord_AllDefaults()
    {
        Assert.Equal(KeyBindings.Default, KeyBindings.Read("F7", "F7"));
        // The bad text takes its default, which the other key already has.
        Assert.Equal(KeyBindings.Default, KeyBindings.Read("A", "Ctrl+Shift+H"));
    }

    [Fact]
    public void Normalized_SameRules()
    {
        var bad = new KeyBindings(new KeyChord(0x41, KeyMods.None), F6);
        Assert.Equal(new KeyBindings(KeyBindings.Default.Hide, F6), bad.Normalized());
        Assert.Equal(KeyBindings.Default, new KeyBindings(F6, F6).Normalized());
        Assert.Equal(KeyBindings.Default, KeyBindings.Default.Normalized());
    }

    [Fact]
    public void Judge_Table()
    {
        var d = KeyBindings.Default;
        Assert.Equal((KeyVerdict.Same, (KeyAction?)null), KeyBindings.Judge(d, KeyAction.Info, F2, _ => true));
        Assert.Equal((KeyVerdict.Ok, (KeyAction?)null), KeyBindings.Judge(d, KeyAction.Info, F6, _ => true));
        Assert.Equal((KeyVerdict.Taken, (KeyAction?)null), KeyBindings.Judge(d, KeyAction.Info, F6, _ => false));
        Assert.Equal((KeyVerdict.InUse, (KeyAction?)KeyAction.Info), KeyBindings.Judge(d, KeyAction.Hide, F2, _ => true));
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
        KeyBindings.Judge(d, KeyAction.Info, F2, free);
        KeyBindings.Judge(d, KeyAction.Info, new KeyChord(0x41, KeyMods.None), free);
        KeyBindings.Judge(d, KeyAction.Info, new KeyChord(0x7B, KeyMods.None), free);
        KeyBindings.Judge(d, KeyAction.Hide, F2, free);
        Assert.Equal(0, calls);
        KeyBindings.Judge(d, KeyAction.Info, F6, free);
        Assert.Equal(1, calls);
        KeyBindings.Judge(d, KeyAction.Info, F6, _ => { calls++; return false; });
        Assert.Equal(2, calls);
    }
}
