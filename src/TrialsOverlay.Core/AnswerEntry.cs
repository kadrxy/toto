namespace TrialsOverlay.Core;

public sealed record AnswerEntry(string Trial, string Seed, string Code, string? Difficulty, DateTimeOffset SavedAt);
