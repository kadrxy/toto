namespace TrialsOverlay.Core.Tests;

// Background mode's strings (plan 2026-12-23 keys and background, Task 4): the Genel switch, the tray menu's Aç and Çık (its third item is
// UpdateRestart) and the balloon; and the start with Windows switch under it (Task 5). Turkish is the source; the English file and the
// compiled English agree. None holds a placeholder. The other eight locale files hold their own translations (LocaleFilesTests checks
// each holds every key).
[Collection("Language")]
public class BackgroundTextTests
{
    static readonly string[] Keys = { "BackgroundSetting", "TrayOpen", "TrayExit", "TrayNotice", "StartupSetting" };

    // The five texts in the active language.
    static string[] Texts() => [WindowText.BackgroundSetting, WindowText.TrayOpen, WindowText.TrayExit, WindowText.TrayNotice, WindowText.StartupSetting];

    [Fact] public void Texts_Turkish() => Assert.Equal(
        ["Kapatınca arka planda çalışsın", "Aç", "Çık", "Arka planda çalışmaya devam ediyor", "Windows açılınca başlasın"], Texts());

    [Fact] public void Texts_English()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(Locales.English, TestLanguage.Load(Locales.English), null));
            Assert.Equal(["Keep running in the background when closed", "Open", "Exit", "Still running in the background", "Start with Windows"], Texts());
        }
        finally
        {
            Strings.Use(previous);
        }
    }

    // Compiled: every key is there, none with a placeholder, and with no locale file the five texts are the compiled ones.
    [Fact] public void Texts_CompiledEnglish_HasEveryKeyWithNoPlaceholder()
    {
        foreach (var key in Keys)
        {
            Assert.True(EnglishText.All.TryGetValue(key, out var text), key + " is not compiled");
            Assert.DoesNotContain("{", text);
        }
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(Locales.English, null, null));
            Assert.Equal(Keys.Select(k => EnglishText.All[k]), Texts());
        }
        finally
        {
            Strings.Use(previous);
        }
    }
}
