namespace TrialsOverlay.Core;

public static class RegionNames
{
    /// <summary>The region's name in the active language (<c>Region.&lt;id&gt;</c>); an id with no key shows upper-cased.</summary>
    public static string Display(string regionId)
    {
        var name = Strings.Current.Get("Region." + regionId.ToLowerInvariant());
        return name.Length > 0 ? name : regionId.ToUpperInvariant();
    }
}
