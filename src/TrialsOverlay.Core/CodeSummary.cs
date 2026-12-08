namespace TrialsOverlay.Core;

/// <summary>
/// A saved code as one line: either text or, for Beguile the Children, symbol keys to draw as icons.
/// Exactly one of the two is set.
/// </summary>
public sealed record CodeSummary(string? Text, IReadOnlyList<string>? Symbols)
{
    /// <summary>
    /// Beguile codes that parse become symbols, Win the Truth codes that parse become their round digits;
    /// every other code (text formats, trials without a code, unparsed text) stays as stored.
    /// </summary>
    public static CodeSummary For(string trialId, string code)
    {
        switch (PuzzleCatalog.For(trialId))
        {
            case PuzzleFormat.Beguile when BeguileCode.TryParse(code, out var symbols):
                return new CodeSummary(null, symbols);
            case PuzzleFormat.Truth when TruthCode.TryParse(code, out var value):
                return new CodeSummary(TruthCode.Summary(value), null);
            default:
                return new CodeSummary(code, null);
        }
    }
}
