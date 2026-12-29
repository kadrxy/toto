using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>What the miniatures on Tasarım and Düzen draw where the player's own state says nothing yet.</summary>
internal static class HudSamples
{
    /// <summary>The player's own level once there is one (the last level has no goal left to show), else the sample.</summary>
    public static LevelView Level(ProgressState? state, bool counter) =>
        state is { HasLevel: true, Level: < XpRules.MaxLevel } own && LevelView.For(own, TrialState.Inactive, null, null, counter) is { } view
            ? view : PreviewData.LevelSample(counter);

    /// <summary>The island as <paramref name="island"/> has it say.</summary>
    public static IslandModel Island(IslandSetup island)
    {
        var model = island.Cut(PreviewData.IslandSample());
        return island.Info ? model : model with { Info = null };
    }
}
