using System.Text;
using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

// The rival panel's settings and show rule (game info panels, task 3).
public class RivalSettingsTests
{
    static AppSettings Parse(string fields) =>
        SettingsFile.Parse(Encoding.UTF8.GetBytes("{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6" + fields + "}"));

    [Fact]
    public void Rival_settings_round_trip()
    {
        var settings = AppSettings.Default with { Rivals = false, RivalPlace = new HudPlace(0.25, 0.75), RivalSize = 150 };
        var read = SettingsFile.Parse(SettingsFile.Serialize(settings));
        Assert.Equal((false, new HudPlace(0.25, 0.75), 150), (read.Rivals, read.RivalPlace, read.RivalSize));
        Assert.Equal(new HudPlace(0.25, 0.75), read.RivalAt);
    }

    [Fact]
    public void An_old_settings_file_gets_the_defaults()
    {
        var read = Parse("");
        Assert.Equal((true, (HudPlace?)null, 100), (read.Rivals, read.RivalPlace, read.RivalSize));
        Assert.Equal(new HudPlace(1, 0), read.RivalAt);
    }

    [Theory]
    [InlineData(",\"rivalPlace\":{\"x\":2,\"y\":0},\"rivalSize\":60")]
    [InlineData(",\"rivalPlace\":\"top\",\"rivalSize\":\"150\"")]
    [InlineData(",\"rivalPlace\":{\"x\":0},\"rivalSize\":null,\"rivals\":\"no\"")]
    public void A_bad_place_or_size_falls_back(string fields)
    {
        var read = Parse(fields);
        Assert.Equal((true, (HudPlace?)null, 100), (read.Rivals, read.RivalPlace, read.RivalSize));
    }

    [Fact]
    public void Rivals_show_only_with_the_island_the_switch_and_a_rival()
    {
        var one = new RivalPanelModel(new[] { "Player1" }, 1, HuntRole.Reagent);
        Assert.True(OverlayVisibility.RivalsShow(true, true, one));
        Assert.False(OverlayVisibility.RivalsShow(false, true, one));
        Assert.False(OverlayVisibility.RivalsShow(true, false, one));
        Assert.False(OverlayVisibility.RivalsShow(true, true, null));
        Assert.False(OverlayVisibility.RivalsShow(true, true, one with { Names = Array.Empty<string>() }));
    }
}
