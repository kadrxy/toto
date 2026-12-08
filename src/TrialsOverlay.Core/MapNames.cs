namespace TrialsOverlay.Core;

/// <summary>Map names by the first two characters of a trial id (as on outlasttrialsstats.com).</summary>
public static class MapNames
{
    public static string? For(string trialId) =>
        trialId.Length < 2 ? null : trialId[..2].ToUpperInvariant() switch
        {
            "FP" => "FUN PARK",
            "CH" => "COURTHOUSE",
            "PS" => "POLICE STATION",
            "OR" => "ORPHANAGE",
            "MH" => "DOCKS",
            "SR" => "SUBURB",
            "TF" => "TOY FACTORY",
            "DT" => "DOWN TOWN",
            "SM" => "SHOPPING MALL",
            "RE" => "RESORT",
            "PF" => "PRISON FARM",
            "TS" => "TELEVISION STUDIO",
            "AE" => "ESCAPE",
            _ => null,
        };
}
