namespace TrialsOverlay.Core;

public sealed record AnswerEntry(string Trial, string Seed, string Code, string? Difficulty, DateTimeOffset SavedAt)
{
    /// <summary>True for a code saved without a seed (the game log no longer writes it): <see cref="Seed"/> is empty.</summary>
    public bool IsSeedless => Seed.Length == 0;
}
