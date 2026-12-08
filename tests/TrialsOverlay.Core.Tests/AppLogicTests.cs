namespace TrialsOverlay.Core.Tests;

public class AppLogicTests
{
    static TrialState Active() => TrialState.Inactive.Apply(new StageInfoEvent(null, "programCHAIN", "SMC_MT01", "Easy", "396396"));

    [Fact] public void ShouldShow_ActiveAndGameForeground_True() => Assert.True(OverlayVisibility.ShouldShow(Active(), "UnrealWindow", false));
    [Fact] public void ShouldShow_ActiveStateButForegroundNotGame_False() => Assert.False(OverlayVisibility.ShouldShow(Active(), "Notepad", false));
    [Fact] public void ShouldShow_NoForeground_False() => Assert.False(OverlayVisibility.ShouldShow(Active(), null, false));
    [Fact] public void ShouldShow_UserHidden_False() => Assert.False(OverlayVisibility.ShouldShow(Active(), "UnrealWindow", true));
    [Fact] public void ShouldShow_Inactive_False() => Assert.False(OverlayVisibility.ShouldShow(TrialState.Inactive, "UnrealWindow", false));

    [Fact] public void LogPaths_PointsAtGameLog()
    {
        var p = LogPaths.Default();
        Assert.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), p);
        Assert.EndsWith(Path.Combine("OPP", "Saved", "Logs", "OPP.log"), p);
    }

    [Fact] public void TrayText_Strings()
    {
        Assert.Equal("Göster / Gizle (Ctrl+Shift+H)", TrayText.ToggleLabel(true));
        Assert.Equal("Göster / Gizle", TrayText.ToggleLabel(false));
        Assert.Equal("The Outlast Trials Overlay", TrayText.Tooltip(true));
        Assert.Equal("The Outlast Trials Overlay (kısayol alınamadı)", TrayText.Tooltip(false));
        Assert.Equal("Çıkış", TrayText.Exit);
    }
}
