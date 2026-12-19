namespace TrialsOverlay.Core;

public static class OverlayVisibility
{
    public const string GameWindowClass = "UnrealWindow";

    /// <summary>
    /// The island (and every key it holds) belongs to the game only while a game window is in front and the game's log says the game is
    /// running: with <see cref="GameScene.Closed"/> an Unreal Engine window in front is another game's. The trial state does not matter
    /// (the lobby shows too).
    /// </summary>
    public static bool ShouldShow(string? foregroundClassName, GameScene scene) =>
        scene != GameScene.Closed && string.Equals(foregroundClassName, GameWindowClass, StringComparison.Ordinal);
}
