namespace TrialsOverlay.Core;

/// <summary>Maps the game's internal trial and difficulty ids to display names.</summary>
public static class TrialCatalog
{
    // Each entry is "ID Name": the id is the first token, the name is the rest.
    static readonly string[] Entries =
    {
        "FP_Trial Grind the Bad Apples", "FPB_MT01 Punish the Miscreants", "FPB_MT02 Open the Gates", "FPB_MT03 Deface the Futtermans",
        "FPC_MT01 Drill the Futterman", "FPC_MT02 Redeem Your Freedom", "FPI_MT01 Beguile the Children", "FPI_MT02 Win the Truth",
        "CH_Trial Vindicate the Guilty", "CHA_MT01 Escape the Courthouse", "CHA_MT02 Destroy the Evidence", "CHA_MT03 Fuel the Release",
        "CHJ_MT01 Tilt The Scales of Justice", "CHJ_MT02 Sentence the Prosecuted", "CHJ_MT03 Bribe the Judges",
        "PS_Trial Kill The Snitch", "PSA_MT01 Teach the Police Officer", "PSB_MT01 Cancel the Autopsy", "PSB_MT02 Sabotage the Lockdown",
        "PSB_MT03 Eliminate the Past", "PSO_MT01 Release the Prisoners", "PSO_MT02 Seize the Narcotics",
        "OR_Trial Cleanse the Orphans", "ORS_MT01 Feed the Children", "ORS_MT02 Foster the Orphans", "ORS_MT03 Reunite the Family",
        "ORI_MT01 Gather the Children of God", "ORI_MT02 Compel the Children",
        "MH_Trial Poison the Medicine", "MHS_MT01 Empty the Vault", "MHS_MT02 Poison the Cattle", "MHS_MT03 Stash the Contraband", "MHS_MT04 Cook the Informant",
        "SR_Trial Liquidate the Union", "SRR_MT01 Get Out the Vote", "SRR_MT02 Disrupt the Neighborhood", "SRR_MT03 Eliminate the Legacy",
        "TF_Trial Pervert the Futterman", "TFS_MT01 Crush the Sex Toys", "TFS_MT02 Incinerate the Sex Toys", "TFS_MT03 Fumigate the Factory",
        "TFW_MT01 Shutdown the Factory", "TFW_MT02 Flatten the Foreman", "TFW_MT03 Sanitize the Factory",
        "DT_Trial Pleasure the Prosecutor", "DTS_MT01 Kidnap the Mistress", "DTS_MT02 Spread the Disease", "DTS_MT03 Traffick the Product",
        "SM_Trial Kill the Politician", "SMC_MT01 Investigate the Minotaur", "SMC_MT02 Fabricate the Scandal", "SMC_MT03 Fund the Campaign",
        "RE_Trial Despoil the Auction", "RES_MT01 Solve The Murder", "RES_MT02 Incinerate The Relic", "RES_MT03 Escape the Beloved", "PF_Trial Locksock The Warden",
        "PFC_MT01 Exfiltrate the Prison",
        "TS_Trial Silence the Idol", "TSR_MT01 Cancel the Broadcast", "TSR_MT02 Change the Program", "AET_MT01 Escape the Lies", "AET_MT02 ESCAPE!",
        "BL_Trial Defile the Blood Bag",
    };

    static readonly Dictionary<string, string> Names = Build();

    static Dictionary<string, string> Build()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in Entries)
        {
            int space = entry.IndexOf(' ');
            map.Add(entry[..space], entry[(space + 1)..]); // Add throws on a duplicate id
        }
        return map;
    }

    internal static int Count => Names.Count;

    /// <summary>Every catalog id, in the catalog's own order and spelling.</summary>
    public static IReadOnlyList<string> Ids { get; } = Entries.Select(e => e[..e.IndexOf(' ')]).ToArray();

    /// <summary>The catalog's own spelling of a trial id (compared case-insensitively), or null when unknown.</summary>
    public static string? CanonicalId(string id) => Names.Keys.FirstOrDefault(k => string.Equals(k, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The display name of a trial in the active language (<see cref="Strings.Current"/>: the locale file's <c>trials</c> group),
    /// else its English name; a known level name (<see cref="MapNames.LevelTitle"/>) gives the level's title, any other id is returned unchanged.
    /// </summary>
    public static string TrialName(string trialId) =>
        Names.TryGetValue(trialId, out var name) ? Strings.Current.Trial(CanonicalId(trialId)!) ?? name : MapNames.LevelTitle(trialId) ?? trialId;

    /// <summary>The in-game name of a difficulty, or null when it is not one of the four known values.</summary>
    public static string? DifficultyName(string? difficulty) => difficulty switch
    {
        "Easy" => "Introductory",
        "Normal" => "Standard",
        "Hard" => "Intensive",
        "Insane" => "Psychosurgery",
        _ => null,
    };
}
