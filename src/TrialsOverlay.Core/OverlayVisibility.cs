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

    /// <summary>
    /// The modifier panel shows only while the island could (the same presence: the game in front, the scene open, not hidden with
    /// the hide key), its own switch is on and there is at least one modifier to draw. The island's model, the info key and quick entry do not enter.
    /// </summary>
    public static bool PanelShows(bool islandShown, bool panelOn, int modifierCount) => islandShown && panelOn && modifierCount > 0;

    /// <summary>The rival panel shows only while the island could, its own switch is on and there is at least one rival to name.</summary>
    public static bool RivalsShow(bool islandShown, bool rivalsOn, RivalPanelModel? model) => islandShown && rivalsOn && model is { Names.Count: > 0 };
}
