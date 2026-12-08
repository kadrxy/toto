namespace TrialsOverlay.Core;

public enum LiveKind { Empty, SceneText, Trial }

/// <summary>
/// What the live tab shows. CodeKey changes whenever a new trial code should be (re)drawn: it is the run's
/// <see cref="TrialState.RunKey"/>. The scene text is not stored:
/// <see cref="Text"/> reads it in the active language each time, so a language switch re-texts a content already shown.
/// </summary>
public sealed record LiveContent(LiveKind Kind, GameScene? Scene, string? CodeKey)
{
    /// <summary>The scene's text in the active language when <see cref="Scene"/> is set, else null.</summary>
    public string? Text => Scene is { } scene ? WindowText.Scene(scene) : null;
}

public static class LiveScreen
{
    public static LiveContent For(bool logFound, bool caughtUp, GameScene scene, TrialState state)
    {
        if (!logFound) return new(LiveKind.SceneText, GameScene.Closed, null);
        if (!caughtUp) return new(LiveKind.Empty, null, null);
        // A seedless run started by a line without a timestamp (the game writes none such) has no run key: the trial
        // alone, so its code section still opens.
        if (state.Active) return new(LiveKind.Trial, null, state.RunKey ?? state.TrialId!.ToUpperInvariant() + "|");
        return new(LiveKind.SceneText, scene, null);
    }
}
