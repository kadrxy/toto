using System.Text;
using System.Text.Json;
using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class SettingsFileTests
{
    [Theory, InlineData(DesignId.Design5), InlineData(DesignId.Design6), InlineData(DesignId.Design7)]
    public void Settings_RoundTrip(DesignId d) => Assert.Equal(d, SettingsFile.Parse(SettingsFile.Serialize(new AppSettings(d))).Design);

    [Fact]
    public void Settings_Serialize_NoBom() => Assert.Equal((byte)'{', SettingsFile.Serialize(AppSettings.Default)[0]);

    [Fact]
    public void Settings_Parse_AcceptsBom() => Assert.Equal(DesignId.Design7,
        SettingsFile.Parse([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":7}")]).Design);

    static byte[] U(string s) => Encoding.UTF8.GetBytes(s);

    public static IEnumerable<object[]> InvalidInputs()
    {
        const string ok = "{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6}";
        yield return new object[] { Array.Empty<byte>() };
        yield return new object[] { U("not json") };
        yield return new object[] { new byte[] { 0xFF, 0xFE } };
        yield return new object[] { U("{\"format\":\"x\",\"version\":1,\"design\":6}") };
        yield return new object[] { U("{\"format\":\"trials-overlay-settings\",\"version\":2,\"design\":6}") };
        yield return new object[] { U("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":4}") };
        yield return new object[] { U("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":8}") };
        yield return new object[] { U("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":\"6\"}") };
        yield return new object[] { U("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6.5}") };
        yield return new object[] { U("{\"format\":\"trials-overlay-settings\",\"version\":1}") };
        yield return new object[] { U(ok + new string(' ', SettingsFile.MaxBytes + 1 - ok.Length)) };
        yield return new object[] { U("{\"format\":\"\\uD800\",\"version\":1,\"design\":6}") };
        yield return new object[] { U("[{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6}]") };
        yield return new object[] { U("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6,\"x\":{\"a\":{\"b\":{\"c\":{\"d\":1}}}}}") };
        yield return new object[] { U("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6,\"design\":8}") };
    }

    [Theory, MemberData(nameof(InvalidInputs))]
    public void Settings_Parse_InvalidGivesDefault(byte[] bytes) => Assert.Equal(DesignId.Design5, SettingsFile.Parse(bytes).Design);

    [Fact]
    public void Settings_RoundTrip_AllFields()
    {
        var settings = new AppSettings(DesignId.Design6, "ar-SA", CursorChoice.System);
        Assert.Equal(settings, SettingsFile.Parse(SettingsFile.Serialize(settings)));
    }

    [Fact]
    public void Settings_Stage3File_KeepsDesign() => Assert.Equal(new AppSettings(DesignId.Design7, null, CursorChoice.Game),
        SettingsFile.Parse(U("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":7}")));

    // Single quotes keep the rows readable; the fields go after a valid format and version.
    static byte[] Fields(string fields) =>
        U("{\"format\":\"trials-overlay-settings\",\"version\":1," + fields.Replace('\'', '"') + "}");

    [Theory]
    [InlineData("'design':7,'language':'xx-XX','cursor':'system'", DesignId.Design7, null, CursorChoice.System)]
    [InlineData("'design':6,'language':'de-DE','cursor':'mouse'", DesignId.Design6, "de-DE", CursorChoice.Game)]
    [InlineData("'design':6,'language':5,'cursor':'system'", DesignId.Design6, null, CursorChoice.System)]
    [InlineData("'design':7,'language':'fr-FR','cursor':null", DesignId.Design7, "fr-FR", CursorChoice.Game)]
    [InlineData("'design':4,'language':'de-DE','cursor':'system'", DesignId.Design5, "de-DE", CursorChoice.System)]
    public void Settings_InvalidField_KeepsOthers(string fields, DesignId design, string? language, CursorChoice cursor) =>
        Assert.Equal(new AppSettings(design, language, cursor), SettingsFile.Parse(Fields(fields)));

    [Fact]
    public void Settings_Serialize_OmitsUnchosenLanguage()
    {
        using var doc = JsonDocument.Parse(SettingsFile.Serialize(new AppSettings(DesignId.Design6)));
        Assert.False(doc.RootElement.TryGetProperty("language", out _));
        var cursor = doc.RootElement.GetProperty("cursor");
        Assert.Equal(JsonValueKind.String, cursor.ValueKind);
        Assert.Equal("game", cursor.GetString());
    }

    [Fact]
    public void Settings_Parse_PaddedExactLimitIsAccepted()
    {
        const string ok = "{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6}";
        Assert.Equal(DesignId.Design6, SettingsFile.Parse(U(ok + new string(' ', SettingsFile.MaxBytes - ok.Length))).Design);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Settings_Island_RoundTrip(bool on) =>
        Assert.Equal(on, SettingsFile.Parse(SettingsFile.Serialize(AppSettings.Default with { Island = on })).Island);

    [Fact]
    public void Settings_Island_DefaultOff() => Assert.False(AppSettings.Default.Island);

    [Fact]
    public void Settings_Island_Written() =>
        Assert.Contains("\"island\": true", Encoding.UTF8.GetString(SettingsFile.Serialize(AppSettings.Default with { Island = true })));

    [Theory]
    [InlineData("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6}")]
    [InlineData("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6,\"island\":\"true\"}")]
    [InlineData("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6,\"island\":1}")]
    [InlineData("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6,\"island\":null}")]
    public void Settings_Island_MissingOrInvalid_IsOff_AndKeepsTheRest(string json)
    {
        var s = SettingsFile.Parse(U(json));
        Assert.Equal((false, DesignId.Design6), (s.Island, s.Design));
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Settings_IslandInfo_RoundTrip(bool on) =>
        Assert.Equal(on, SettingsFile.Parse(SettingsFile.Serialize(AppSettings.Default with { IslandInfo = on })).IslandInfo);

    [Fact]
    public void Settings_IslandInfo_DefaultOff_AndWritten()
    {
        Assert.False(AppSettings.Default.IslandInfo);
        Assert.Contains("\"islandInfo\": true", Encoding.UTF8.GetString(SettingsFile.Serialize(AppSettings.Default with { IslandInfo = true })));
    }

    [Theory]
    [InlineData("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6}")]
    [InlineData("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6,\"islandInfo\":\"true\"}")]
    [InlineData("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6,\"islandInfo\":1}")]
    [InlineData("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6,\"islandInfo\":null}")]
    public void Settings_IslandInfo_MissingOrInvalid_IsOff_AndKeepsTheRest(string json)
    {
        var s = SettingsFile.Parse(U(json));
        Assert.Equal((false, DesignId.Design6), (s.IslandInfo, s.Design));
    }

    [Fact]
    public void Settings_IslandInfo_IsIndependentOfIsland()
    {
        var s = SettingsFile.Parse(SettingsFile.Serialize(AppSettings.Default with { Island = true, IslandInfo = false }));
        Assert.Equal((true, false), (s.Island, s.IslandInfo));
    }

    // ---- the island's design ----

    [Fact] public void IslandDesign_MissingIsClassic() =>
        Assert.Equal(IslandDesign.Classic, SettingsFile.Parse(U("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6}")).IslandDesign);

    [Theory, InlineData(IslandDesign.Strip, "strip"), InlineData(IslandDesign.Dossier, "dossier"), InlineData(IslandDesign.Capsule, "capsule"), InlineData(IslandDesign.Classic, "classic")]
    public void IslandDesign_RoundTrips(IslandDesign design, string written)
    {
        var bytes = SettingsFile.Serialize(AppSettings.Default with { IslandDesign = design });
        Assert.Contains("\"islandDesign\": \"" + written + "\"", Encoding.UTF8.GetString(bytes));
        Assert.Equal(design, SettingsFile.Parse(bytes).IslandDesign);
    }

    [Theory]
    [InlineData("\"Strip\"")] [InlineData("\"\"")] [InlineData("3")] [InlineData("null")] [InlineData("true")] [InlineData("\"bogus\"")]
    public void IslandDesign_InvalidIsClassic(string value)
    {
        var s = SettingsFile.Parse(U("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6,\"island\":true,\"islandDesign\":" + value + "}"));
        Assert.Equal((IslandDesign.Classic, DesignId.Design6, true), (s.IslandDesign, s.Design, s.Island));
    }

    [Fact] public void IslandDesign_DefaultIsClassic() => Assert.Equal(IslandDesign.Classic, AppSettings.Default.IslandDesign);
}
