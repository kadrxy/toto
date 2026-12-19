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
    [Fact] public void ShouldShow_OtherWindowInFront_False() => Assert.False(OverlayVisibility.ShouldShow("Notepad", GameScene.Lobby));
    [Fact] public void ShouldShow_NoForeground_False() => Assert.False(OverlayVisibility.ShouldShow(null, GameScene.Lobby));
    [Fact] public void IslandKeys_HideIsCtrlShiftH_NoRepeat() =>
        Assert.Equal((1, 0x48u, 0x4006u), (IslandKeys.HideId, IslandKeys.HideKey, IslandKeys.ModControl | IslandKeys.ModShift | IslandKeys.ModNoRepeat));
    [Fact] public void NoOverlayOrTrayKeysLeft() =>
        Assert.DoesNotContain(EnglishText.All.Keys, k => k.StartsWith("Overlay.", StringComparison.Ordinal) || k.StartsWith("Tray.", StringComparison.Ordinal));

    [Fact] public void LogPaths_PointsAtGameLog()
    {
        var p = LogPaths.Default();
        Assert.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), p);
        Assert.EndsWith(Path.Combine("OPP", "Saved", "Logs", "OPP.log"), p);
    }
}
