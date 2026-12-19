namespace TrialsOverlay.Core;

public enum PuzzleFormat { FreeText, Murder, Broadcast, Beguile, Truth, Decoder, Soon, None }

public static class PuzzleCatalog
{
    // The owner's correction of 2026-12-08 (from play and the community's code channels): Teach the Police Officer has a
    // code; Silence the Idol and ESCAPE! have none. Later the same day the owner ruled that Despoil the Auction (`RE_Trial`)
    // has no code either.
    static readonly HashSet<string> NoCode = new(StringComparer.Ordinal)
    {
        "FPB_MT01", "FPB_MT02", "FPB_MT03", "FPC_MT01", "FPC_MT02", "CHA_MT01", "CHA_MT02", "CHA_MT03",
        "PSB_MT02", "PSB_MT03", "PSO_MT01", "PSO_MT02", "ORS_MT01", "ORI_MT01", "ORI_MT02", "MHS_MT02", "MHS_MT03",
        "MHS_MT04", "TFS_MT02", "TFS_MT03", "TFW_MT02", "DTS_MT03", "SM_TRIAL", "SMC_MT01", "SMC_MT02", "SMC_MT03",
        "FP_TRIAL", "CHJ_MT03", "PS_TRIAL", "PSB_MT01", "OR_TRIAL", "ORS_MT02", "ORS_MT03", "TF_TRIAL", "TFS_MT01",
        "TFW_MT01", "TFW_MT03", "DT_TRIAL", "DTS_MT02", "RES_MT02", "TS_TRIAL", "TSR_MT02", "AET_MT01", "AET_MT02", "RE_TRIAL",
    };

    public static PuzzleFormat For(string trialId)
    {
        var id = trialId.ToUpperInvariant();
        if (NoCode.Contains(id)) return PuzzleFormat.None;
        return id switch
        {
            "RES_MT01" => PuzzleFormat.Murder,
            "TSR_MT01" => PuzzleFormat.Broadcast,
            "FPI_MT01" => PuzzleFormat.Beguile,
            "FPI_MT02" => PuzzleFormat.Truth,
            "MHS_MT01" or "CHJ_MT02" or "MH_TRIAL" => PuzzleFormat.Decoder,
            "SR_TRIAL" or "SRR_MT01" or "SRR_MT03" => PuzzleFormat.Soon,
            _ => PuzzleFormat.FreeText,
        };
    }

    /// <summary>True when the code area shows the no-code panel: a trial without a code, or one whose design is coming soon.</summary>
    public static bool ShowsPanel(PuzzleFormat format) => format is PuzzleFormat.None or PuzzleFormat.Soon;

    /// <summary>
    /// The code in the trial's canonical format, so spellings of one code (case, Broadcast pair order, Decoder part order)
    /// agree; the code upper-cased when it does not parse in the trial's format.
    /// </summary>
    public static string Canonical(string trialId, string code) => For(trialId) switch
    {
        PuzzleFormat.Murder when MurderCode.TryParse(code, out var d) => MurderCode.Format(d),
        PuzzleFormat.Broadcast when BroadcastCode.TryParse(code, out var p) => BroadcastCode.Format(p.OrderBy(x => x.Letter).ToArray()),
        PuzzleFormat.Beguile when BeguileCode.TryParse(code, out var s) => BeguileCode.Format(s),
        PuzzleFormat.Decoder when DecoderCode.For(trialId) is { } t && DecoderCode.TryParse(trialId, code, out var v) => DecoderCode.Format(t, v.Parts),
        _ => code.ToUpperInvariant(),
    };

    public static bool Parses(string trialId, string code) => For(trialId) switch
    {
        PuzzleFormat.Murder => MurderCode.TryParse(code, out _),
        PuzzleFormat.Broadcast => BroadcastCode.TryParse(code, out _),
        PuzzleFormat.Beguile => BeguileCode.TryParse(code, out _),
        PuzzleFormat.Truth => TruthCode.TryParse(code, out _),
        PuzzleFormat.Decoder => DecoderCode.TryParse(trialId, code, out _),
        PuzzleFormat.FreeText => true,
        _ => false,
    };
}
