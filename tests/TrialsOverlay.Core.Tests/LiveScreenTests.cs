namespace TrialsOverlay.Core.Tests;

public sealed class LiveScreenTests
{
    static readonly TrialState Murder = TrialState.Inactive.Apply(new StageInfoEvent(null, "p", "RES_MT01", "Easy", "978978"));

    [Fact] public void LiveScreen_NoLog_ShowsClosed()
    {
        var content = LiveScreen.For(false, true, GameScene.Lobby, Murder);
        Assert.Equal(new LiveContent(LiveKind.SceneText, GameScene.Closed, null), content);
        Assert.Equal("Oyun kapalı", content.Text);
    }

    [Fact] public void LiveScreen_NotCaughtUp_IsEmpty()
    {
        var content = LiveScreen.For(true, false, GameScene.Lobby, TrialState.Inactive);
        Assert.Equal(new LiveContent(LiveKind.Empty, null, null), content);
        Assert.Null(content.Text);
    }

    [Fact] public void LiveScreen_ActiveTrial_IsTrial()
    {
        var content = LiveScreen.For(true, true, GameScene.TrialLoading, Murder);
        Assert.Equal(new LiveContent(LiveKind.Trial, null, "RES_MT01|978978"), content);
        Assert.Null(content.Text);
    }

    [Theory]
    [InlineData(GameScene.Closed, "Oyun kapalı")]
    [InlineData(GameScene.Starting, "Oyun açılıyor")]
    [InlineData(GameScene.MainMenu, "Şu an ana menüdesin")]
    [InlineData(GameScene.Lobby, "Şu an lobidesin")]
    [InlineData(GameScene.TrialLoading, "İmtihan yükleniyor")]
    public void LiveScreen_Scenes_ShowText(GameScene scene, string text)
    {
        var content = LiveScreen.For(true, true, scene, TrialState.Inactive);
        Assert.Equal(new LiveContent(LiveKind.SceneText, scene, null), content);
        Assert.Equal(text, content.Text);
    }

    [Fact] public void LiveScreen_CodeKey_ChangesWithSeed() =>
        Assert.NotEqual(LiveScreen.For(true, true, GameScene.TrialLoading, Murder).CodeKey,
            LiveScreen.For(true, true, GameScene.TrialLoading, Murder.Apply(new StageReadyEvent(null, "RES_MT01", "35035"))).CodeKey);
    [Fact] public void LiveScreen_KeyUnchanged_WhenMirrorWorldArrives() =>
        Assert.Equal(LiveScreen.For(true, true, GameScene.TrialLoading, Murder).CodeKey,
            LiveScreen.For(true, true, GameScene.TrialLoading, Murder.Apply(new VariatorEvent(null, "MirrorWorld"))).CodeKey);

    [Fact] public void LiveScreen_Seedless_CodeKeyIsRunKey()
    {
        var run = TrialState.Inactive.Apply(LogParser.Parse(LogParserTests.SeedlessInfoLine)!);
        Assert.Equal(new LiveContent(LiveKind.Trial, null, "RES_MT01|run:20261207T093911347"), LiveScreen.For(true, true, GameScene.TrialLoading, run));
        var again = run.Apply(LogParser.Parse(LogParserTests.SeedlessInfoLine.Replace("09.39.11:347", "10.02.05:010", StringComparison.Ordinal))!);
        Assert.NotEqual(LiveScreen.For(true, true, GameScene.TrialLoading, run).CodeKey, LiveScreen.For(true, true, GameScene.TrialLoading, again).CodeKey);
    }

    // A seedless start line without a timestamp has no run key; the trial alone still opens the code section.
    [Fact] public void LiveScreen_SeedlessWithoutRunStart_KeyIsTrial() =>
        Assert.Equal("RES_MT01|", LiveScreen.For(true, true, GameScene.TrialLoading,
            TrialState.Inactive.Apply(new StageInfoEvent(null, "p", "RES_MT01", "Easy", null))).CodeKey);
}

[Collection("Language")]
public sealed class LiveContentLanguageTests
{
    // The text is read when it is shown, never stored: the same content reads in the language active at that moment.
    [Fact]
    public void LiveContent_TextFollowsLanguage()
    {
        var previous = Strings.Current;
        try
        {
            var content = LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive);
            Assert.Equal("Şu an lobidesin", content.Text);
            Strings.Use(StringTable.Build(Locales.English, TestLanguage.Load(Locales.English), TestLanguage.Load(Locales.English)));
            Assert.Equal("You're in the lobby", content.Text);
            Strings.Use(StringTable.Build("ar-SA", TestLanguage.Load("ar-SA"), TestLanguage.Load(Locales.English)));
            Assert.Equal(TestLanguage.Load("ar-SA")!.App["Scene.Lobby"], content.Text);
        }
        finally { Strings.Use(previous); }
    }

}
