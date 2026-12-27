namespace TrialsOverlay.Core;

/// <summary>The look of the Canlı durum tab: design 5 (Plaka), 6 (Afiş) or 7 (Dosya).</summary>
public enum DesignId
{
    Design5 = 5,
    Design6 = 6,
    Design7 = 7,
}

public static class Designs
{
    public const DesignId Default = DesignId.Design5;

    /// <summary>Every design, in picker order.</summary>
    public static IReadOnlyList<DesignId> All { get; } = [DesignId.Design5, DesignId.Design6, DesignId.Design7];
}
