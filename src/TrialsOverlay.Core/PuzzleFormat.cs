namespace TrialsOverlay.Core;

public enum PuzzleFormat { FreeText, Murder, Broadcast, Beguile, Truth, None }

public static class PuzzleCatalog
{
    static readonly HashSet<string> NoCode = new(StringComparer.Ordinal)
    {
        "FPB_MT01", "FPB_MT02", "FPB_MT03", "FPC_MT01", "FPC_MT02", "CHA_MT01", "CHA_MT02", "CHA_MT03", "PSA_MT01",
        "PSB_MT02", "PSB_MT03", "PSO_MT01", "PSO_MT02", "ORS_MT01", "ORI_MT01", "ORI_MT02", "MHS_MT02", "MHS_MT03",
        "MHS_MT04", "TFS_MT02", "TFS_MT03", "TFW_MT02", "DTS_MT03", "SM_TRIAL", "SMC_MT01", "SMC_MT02", "SMC_MT03",
        "FP_TRIAL", "CHJ_MT03", "PS_TRIAL", "PSB_MT01", "OR_TRIAL", "ORS_MT02", "ORS_MT03", "SRR_MT03", "TF_TRIAL", "TFS_MT01",
        "TFW_MT01", "TFW_MT03", "DT_TRIAL", "DTS_MT02", "RES_MT02", "TSR_MT02", "AET_MT01",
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
            _ => PuzzleFormat.FreeText,
        };
    }

    public static bool Parses(PuzzleFormat format, string code) => format switch
    {
        PuzzleFormat.Murder => MurderCode.TryParse(code, out _),
        PuzzleFormat.Broadcast => BroadcastCode.TryParse(code, out _),
        PuzzleFormat.Beguile => BeguileCode.TryParse(code, out _),
        PuzzleFormat.Truth => TruthCode.TryParse(code, out _),
        PuzzleFormat.FreeText => true,
        _ => false,
    };
}
