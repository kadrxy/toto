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

    [Theory, MemberData(nameof(Files))]
    public void LocaleFile_AppIsCompleteWithMatchingPlaceholders(string id)
    {
        var bytes = Bytes(id);
        using var doc = JsonDocument.Parse(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? bytes[3..] : bytes);
        var app = doc.RootElement.GetProperty("app");
        var keys = app.EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        var missing = EnglishText.All.Keys.Where(k => !keys.Contains(k)).ToList();
        var extra = keys.Where(k => !EnglishText.All.ContainsKey(k)).ToList();
        Assert.True(missing.Count == 0, $"{id}: missing app keys: {string.Join(", ", missing)}");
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
    public void LocaleFile_DateFormatAndFileNamesWork(string id)
    {
        var app = LocaleFile.Parse(Bytes(id))!.App;
        var date = new DateTimeOffset(2026, 12, 6, 14, 32, 5, TimeSpan.Zero);
        Assert.False(string.IsNullOrWhiteSpace(date.ToString(app["DateFormat"], Locales.Culture(id))));

        var fileName = app["ExportFileName"];
        Assert.EndsWith(".json", fileName, StringComparison.Ordinal);
        Assert.True(fileName.Length > ".json".Length);
        Assert.True(fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0, $"{id}: ExportFileName '{fileName}' is not a file name");

        var filter = app["FileFilter"];
        Assert.Equal(1, filter.Count(c => c == '|'));
        Assert.EndsWith("|*.json", filter, StringComparison.Ordinal);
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

    [Theory, MemberData(nameof(Files))]
    public void LocaleFile_HasTheFourDifficulties(string id)
    {
        var difficulties = LocaleFile.Parse(Bytes(id))!.Difficulties;
        foreach (var level in new[] { "Easy", "Normal", "Hard", "Insane" })
            Assert.True(difficulties.ContainsKey(level), $"{id}: game.difficulties has no {level}");
    }
}
