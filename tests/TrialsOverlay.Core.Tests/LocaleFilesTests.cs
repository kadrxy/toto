using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrialsOverlay.Core.Tests;

/// <summary>Every shipped <c>locales/&lt;id&gt;.json</c>: valid, complete for the compiled English and safe to show.</summary>
public sealed class LocaleFilesTests
{
    static readonly Regex Placeholder = new(@"\{([a-zA-Z][a-zA-Z0-9]*)\}", RegexOptions.CultureInvariant);

    static HashSet<string> Placeholders(string text) =>
        Placeholder.Matches(text).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

    public static TheoryData<string> Files()
    {
        var data = new TheoryData<string>();
        foreach (var path in Directory.EnumerateFiles(TestLanguage.LocalesFolder, "*.json").Order(StringComparer.Ordinal))
            data.Add(Path.GetFileNameWithoutExtension(path));
        return data;
    }

    static byte[] Bytes(string id) => File.ReadAllBytes(Path.Combine(TestLanguage.LocalesFolder, id + ".json"));

    [Fact]
    public void LocaleFiles_TurkishAndEnglishPresent()
    {
        Assert.True(File.Exists(Path.Combine(TestLanguage.LocalesFolder, Locales.Turkish + ".json")));
        Assert.True(File.Exists(Path.Combine(TestLanguage.LocalesFolder, Locales.English + ".json")));
    }

    [Fact]
    public void LocaleFiles_AllTenPresent()
    {
        foreach (var id in Locales.All)
            Assert.True(File.Exists(Path.Combine(TestLanguage.LocalesFolder, id + ".json")), id);
    }

    [Theory, MemberData(nameof(Files))]
    public void LocaleFile_Parses(string id)
    {
        Assert.NotNull(Locales.Canonical(id));
        Assert.NotNull(LocaleFile.Parse(Bytes(id)));
    }

    // Ruling R16 (the owner, 2026-12-23: translations come last): a new app key goes into the English and Turkish files only until the
    // translation task, so only those two must hold every compiled key. Each of the other eight lacks exactly the keys of
    // PendingTranslation (the app shows the English file's text for them) and holds every other one; every key a file holds is a known
    // one, non-blank, with the compiled English placeholders.
    static readonly string[] CompleteFiles = { Locales.English, Locales.Turkish };

    /// <summary>The app keys the eight other locale files still lack (R16): a new key that goes to the English and Turkish files only is
    /// listed here until its eight translations land.</summary>
    static readonly string[] PendingTranslation = Array.Empty<string>();

    [Theory, MemberData(nameof(Files))]
    public void LocaleFile_AppIsCompleteWithMatchingPlaceholders(string id)
    {
        var bytes = Bytes(id);
        using var doc = JsonDocument.Parse(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? bytes[3..] : bytes);
        var app = doc.RootElement.GetProperty("app");
        var keys = app.EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        var missing = EnglishText.All.Keys.Where(k => !keys.Contains(k)).ToList();
        var extra = keys.Where(k => !EnglishText.All.ContainsKey(k)).ToList();
        if (CompleteFiles.Contains(id)) Assert.True(missing.Count == 0, $"{id}: missing app keys: {string.Join(", ", missing)}");
        else
        {
            var untranslated = missing.Except(PendingTranslation).ToList();
            var early = PendingTranslation.Where(keys.Contains).ToList();
            Assert.True(untranslated.Count == 0, $"{id}: missing app keys that are not pending translation: {string.Join(", ", untranslated)}");
            Assert.True(early.Count == 0, $"{id}: holds keys still listed as pending translation: {string.Join(", ", early)}");
        }
        Assert.True(extra.Count == 0, $"{id}: unknown app keys: {string.Join(", ", extra)}");
        foreach (var p in app.EnumerateObject())
        {
            Assert.True(p.Value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(p.Value.GetString()),
                $"{id}: app.{p.Name} is null or blank");
            var text = p.Value.GetString()!;
            Assert.True(Placeholders(text).SetEquals(Placeholders(EnglishText.All[p.Name])),
                $"{id}: app.{p.Name} '{text}' has other placeholders than '{EnglishText.All[p.Name]}'");
        }
    }

    [Theory, MemberData(nameof(Files))]
    public void LocaleFile_MetaNamesTheLanguageAndKadrxy(string id)
    {
        var data = LocaleFile.Parse(Bytes(id))!;
        Assert.Equal(Locales.NativeName(id), data.LanguageName);
        Assert.Equal(new[] { "Kadrxy" }, data.Translators);
    }

