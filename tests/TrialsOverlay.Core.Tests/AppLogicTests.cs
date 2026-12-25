namespace TrialsOverlay.Core.Tests;

public class AppLogicTests
{
    [Theory]
    [InlineData(GameScene.Starting)]
    [InlineData(GameScene.MainMenu)]
    [InlineData(GameScene.Lobby)]
    [InlineData(GameScene.TrialLoading)]
    public void ShouldShow_GameInFrontAndRunning_True(GameScene scene) => Assert.True(OverlayVisibility.ShouldShow("UnrealWindow", scene));
    // The log says the game is closed: another Unreal Engine game in front is not ours.
    [Fact] public void ShouldShow_LogSaysClosed_False() => Assert.False(OverlayVisibility.ShouldShow("UnrealWindow", GameScene.Closed));
    // The panel's rule: independent of F2, the island's model and quick entry; only the presence, its own switch and a modifier count.
    [Theory]
    [InlineData(true, true, 1, true)] [InlineData(true, true, 16, true)]
    [InlineData(false, true, 5, false)] // hidden with Ctrl+Shift+H, or the game not in front
    [InlineData(true, false, 5, false)] // SetPanel(false)
    [InlineData(true, true, 0, false)]
    public void PanelShows_NeedsThePresenceTheSwitchAndAModifier(bool islandShown, bool panelOn, int count, bool expected) =>
        Assert.Equal(expected, OverlayVisibility.PanelShows(islandShown, panelOn, count));

    [Fact] public void ShouldShow_OtherWindowInFront_False() => Assert.False(OverlayVisibility.ShouldShow("Notepad", GameScene.Lobby));
    [Fact] public void ShouldShow_NoForeground_False() => Assert.False(OverlayVisibility.ShouldShow(null, GameScene.Lobby));
    [Fact] public void DefaultHide_IsCtrlShiftH_NoRepeat() =>
        Assert.Equal((1, 0x48u, 0x4006u), (IslandKeys.HideId, KeyBindings.Default.Hide.Key, KeyBindings.Default.Hide.Modifiers));
    [Fact] public void NoOverlayOrTrayKeysLeft() =>
        Assert.DoesNotContain(EnglishText.All.Keys, k => k.StartsWith("Overlay.", StringComparison.Ordinal) || k.StartsWith("Tray.", StringComparison.Ordinal));

    [Fact] public void LogPaths_PointsAtGameLog()
    {
        var p = LogPaths.Default();
        Assert.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), p);
        Assert.EndsWith(Path.Combine("OPP", "Saved", "Logs", "OPP.log"), p);
    }
}
