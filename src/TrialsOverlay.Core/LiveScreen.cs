namespace TrialsOverlay.Core;

public enum LiveKind { Empty, SceneText, Trial }

/// <summary>
/// What the live tab shows. <see cref="RunKey"/> changes with the run it shows: it is the run's
/// <see cref="TrialState.RunKey"/>. The scene text is not stored:
/// <see cref="Text"/> reads it in the active language each time, so a language switch re-texts a content already shown.
/// </summary>
public sealed record LiveContent(LiveKind Kind, GameScene? Scene, string? RunKey)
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
        // A run started by a line without a timestamp (the game writes none such) has no run key: the trial alone, so its
        // screen still opens.
        if (state.Active) return new(LiveKind.Trial, null, state.RunKey ?? state.TrialId!.ToUpperInvariant() + "|");
        return new(LiveKind.SceneText, scene, null);
    }

    /// <summary>
    /// A poll that could not read the log (transient IO error, read cap) yields <see cref="LiveKind.Empty"/>.
    /// While anything is shown (the trial view or a scene text) that must change nothing: no reset, no blink,
    /// nothing half-typed lost. With nothing shown, nothing stays shown.
    /// </summary>
    public static bool HoldsView(bool somethingShown, LiveKind kind) => somethingShown && kind == LiveKind.Empty;
}
