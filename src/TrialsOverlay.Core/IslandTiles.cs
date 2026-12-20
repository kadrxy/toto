namespace TrialsOverlay.Core;

/// <summary>A code as the island draws it: tiles, or one text, or Beguile symbol keys (exactly one is set).</summary>
public sealed record IslandCode(IReadOnlyList<IslandTile>? Tiles, string? Text, IReadOnlyList<string>? Symbols);

/// <summary>One tile of a code: its text and an optional small label above it.</summary>
public sealed record IslandTile(string Text, string? Label);

public static class IslandTiles
{
    /// <summary>The full code of a trial as tiles (Murder, Broadcast, Decoder), symbols (Beguile) or text.</summary>
    public static IslandCode For(string trialId, string code)
    {
        switch (PuzzleCatalog.For(trialId))
        {
            case PuzzleFormat.Murder when MurderCode.TryParse(code, out var d):
                return new IslandCode(new IslandTile[]
                {
                    new(d[0].ToString(System.Globalization.CultureInfo.InvariantCulture), WindowText.MurderKiller),
                    new(d[1].ToString(System.Globalization.CultureInfo.InvariantCulture), WindowText.MurderWeapon),
                    new(d[2].ToString(System.Globalization.CultureInfo.InvariantCulture), WindowText.MurderRoom),
                }, null, null);
            case PuzzleFormat.Broadcast when BroadcastCode.TryParse(code, out var pairs):
                return new IslandCode(BroadcastCode.Format(pairs).Split(' ').Select(t => new IslandTile(t, null)).ToArray(), null, null);
            case PuzzleFormat.Decoder when DecoderCode.For(trialId) is { } shown && DecoderCode.TryParse(trialId, code, out var value):
                return new IslandCode(DecoderCode.DisplayParts(shown, value.Parts).Select(p => new IslandTile(p.Digits, WindowText.DecoderSymbol(p.Symbol))).ToArray(), null, null);
            default:
                return From(CodeSummary.For(trialId, code));
        }
    }

    const string Gap = "·";

    /// <summary>
    /// The pieces typed so far as tiles, a missing part as <c>·</c>: Murder as killer, weapon and room; Broadcast as three slots
    /// (padded); Decoder as its boxes labelled with their symbol (<see cref="WindowText.Unknown"/> for one not picked). Null for
    /// free text and for a format with no slots.
    /// </summary>
    public static IReadOnlyList<IslandTile>? ForDraft(string trialId, string? draft)
    {
        switch (PuzzleCatalog.For(trialId))
        {
            case PuzzleFormat.Murder:
            {
                var digits = CodeDraft.TryParseMurder(draft, out var d) ? d : new int?[3];
                var labels = new[] { WindowText.MurderKiller, WindowText.MurderWeapon, WindowText.MurderRoom };
                return digits.Select((v, i) => new IslandTile(v is { } n ? n.ToString(System.Globalization.CultureInfo.InvariantCulture) : Gap, labels[i])).ToArray();
            }
            case PuzzleFormat.Broadcast:
            {
                var tiles = new List<IslandTile>();
                if (draft is not null)
                    foreach (var token in draft.Split(' ').Take(3))
                        if (token.Length == 3) tiles.Add(new IslandTile(token.Replace('_', '·'), null));
                while (tiles.Count < 3) tiles.Add(new IslandTile(Gap + Gap + Gap, null));
                return tiles;
            }
            case PuzzleFormat.Decoder when DecoderCode.For(trialId) is { } trial:
            {
                if (CodeDraft.TryParseDecoder(trialId, draft, out var boxes))
                    return boxes.Select(b => new IslandTile(DigitsOf(b), b.Symbol is { } s ? WindowText.DecoderSymbol(s) : WindowText.Unknown)).ToArray();
                return trial.Stations.Take(trial.MinParts)
                    .Select(st => new IslandTile(Gap + Gap + Gap, st.Symbol is { } s ? WindowText.DecoderSymbol(s) : WindowText.Unknown)).ToArray();
            }
            default:
                return null;
        }
    }

    static string DigitsOf(DecoderBoxDraft box) =>
        string.Concat(box.Digits.Select(v => v is { } n ? n.ToString(System.Globalization.CultureInfo.InvariantCulture) : Gap));

    /// <summary>The code as one short line (the saved card, the lobby): a Decoder code as its digits, else the one-line summary.</summary>
    public static IslandCode Line(string trialId, string code) =>
        PuzzleCatalog.For(trialId) == PuzzleFormat.Decoder
            ? new IslandCode(null, CodeCandidates.Short(trialId, code), null)
            : From(CodeSummary.For(trialId, code));

    static IslandCode From(CodeSummary s) => new(null, s.Text, s.Symbols);
}
