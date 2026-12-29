using System.Text;
using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

// A settings.json written by an earlier version holds keys of a removed feature: they are passed over, every other value is kept.
public class OldSettingsKeysTests
{
    [Fact]
    public void The_old_rival_keys_do_not_touch_the_other_values()
    {
        var settings = AppSettings.Default with { Island = true, PanelWhen = HudWhen.Never, IslandPlace = new HudPlace(0.25, 0.75), PanelSize = 150 };
        var text = Encoding.UTF8.GetString(SettingsFile.Serialize(settings));
        var old = "{\"rivals\":false,\"rivalPlace\":{\"x\":1,\"y\":0},\"rivalSize\":150," + text[(text.IndexOf('{') + 1)..];
        var read = SettingsFile.Parse(Encoding.UTF8.GetBytes(old));
        Assert.Equal(Encoding.UTF8.GetString(SettingsFile.Serialize(settings)), Encoding.UTF8.GetString(SettingsFile.Serialize(read)));
        Assert.Equal((true, HudWhen.Never, 150), (read.Island, read.PanelWhen, read.PanelSize));
    }

    // Any other key this build does not know (a switch, a key's text, a rectangle, a list) is passed over the same way.
    [Fact]
    public void Unknown_keys_do_not_touch_the_other_values()
    {
        var keys = KeyBindings.Default with { Hide = new KeyChord(0x4B, KeyMods.Ctrl | KeyMods.Alt), Info = new KeyChord(0x76, KeyMods.None) };
        var settings = AppSettings.Default with { Design = DesignId.Design7, Language = "de-DE", Theme = AppTheme.Outlast, Keys = keys, Background = true, StartWithWindows = true };
        var text = Encoding.UTF8.GetString(SettingsFile.Serialize(settings));
        var more = text[..text.LastIndexOf('}')] + ",\"otherKey\":\"F9\",\"otherSwitch\":true,\"otherPlace\":{\"x\":0.1,\"y\":0.2,\"width\":0.3,\"height\":0.4},\"others\":[1,2]}";
        Assert.Equal(settings, SettingsFile.Parse(Encoding.UTF8.GetBytes(more)));
    }
}
