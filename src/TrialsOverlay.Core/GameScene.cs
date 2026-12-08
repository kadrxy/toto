namespace TrialsOverlay.Core;

/// <summary>Where the game is, as far as its log tells.</summary>
public enum GameScene { Closed, Starting, MainMenu, Lobby, TrialLoading }

public static class GameSceneRules
{
    public static GameScene Apply(this GameScene scene, LogEvent e) => e switch
    {
        MapLoadEvent { Kind: MapKind.MainMenu } => GameScene.MainMenu,
        MapLoadEvent { Kind: MapKind.Lobby } => GameScene.Lobby,
        MapLoadEvent { Kind: MapKind.Trial } => GameScene.TrialLoading,
        GameExitEvent => GameScene.Closed,
        _ => scene,
    };
}
