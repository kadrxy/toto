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

    const string Head = "{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6";

    [Fact] public void Places_RoundTrip()
    {
        var s = SettingsFile.Parse(SettingsFile.Serialize(AppSettings.Default with { IslandPlace = new HudPlace(0.1, 0.9), PanelPlace = new HudPlace(1, 0), PanelWhen = HudWhen.Never }));
        Assert.Equal((new HudPlace(0.1, 0.9), new HudPlace(1, 0), HudWhen.Never), (s.IslandAt, s.PanelAt, s.PanelWhen));
    }

    [Fact] public void Places_MissingGiveDefaults()
    {
        var s = SettingsFile.Parse(U(Head + "}"));
        Assert.Equal((HudPlace.IslandDefault, HudPlace.PanelDefault, HudWhen.Always), (s.IslandAt, s.PanelAt, s.PanelWhen));
    }

    [Fact] public void Places_DefaultsAreNotWritten()
    {
        var text = Encoding.UTF8.GetString(SettingsFile.Serialize(AppSettings.Default));
        Assert.DoesNotContain("islandPlace", text);
        Assert.DoesNotContain("panelPlace", text);
        Assert.DoesNotContain("goalPlace", text);
        Assert.Contains("\"panelShow\": \"always\"", text);
    }

    [Theory]
    [InlineData("\"top\"")] [InlineData("{ \"x\": \"0.5\", \"y\": 0 }")] [InlineData("{ \"x\": 2, \"y\": 0 }")]
    [InlineData("{ \"x\": -0.1, \"y\": 0 }")] [InlineData("{ \"y\": 0 }")] [InlineData("null")]
    public void BadPlace_GivesThatElementItsDefaultAndKeepsTheOthers(string bad)
    {
        var s = SettingsFile.Parse(U(Head + ",\"islandPlace\":" + bad + ",\"panelPlace\":{\"x\":0.25,\"y\":0.75},\"panel\":false}"));
        Assert.Equal((HudPlace.IslandDefault, new HudPlace(0.25, 0.75), HudWhen.Never), (s.IslandAt, s.PanelAt, s.PanelWhen));
        s = SettingsFile.Parse(U(Head + ",\"panelPlace\":" + bad + ",\"islandPlace\":{\"x\":0.25,\"y\":0.75}}"));
        Assert.Equal((new HudPlace(0.25, 0.75), HudPlace.PanelDefault), (s.IslandAt, s.PanelAt));
    }

    // The switches of 26.12 and before: a file that says when the piece shows no longer asks them.
    [Theory, InlineData("\"no\"", true), InlineData("false", false), InlineData("true", true), InlineData("null", true), InlineData("0", true)]
    public void TheOldSwitches_OnlyAJsonFalseTurnsThePieceOff(string value, bool on)
    {
        var expected = on ? HudWhen.Always : HudWhen.Never;
        Assert.Equal(expected, SettingsFile.Parse(U(Head + ",\"panel\":" + value + "}")).PanelWhen);
        Assert.Equal(expected, SettingsFile.Parse(U(Head + ",\"levelPanel\":" + value + "}")).LevelWhen);
        Assert.Equal(new HudWhen(HudShow.Trial), SettingsFile.Parse(U(Head + ",\"panel\":" + value + ",\"panelShow\":\"trial\"}")).PanelWhen);
    }

    [Theory]
    [InlineData(double.NaN, 0.5)] [InlineData(0.5, double.PositiveInfinity)] [InlineData(2.0, 0.5)] [InlineData(0.5, -0.1)]
    public void InvalidPlace_IsLeftOutOfTheFileAndReadsAsTheDefault(double x, double y)
    {
        var settings = AppSettings.Default with { Island = true, IslandPlace = new HudPlace(x, y), PanelPlace = new HudPlace(1, 0), PanelWhen = HudWhen.Never };
        var bytes = SettingsFile.Serialize(settings);
        Assert.DoesNotContain("islandPlace", Encoding.UTF8.GetString(bytes));
        var s = SettingsFile.Parse(bytes);
        Assert.Equal((HudPlace.IslandDefault, new HudPlace(1, 0), HudWhen.Never, true), (s.IslandAt, s.PanelAt, s.PanelWhen, s.Island));
    }

    [Fact] public void Places_AreWrittenWithDotDecimalsUnderGermanCulture()
    {
        var old = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
        try
        {
            var text = Encoding.UTF8.GetString(SettingsFile.Serialize(AppSettings.Default with { IslandPlace = new HudPlace(0.1, 0.9) }));
            Assert.Contains("0.1", text);
            Assert.Contains("0.9", text);
            Assert.DoesNotContain("0,1", text);
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = old; }
    }

    [Fact] public void NewFields_Defaults() => Assert.Equal(
        (AppTheme.Modern, UiScale.Auto, FontChoice.Inter, true, 100, 100, 4, PanelFlow.Rows),
        (AppSettings.Default.Theme, AppSettings.Default.Scale, AppSettings.Default.Font, AppSettings.Default.Ambient,
         AppSettings.Default.IslandSize, AppSettings.Default.PanelSize, AppSettings.Default.PanelPerRow, AppSettings.Default.PanelFlow));

    [Fact] public void NewFields_OldFileReadsTheDefaults() =>
        Assert.Equal(new AppSettings(DesignId.Design6), SettingsFile.Parse(Fields("'design':6")));

    [Fact]
    public void NewFields_RoundTrip()
    {
        var s = AppSettings.Default with { Theme = AppTheme.Outlast, Scale = UiScale.Percent125, Font = FontChoice.SpecialElite,
            Ambient = false, IslandSize = 50, PanelSize = 150, PanelPerRow = 8, PanelFlow = PanelFlow.Columns };
        Assert.Equal(s, SettingsFile.Parse(SettingsFile.Serialize(s)));
    }

    [Theory, InlineData(AppTheme.Outlast, "outlast"), InlineData(AppTheme.Modern, "modern")]
    public void Theme_IsWrittenAsItsName(AppTheme t, string name) =>
        Assert.Contains("\"theme\": \"" + name + "\"", Encoding.UTF8.GetString(SettingsFile.Serialize(AppSettings.Default with { Theme = t })));

    // The level panel's fields.
    [Fact] public void Level_Defaults() => Assert.Equal((HudWhen.Always, LevelDesign.Plate, null, 100, HudPlace.LevelDefault),
        (AppSettings.Default.LevelWhen, AppSettings.Default.LevelDesign, AppSettings.Default.LevelPlace, AppSettings.Default.LevelSize, AppSettings.Default.LevelAt));

    [Fact]
    public void Level_RoundTrip()
    {
        var s = AppSettings.Default with { LevelWhen = HudWhen.Never, LevelPlace = new HudPlace(0.25, 0.5), LevelSize = 75 };
        foreach (var design in Enum.GetValues<LevelDesign>())
            Assert.Equal(s with { LevelDesign = design }, SettingsFile.Parse(SettingsFile.Serialize(s with { LevelDesign = design })));
    }

    [Theory]
    [InlineData(LevelDesign.Plate, "plate")] [InlineData(LevelDesign.Capsule, "capsule")] [InlineData(LevelDesign.Ring, "ring")]
    [InlineData(LevelDesign.Bar, "bar")] [InlineData(LevelDesign.Paper, "paper")]
    public void LevelDesign_IsWrittenAsItsName(LevelDesign design, string name) =>
        Assert.Contains("\"levelDesign\": \"" + name + "\"", Encoding.UTF8.GetString(SettingsFile.Serialize(AppSettings.Default with { LevelDesign = design })));

    [Theory]
    [InlineData("'Ring'")] [InlineData("''")] [InlineData("2")] [InlineData("null")] [InlineData("true")] [InlineData("'halka'")]
    public void LevelDesign_Invalid_IsPlate(string raw) =>
        Assert.Equal((LevelDesign.Plate, DesignId.Design6), (SettingsFile.Parse(Fields("'design':6,'levelDesign':" + raw)).LevelDesign, SettingsFile.Parse(Fields("'design':6,'levelDesign':" + raw)).Design));

    // Everything Düzen sets, each value unlike its default.
    static readonly HudSetup Moved = new(
        new IslandSetup(IslandDesign.Capsule, new HudPlace(0.1, 0.2), 125, 85, new HudWhen(HudShow.Trial, 5), true, IslandParts.Time | IslandParts.Map, HudSide.Left),
        new PanelSetup(new HudPlace(0.3, 0.4), new PanelShape(75, 3, PanelFlow.Columns), 70, new HudWhen(HudShow.Change, 30), false),
        new LevelSetup(LevelDesign.Ring, new HudPlace(0.5, 0.6), 150, 55, new HudWhen(HudShow.Lobby, 60), LevelParts.Numbers),
        new GoalSetup(HudSide.Free, new HudPlace(0.7, 0.8), 50, 40, new HudWhen(HudShow.Off, 20)));

    [Fact]
    public void Hud_RoundTrips()
    {
        var s = AppSettings.Default.With(Moved);
        Assert.Equal(Moved, s.Hud);
        var read = SettingsFile.Parse(SettingsFile.Serialize(s));
        Assert.Equal(s, read);
        Assert.Equal(Moved, read.Hud);
        foreach (var side in Enum.GetValues<HudSide>())
            Assert.Equal(side, SettingsFile.Parse(SettingsFile.Serialize(AppSettings.Default with { GoalSide = side })).GoalSide);
    }

    [Fact]
    public void Hud_DefaultsAreTheSettingsOwn_AndADefaultPlaceIsNotSaved()
    {
        Assert.Equal(HudSetup.Default, AppSettings.Default.Hud);
        Assert.Equal(AppSettings.Default, AppSettings.Default.With(Moved).With(HudSetup.Default));
        Assert.Equal(new AppSettings(DesignId.Design6), SettingsFile.Parse(Fields("'design':6")));
    }

    [Theory]
    [InlineData("'islandShow':'sometimes'")] [InlineData("'islandShow':'Off'")] [InlineData("'islandShow':4")] [InlineData("'islandSeconds':7")] [InlineData("'islandSeconds':'5'")]
    [InlineData("'islandOpacity':0")] [InlineData("'islandOpacity':99")] [InlineData("'islandHides':'map'")] [InlineData("'islandHides':['Map',3,'all','none']")]
    [InlineData("'levelHides':{}")] [InlineData("'panelNames':'no'")] [InlineData("'mapSide':'free'")] [InlineData("'mapSide':'under'")] [InlineData("'goalSide':1")]
    [InlineData("'goalPlace':{'x':3,'y':0}")] [InlineData("'goalSize':90")]
    public void Hud_AValueThatIsNoneOfItsOwnIsTheDefault(string field) =>
        Assert.Equal(HudSetup.Default, SettingsFile.Parse(Fields("'design':6," + field)).Hud);

    [Fact]
    public void ClosedAnnouncement_IsKept_AndOnlyWrittenWhenThereIsOne()
    {
        var closed = AppSettings.Default with { ClosedAnnouncement = 1767090000 };
        Assert.Equal(closed, SettingsFile.Parse(SettingsFile.Serialize(closed)));
        Assert.DoesNotContain("closedNotice", Encoding.UTF8.GetString(SettingsFile.Serialize(AppSettings.Default)));
        foreach (var bad in new[] { "-1", "1.5", "'7'", "null", "true" })
            Assert.Equal(0, SettingsFile.Parse(Fields("'design':6,'closedNotice':" + bad)).ClosedAnnouncement);
    }

    [Fact]
    public void HiddenParts_AreSavedByName()
    {
        var text = Encoding.UTF8.GetString(SettingsFile.Serialize(AppSettings.Default with { IslandParts = IslandParts.Time, LevelParts = LevelParts.Prestige | LevelParts.Next }));
        Assert.Contains("\"islandHides\":[\"map\",\"difficulty\",\"result\"]", text.Replace(" ", "").Replace("\r", "").Replace("\n", ""));
        Assert.Contains("\"levelHides\":[\"numbers\"]", text.Replace(" ", "").Replace("\r", "").Replace("\n", ""));
    }

    [Theory]
    [InlineData("60")] [InlineData("0")] [InlineData("'100'")] [InlineData("null")] [InlineData("100.5")]
    public void LevelSize_Invalid_Is100(string raw) =>
        Assert.Equal(100, SettingsFile.Parse(Fields("'design':6,'levelSize':" + raw)).LevelSize);

    [Theory]
    [InlineData("null")] [InlineData("[1,1]")] [InlineData("{'x':0.5}")] [InlineData("{'x':0.5,'y':1.5}")] [InlineData("{'x':'0.5','y':0.5}")]
    public void LevelPlace_Invalid_IsTheDefault(string raw)
    {
        var s = SettingsFile.Parse(Fields("'design':6,'levelPlace':" + raw));
        Assert.Equal((null, HudPlace.LevelDefault), (s.LevelPlace, s.LevelAt));
    }

    [Fact]
    public void Level_InvalidValuesAreNeverWritten()
    {
        var text = Encoding.UTF8.GetString(SettingsFile.Serialize(AppSettings.Default with { LevelSize = 60, LevelPlace = new HudPlace(2, 0) }));
        Assert.Contains("\"levelSize\": 100", text);
        Assert.DoesNotContain("levelPlace", text);
    }

    [Theory]
    [InlineData("'Outlast'")] [InlineData("''")] [InlineData("1")] [InlineData("null")] [InlineData("true")] [InlineData("'dark'")]
    public void Theme_Invalid_IsModern(string raw) =>
        Assert.Equal(AppTheme.Modern, SettingsFile.Parse(Fields("'design':6,'theme':" + raw)).Theme);

    [Theory]
    [InlineData("'150'")] [InlineData("150")] [InlineData("'Percent150'")] [InlineData("null")] [InlineData("'percent100 '")]
    public void Scale_Invalid_IsAuto(string raw) =>
        Assert.Equal(UiScale.Auto, SettingsFile.Parse(Fields("'design':6,'scale':" + raw)).Scale);

    [Theory]
    [InlineData("'Inter'")] [InlineData("'segoe ui'")] [InlineData("3")] [InlineData("null")]
    public void Font_Invalid_IsInter(string raw) =>
        Assert.Equal(FontChoice.Inter, SettingsFile.Parse(Fields("'design':6,'font':" + raw)).Font);

    [Theory]
    [InlineData("'Columns'")] [InlineData("1")] [InlineData("null")]
    public void PanelFlow_Invalid_IsRows(string raw) =>
        Assert.Equal(PanelFlow.Rows, SettingsFile.Parse(Fields("'design':6,'panelFlow':" + raw)).PanelFlow);

    [Theory]
    [InlineData("60")] [InlineData("0")] [InlineData("-100")] [InlineData("'100'")] [InlineData("null")] [InlineData("true")] [InlineData("1000")] [InlineData("100.5")]
    public void IslandSize_Invalid_Is100(string raw) =>
        Assert.Equal(100, SettingsFile.Parse(Fields("'design':6,'islandSize':" + raw)).IslandSize);

    [Theory]
    [InlineData("60")] [InlineData("0")] [InlineData("-100")] [InlineData("'100'")] [InlineData("null")] [InlineData("true")] [InlineData("1000")] [InlineData("100.5")]
    public void PanelSize_Invalid_Is100(string raw) =>
        Assert.Equal(100, SettingsFile.Parse(Fields("'design':6,'panelSize':" + raw)).PanelSize);

    [Theory]
    [InlineData("0")] [InlineData("9")] [InlineData("'4'")] [InlineData("4.5")] [InlineData("null")]
    public void PanelPerRow_Invalid_Is4(string raw) =>
        Assert.Equal(4, SettingsFile.Parse(Fields("'design':6,'panelPerRow':" + raw)).PanelPerRow);

    [Theory]
    [InlineData("false", false)] [InlineData("'false'", true)] [InlineData("0", true)] [InlineData("null", true)]
    public void Ambient_OnlyFalseTurnsItOff(string raw, bool expected) =>
        Assert.Equal(expected, SettingsFile.Parse(Fields("'design':6,'ambient':" + raw)).Ambient);

    [Fact]
    public void Serialize_InvalidNumbersWriteTheDefault()
    {
        var text = Encoding.UTF8.GetString(SettingsFile.Serialize(AppSettings.Default with { IslandSize = 60, PanelPerRow = 9 }));
        Assert.Contains("\"islandSize\": 100", text);
        Assert.Contains("\"panelPerRow\": 4", text);
    }

    [Fact]
    public void Serialize_InvalidPanelSizeWritesTheDefault() =>
        Assert.Contains("\"panelSize\": 100", Encoding.UTF8.GetString(SettingsFile.Serialize(AppSettings.Default with { PanelSize = 60 })));

    [Fact]
    public void AllFourSizeFieldsBad_EachTakesItsOwnDefault_OthersReadNormally()
    {
        var s = SettingsFile.Parse(Fields("'design':6,'theme':'outlast','font':'oswald','islandSize':60,'panelSize':'x','panelPerRow':9,'panelFlow':'Columns'"));
        Assert.Equal((100, 100, 4, PanelFlow.Rows), (s.IslandSize, s.PanelSize, s.PanelPerRow, s.PanelFlow));
        Assert.Equal((DesignId.Design6, AppTheme.Outlast, FontChoice.Oswald), (s.Design, s.Theme, s.Font));
    }

    [Fact]
    public void Sizes_CannotBeMutatedThroughACast()
    {
        Assert.False(AppSettings.Sizes is int[]);
        Assert.True(((IList<int>)AppSettings.Sizes).IsReadOnly);
        Assert.Throws<NotSupportedException>(() => ((IList<int>)AppSettings.Sizes)[0] = 1);
        Assert.Equal([50, 75, 100, 125, 150], AppSettings.Sizes);
    }

    [Fact]
    public void OneBadNewField_KeepsTheRest()
    {
        var s = SettingsFile.Parse(Fields("'design':6,'theme':'outlast','scale':'huge','font':'oswald'"));
        Assert.Equal((AppTheme.Outlast, UiScale.Auto, FontChoice.Oswald), (s.Theme, s.Scale, s.Font));
    }

    static readonly KeyBindings Custom = new(new KeyChord(0x4B, KeyMods.Ctrl | KeyMods.Alt), new KeyChord(0x76, KeyMods.None));

    [Fact]
    public void KeysFields_Defaults()
    {
        var d = AppSettings.Default;
        Assert.Null(d.Keys);
        Assert.Equal(KeyBindings.Default, d.BoundKeys);
        Assert.False(d.Background);
        Assert.False(d.StartWithWindows);
    }

    [Fact]
    public void KeysFields_OldFileReadsTheDefaults()
    {
        var s = SettingsFile.Parse(Fields("'design':6,'cursor':'game','island':true,'islandInfo':false,'islandDesign':'strip','panel':true,'theme':'modern','scale':'auto'"));
        Assert.Equal((null, KeyBindings.Default, false, false), (s.Keys, s.BoundKeys, s.Background, s.StartWithWindows));
    }

    [Fact]
    public void KeysFields_RoundTrip()
    {
        var s = AppSettings.Default with { Keys = Custom, Background = true, StartWithWindows = true };
        Assert.Equal(s, SettingsFile.Parse(SettingsFile.Serialize(s)));
    }

    [Fact]
    public void Keys_WrittenAsText()
    {
        var text = Encoding.UTF8.GetString(SettingsFile.Serialize(AppSettings.Default));
        Assert.Contains("\"hideKey\": \"Ctrl+Shift+H\"", text);
        Assert.Contains("\"infoKey\": \"F2\"", text);
        Assert.Contains("\"background\": false", text);
        Assert.Contains("\"startup\": false", text);
    }

    [Theory]
    [InlineData("'A'")] [InlineData("'Shift+W'")] [InlineData("'F12'")] [InlineData("72")] [InlineData("null")] [InlineData("true")]
    [InlineData("''")] [InlineData("'ctrl+shift+'")] [InlineData("'Alt+F4'")]
    public void Keys_Invalid_TakesDefault(string raw)
    {
        var s = SettingsFile.Parse(Fields("'design':6,'hideKey':" + raw + ",'infoKey':'F7'"));
        Assert.Equal(KeyBindings.Default.Hide, s.BoundKeys.Hide);
        Assert.Equal(new KeyChord(0x76, KeyMods.None), s.BoundKeys.Info);
    }

    [Fact]
    public void Keys_CaseAndSpacesRead() =>
        Assert.Equal(new KeyChord(0x22, KeyMods.Ctrl | KeyMods.Shift), SettingsFile.Parse(Fields("'design':6,'hideKey':' ctrl + shift + pgdn '")).BoundKeys.Hide);

    [Fact] public void Keys_Shared_AllDefaults() =>
        Assert.Null(SettingsFile.Parse(Fields("'design':6,'hideKey':'F7','infoKey':'F7'")).Keys);

    [Fact] public void Keys_ExplicitDefaults_ReadAsNull() =>
        Assert.Null(SettingsFile.Parse(Fields("'design':6,'hideKey':'Ctrl+Shift+H','infoKey':'F2'")).Keys);

    [Theory, InlineData("true", true), InlineData("'true'", false), InlineData("1", false), InlineData("null", false)]
    public void Background_OnlyTrueTurnsItOn(string raw, bool expected) =>
        Assert.Equal(expected, SettingsFile.Parse(Fields("'design':6,'background':" + raw)).Background);

    [Theory, InlineData("true", true), InlineData("'true'", false), InlineData("1", false), InlineData("null", false)]
    public void Startup_OnlyTrueTurnsItOn(string raw, bool expected) =>
        Assert.Equal(expected, SettingsFile.Parse(Fields("'design':6,'startup':" + raw)).StartWithWindows);

    [Fact]
    public void OneBadKey_KeepsTheRest()
    {
        var s = SettingsFile.Parse(Fields("'design':6,'hideKey':'nope','background':true,'theme':'outlast'"));
        Assert.Equal((KeyBindings.Default, true, AppTheme.Outlast), (s.BoundKeys, s.Background, s.Theme));
    }

    [Fact]
    public void Serialize_WritesTheNormalizedKeys()
    {
        var bad = new KeyBindings(new KeyChord(0x41, KeyMods.None), new KeyChord(0x41, KeyMods.None));
        var text = Encoding.UTF8.GetString(SettingsFile.Serialize(AppSettings.Default with { Keys = bad }));
        Assert.Contains("\"hideKey\": \"Ctrl+Shift+H\"", text);
        Assert.Contains("\"infoKey\": \"F2\"", text);
    }
}
