namespace TrialsOverlay.Core;

/// <summary>What closing the main window does: hide to the tray or exit.</summary>
public enum CloseOutcome
{
    Hide,
    Exit,
}

/// <summary>The close rule: the window hides only when the app keeps running in the background and nothing ends it (Windows signing out, or Exit from the tray).</summary>
public static class CloseAction
{
    public static CloseOutcome For(bool background, bool sessionEnding, bool quitRequested) =>
        sessionEnding || quitRequested ? CloseOutcome.Exit : background ? CloseOutcome.Hide : CloseOutcome.Exit;
}
