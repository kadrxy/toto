namespace TrialsOverlay.Core.Tests;

// The Kısayollar tab's strings (plan 2026-12-23 keys and background, Task 3): Turkish is the source; the English file and the compiled
// English agree. KeyInUse names the other action through its one placeholder, {action}. The other eight locale files hold their own
// translations (LocaleFilesTests checks each holds every key with the compiled English placeholders).
[Collection("Language")]
public class KeysTextTests
{
    static readonly string[] Keys =
        { "SettingsKeys", "KeyHide", "KeyInfo", "KeyQuick", "KeyPress", "KeyNeedsTwo", "KeyReserved", "KeyInUse", "KeyTaken" };

    // The nine texts in the active language, KeyInUse naming that language's quick entry action.
    static string[] Texts() =>
    [
        WindowText.SettingsKeys, WindowText.KeyHide, WindowText.KeyInfo, WindowText.KeyQuick, WindowText.KeyPress, WindowText.KeyNeedsTwo,
        WindowText.KeyReserved, WindowText.KeyInUse(WindowText.KeyQuick), WindowText.KeyTaken,
    ];

    [Fact] public void Texts_Turkish() => Assert.Equal(
    [
        "Kısayollar", "Gizle / göster", "Bilgi satırı", "Hızlı kod girişi", "Tuşa bas…", "Bu tuş Ctrl, Shift ve Alt'tan ikisiyle atanabilir",
        "Bu tuş atanamaz", "Bu tuş Hızlı kod girişi için atanmış", "Bu tuşu başka bir uygulama kullanıyor",
    ], Texts());

    [Fact] public void Texts_English()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(Locales.English, TestLanguage.Load(Locales.English), null));
            Assert.Equal(
            [
                "Shortcuts", "Hide / show", "Info row", "Quick code entry", "Press a key…", "This key needs two of Ctrl, Shift and Alt",
                "This key can't be assigned", "This key is already set for Quick code entry", "Another app is using this key",
            ], Texts());
        }
        finally
        {
            Strings.Use(previous);
        }
    }

    // Compiled: every key is there; KeyInUse puts the action's name at its end, the other eight hold no placeholder.
    [Fact] public void Texts_CompiledEnglish_HasEveryKey_PlaceholderOnlyInKeyInUse()
    {
        foreach (var key in Keys)
        {
            Assert.True(EnglishText.All.TryGetValue(key, out var text), key + " is not compiled");
            if (key == "KeyInUse") Assert.Equal("This key is already set for {action}", text);
            else Assert.DoesNotContain("{", text);
        }
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(Locales.English, null, null));
            Assert.EndsWith("X", WindowText.KeyInUse("X"));
            Assert.DoesNotContain("{", WindowText.KeyInUse("X"));
        }
        finally
        {
            Strings.Use(previous);
        }
    }
}
