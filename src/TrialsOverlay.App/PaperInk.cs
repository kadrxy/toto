using System.Windows.Media;

namespace TrialsOverlay.App;

/// <summary>The ink colours of the paper look (design 7): dark ink on paper, red ink for what is active or wrong.</summary>
internal static class PaperInk
{
    public static readonly Brush Ink = SpacedText.Hex("#1B1B1B");
    public static readonly Brush Soft = SpacedText.Hex("#B31B1B1B");
    public static readonly Brush Faint = SpacedText.Hex("#661B1B1B");
    /// <summary>A lighter ink line: the outline of an entry card, a room chip, a round tab.</summary>
    public static readonly Brush Line = SpacedText.Hex("#8C1B1B1B");
    public static readonly Brush Red = SpacedText.Hex("#B3261E");
    public static readonly Brush RedWash = SpacedText.Hex("#22B3261E");
}
