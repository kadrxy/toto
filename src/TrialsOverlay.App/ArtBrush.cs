using System.Windows.Media;

namespace TrialsOverlay.App;

/// <summary>Stretched image brushes made from the bundled art.</summary>
internal static class ArtBrush
{
    /// <summary>
    /// A brush that stretches the art image over the whole element, or null when the art is missing. <paramref name="decodeWidth"/>: the
    /// width the image is decoded at (<see cref="Art.Image"/>), 0 for its own.
    /// </summary>
    public static Brush? Fill(string name, int decodeWidth = 0)
    {
        if (Art.Image(name, decodeWidth) is not { } image) return null;
        var brush = new ImageBrush(image) { Stretch = Stretch.Fill };
        brush.Freeze();
        return brush;
    }
}
