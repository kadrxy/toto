using System.Windows.Media;

namespace TrialsOverlay.App;

/// <summary>Stretched image brushes made from the bundled art.</summary>
internal static class ArtBrush
{
    /// <summary>A brush that stretches the art image over the whole element, or null when the art is missing.</summary>
    public static Brush? Fill(string name)
    {
        if (Art.Image(name) is not { } image) return null;
        var brush = new ImageBrush(image) { Stretch = Stretch.Fill };
        brush.Freeze();
        return brush;
    }
}
