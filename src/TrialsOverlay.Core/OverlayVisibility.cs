namespace TrialsOverlay.Core;

public static class OverlayVisibility
{
    public const string GameWindowClass = "UnrealWindow";

    /// <summary>The overlay shows only while a trial is active, the game window is in front and the user has not hidden it.</summary>
    public static bool ShouldShow(TrialState state, string? foregroundClassName, bool userHidden) =>
        state.Active && !userHidden && string.Equals(foregroundClassName, GameWindowClass, StringComparison.Ordinal);
}
