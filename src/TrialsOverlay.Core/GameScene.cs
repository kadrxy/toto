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

public static class IslandScene
{
    /// <summary>
    /// The scene the island may trust: until the log is found and read to its end, the game counts as closed, so a missing log or the
    /// catch-up of a large one never brings up the island or a hotkey over another Unreal Engine game.
    /// </summary>
    public static GameScene ForIsland(this GameScene scene, bool logFound, bool caughtUp) =>
        logFound && caughtUp ? scene : GameScene.Closed;
}