    [Theory, MemberData(nameof(Files))]
    public void LocaleFile_NoFormatCharacters(string id)
    {
        var bytes = Bytes(id);
        using var doc = JsonDocument.Parse(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? bytes[3..] : bytes);
        var found = new List<string>();
        void Walk(JsonElement e, string path)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var p in e.EnumerateObject()) Walk(p.Value, path + "." + p.Name);
                    break;
                case JsonValueKind.Array:
                    var i = 0;
                    foreach (var item in e.EnumerateArray()) Walk(item, path + "[" + i++ + "]");
                    break;
                case JsonValueKind.String:
                    if (e.GetString()!.EnumerateRunes().Any(r => Rune.GetUnicodeCategory(r) == UnicodeCategory.Format)) found.Add(path);
                    break;
            }
        }
        Walk(doc.RootElement, id);
        Assert.True(found.Count == 0, "format characters in: " + string.Join(", ", found));
    }

    [Theory, MemberData(nameof(Files))]
    public void LocaleFile_DateFormatWorks(string id)
    {
        var app = LocaleFile.Parse(Bytes(id))!.App;
        var date = new DateTimeOffset(2026, 12, 6, 14, 32, 5, TimeSpan.Zero);
        Assert.False(string.IsNullOrWhiteSpace(date.ToString(app["DateFormat"], Locales.Culture(id))));
    }

    // A Turkish game term that is null, blank or missing falls back to the English term, which the badge and the modifier
    // lines upper-case with the Turkish culture ("LIMITED" would show as "LİMİTED"). Pinned so an import-game-terms.ps1
    // run that leaves a Turkish term untranslated fails here instead.
    [Theory]
    [InlineData("variators")]
    [InlineData("difficulties")]
    public void TurkishFile_HasEveryGameTermTranslated(string group)
    {
        static JsonElement Terms(string id, string group)
        {
            var bytes = Bytes(id);
            using var doc = JsonDocument.Parse(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? bytes[3..] : bytes);
            return doc.RootElement.GetProperty("game").GetProperty(group).Clone();
        }

        var turkish = Terms(Locales.Turkish, group);
        var bad = turkish.EnumerateObject()
            .Where(p => p.Value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(p.Value.GetString()))
            .Select(p => p.Name).ToList();
        Assert.True(bad.Count == 0, $"tr-TR game.{group} has null or blank terms: {string.Join(", ", bad)}");

        var names = turkish.EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        var missing = Terms(Locales.English, group).EnumerateObject().Select(p => p.Name).Where(n => !names.Contains(n)).ToList();
        Assert.True(missing.Count == 0, $"tr-TR game.{group} lacks terms en-US has: {string.Join(", ", missing)}");
        Assert.NotEmpty(names);
    }

    // The root "variators" group holds names the game's export lacks: the owner's (AYNA, ORGAN BAĞIŞI...) and, where the game's own
    // name is not known, our own translation (the owner, 2026-12-23: players correct them). Turkish, English, Italian and Chinese have
    // one; the six languages whose export names no modifier show the English names, as for every other modifier. Each key is a
    // modifier id of tools/modifier-glyphs.json.
    static readonly string[] RootVariatorLanguages = { Locales.Turkish, Locales.English, "it-IT", "zh-CN" };

    [Theory, MemberData(nameof(Files))]
    public void LocaleFile_RootVariators_OnlyKnownIds(string id)
    {
        var bytes = Bytes(id);
        using var doc = JsonDocument.Parse(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? bytes[3..] : bytes);
        var has = doc.RootElement.TryGetProperty("variators", out var group);
        Assert.Equal(RootVariatorLanguages.Contains(id), has);
        if (!has) return;
        var glyphs = Path.Combine(SafetyGuardTests.RepoRoot(), "tools", "modifier-glyphs.json");
        using var table = JsonDocument.Parse(File.ReadAllText(glyphs));
        var ids = table.RootElement.GetProperty("modifiers").EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(JsonValueKind.Object, group.ValueKind);
        Assert.NotEmpty(group.EnumerateObject());
        foreach (var p in group.EnumerateObject())
        {
            Assert.True(ids.Contains(p.Name), $"{id}: variators.{p.Name} is not a modifier id");
            Assert.True(p.Value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(p.Value.GetString()), $"{id}: variators.{p.Name} is null or blank");
        }
        var data = LocaleFile.Parse(bytes)!;
        Assert.Equal(group.EnumerateObject().Count(), data.ExtraVariators.Count);
        if (id != Locales.Turkish) return;
        Assert.Equal("Ayna", data.ExtraVariators["MirrorWorld"]);
        Assert.Equal("Organ Bağışı", data.ExtraVariators["BloodDonations"]);
        Assert.Equal("Daha Güçlü Düşmanlar", data.ExtraVariators["StrongerEnemies1"]);
        Assert.Equal("Hediyeni Teslim Al", data.ExtraVariators["LargeGiftsSecondaryObj"]);
    }

    // No modifier the panel shows reads as its id in words: each has a name in every language (its own term, or for an id ending in
    // 2-5 its base's term with the level), through the same lookup the panel uses.
    [Theory, MemberData(nameof(Files))]
    public void EveryShownModifier_HasAName(string id)
    {
        var table = StringTable.Build(id, TestLanguage.Load(id), TestLanguage.Load(Locales.English));
        var glyphs = Path.Combine(SafetyGuardTests.RepoRoot(), "tools", "modifier-glyphs.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(glyphs));
        var missing = doc.RootElement.GetProperty("modifiers").EnumerateObject().Select(p => p.Name)
            .Where(m => !ModifierNames.IsHidden(m))
            .Where(m =>
            {
                var level = System.Text.RegularExpressions.Regex.Match(m, "^(.*[^0-9])([2-5])$");
                return table.Variator(m) is null && !(level.Success && table.Variator(level.Groups[1].Value) is not null);
            })
            .ToList();
        Assert.True(missing.Count == 0, $"{id}: no name for {string.Join(", ", missing)}");
    }

    [Theory, MemberData(nameof(Files))]
    public void LocaleFile_HasTheFourDifficulties(string id)
    {
        var difficulties = LocaleFile.Parse(Bytes(id))!.Difficulties;
        foreach (var level in new[] { "Easy", "Normal", "Hard", "Insane" })
            Assert.True(difficulties.ContainsKey(level), $"{id}: game.difficulties has no {level}");
    }
}
