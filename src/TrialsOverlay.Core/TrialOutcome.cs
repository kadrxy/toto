namespace TrialsOverlay.Core;

/// <summary>How a trial ended, from the phase that follows StageEnding: StageSuccess, StageFail, any other phase (or none yet) is None.</summary>
public enum TrialOutcome { None, Success, Fail }
