using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class LocalesTests
{
    [Fact]
    public void All_InPickerOrder() => Assert.Equal(
        new[] { "tr-TR", "en-US", "it-IT", "zh-CN", "ru-RU", "fr-FR", "de-DE", "es-ES", "pl-PL", "ar-SA" }, Locales.All);

    [Fact]
    public void NativeName_All()
    {
        Assert.Equal(
            new[] { "Türkçe", "English", "Italiano", "中文", "Русский", "Français", "Deutsch", "Español", "Polski", "العربية" },
            Locales.All.Select(Locales.NativeName));
        Assert.Equal("xx-XX", Locales.NativeName("xx-XX"));
    }

    [Theory]
    [InlineData("tr-TR", "tr-TR")]
    [InlineData("tr", "tr-TR")]
    [InlineData("en-GB", "en-US")]
    [InlineData("zh-TW", "zh-CN")]
    [InlineData("pt-BR", "en-US")]
    [InlineData("ar-EG", "ar-SA")]
    [InlineData("DE-de", "de-DE")]
    [InlineData("", "en-US")]
    [InlineData(null, "en-US")]
    public void ForUiCulture(string? cultureName, string expected) => Assert.Equal(expected, Locales.ForUiCulture(cultureName));

    [Theory]
    [InlineData("tr-TR", "tr-TR")]
    [InlineData("tr-tr", null)]
    [InlineData("xx", null)]
    [InlineData(null, null)]
    public void Canonical(string? id, string? expected) => Assert.Equal(expected, Locales.Canonical(id));

    [Fact]
    public void Culture_IgnoresUserOverrides()
    {
        foreach (var id in Locales.All)
            Assert.False(Locales.Culture(id).UseUserOverride, id);
    }

    // The Arabic culture's date separator is a right-to-left mark and a slash. Shown dates carry no invisible direction
    // marks (the locale files may not either): next to a Latin game term the mark tore "6/12/2026" apart.
    [Fact]
    public void Culture_DatesHaveNoFormatCharacters()
    {
        var at = new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero);
        foreach (var id in Locales.All)
        {
            var text = at.ToString("d/M/yyyy HH:mm", Locales.Culture(id));
            Assert.DoesNotContain(text, c => char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);
        }
        Assert.Equal("6/12/2026 14:32", at.ToString("d/M/yyyy HH:mm", Locales.Culture("ar-SA")));
    }

    // Notlar's dates: the culture's own short date, without the right-to-left marks Arabic's short-date pattern itself holds
    // (the bundled fonts draw them as boxes).
    [Fact]
    public void ShortDate_IsTheCulturesShortDateWithoutFormatCharacters()
    {
        var date = new DateOnly(2026, 12, 6);
        foreach (var id in Locales.All)
        {
            var text = Locales.ShortDate(date, Locales.Culture(id));
            Assert.False(string.IsNullOrWhiteSpace(text), id);
            Assert.DoesNotContain(text, c => char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);
        }
        Assert.Contains(date.ToString("d", Locales.Culture("ar-SA")), c => char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);
        Assert.Equal("6.12.2026", Locales.ShortDate(date, Locales.Culture("tr-TR")));
        Assert.Equal("12/6/2026", Locales.ShortDate(date, Locales.Culture("en-US")));
        Assert.StartsWith("6/12/2026", Locales.ShortDate(date, Locales.Culture("ar-SA")));
    }
}
