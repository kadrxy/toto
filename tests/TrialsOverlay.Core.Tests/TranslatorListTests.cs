using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class TranslatorListTests
{
    static LocaleData Data(params string[] translators) => new(
        "x", translators, new Dictionary<string, string>(), new Dictionary<string, string>(), new Dictionary<string, string>());

    [Fact]
    public void Rows_PickerOrder_SkipsMissingAndEmpty()
    {
        var files = new Dictionary<string, LocaleData>
        {
            ["ar-SA"] = Data("Ali"),
            ["en-US"] = Data("Kadrxy", "Zed"),
            ["tr-TR"] = Data("Kadrxy"),
            ["de-DE"] = Data(),
            // it-IT and the rest are missing
        };

        var rows = TranslatorList.Rows(id => files.GetValueOrDefault(id));

        Assert.Equal(
            new[]
            {
                new TranslatorRow("Türkçe", "Kadrxy"),
                new TranslatorRow("English", "Kadrxy, Zed"),
                new TranslatorRow("العربية", "Ali"),
            },
            rows);
    }
}
