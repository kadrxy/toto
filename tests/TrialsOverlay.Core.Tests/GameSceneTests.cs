namespace TrialsOverlay.Core.Tests;

public sealed class GameSceneTests
{
    [Theory]
    [InlineData(MapKind.MainMenu, GameScene.MainMenu)]
    [InlineData(MapKind.Lobby, GameScene.Lobby)]
    [InlineData(MapKind.Trial, GameScene.TrialLoading)]
    public void Scene_MapLoad_SetsScene(MapKind kind, GameScene expected) =>
        Assert.Equal(expected, GameScene.Starting.Apply(new MapLoadEvent(null, kind)));

    [Fact] public void Scene_GameExit_IsClosed() => Assert.Equal(GameScene.Closed, GameScene.Lobby.Apply(new GameExitEvent(null)));

    [Fact] public void Scene_OtherEvents_KeepScene() =>
        Assert.Equal(GameScene.Lobby, GameScene.Lobby.Apply(new StageInfoEvent(null, "p", "RES_MT01", "Easy", "978978")));
}
