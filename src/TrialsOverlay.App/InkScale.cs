using System.Windows;
using System.Windows.Media;

namespace TrialsOverlay.App;

/// <summary>
/// The text colours a view sets from code, one per theme (the dictionaries' <c>Inks</c>). Outlast: white at the alpha asked for. Modern:
/// the alpha names a role, <see cref="Strong"/> from 0xE0, <see cref="Soft"/> from 0x99, else <see cref="Faint"/>. Every brush is frozen.
/// </summary>
public sealed class InkScale
{
    readonly Dictionary<byte, Brush> white = new();
    readonly Dictionary<byte, Brush> red = new();
    Brush? strong, soft, faint;

    /// <summary>Text (null in Outlast, which keeps the alpha).</summary>
    public Brush? Strong { get; set; }

    /// <summary>Soft text.</summary>
    public Brush? Soft { get; set; }

    /// <summary>Labels and the like.</summary>
    public Brush? Faint { get; set; }

    /// <summary>The theme's red.</summary>
    public Color Accent { get; set; }

    /// <summary>The application's scale: the active theme's.</summary>
    public static InkScale Active => (InkScale)Application.Current.FindResource("Inks");

    /// <summary>The text brush for white at <paramref name="alpha"/> in Outlast.</summary>
    public Brush At(byte alpha)
    {
        if (Strong is null) return Cached(white, alpha, Color.FromArgb(alpha, 0xFF, 0xFF, 0xFF));
        if (alpha >= 0xE0) return strong ??= Frozen(Strong);
        if (alpha >= 0x99) return soft ??= Frozen(Soft!);
        return faint ??= Frozen(Faint!);
    }

    /// <summary>The theme's red at <paramref name="alpha"/>.</summary>
    public Brush Red(byte alpha = 0xFF) => Cached(red, alpha, Color.FromArgb(alpha, Accent.R, Accent.G, Accent.B));

    /// <summary>
    /// The alpha of a part's edge in the same colour as its fill: Outlast draws the edge as given; Modern lays it over the fill (the sum in
    /// <see cref="GlassInk"/>), because WPF paints the fill only inside the edge.
    /// </summary>
    public byte Rim(byte fill, byte edge) =>
        Strong is null ? edge : (byte)Math.Round(255 - (255 - fill) * (255 - edge) / 255.0);

    static Brush Cached(Dictionary<byte, Brush> cache, byte alpha, Color colour)
    {
        if (!cache.TryGetValue(alpha, out var brush)) cache[alpha] = brush = Frozen(new SolidColorBrush(colour));
        return brush;
    }

    // A frozen copy: the dictionary's own brush stays as it is.
    static Brush Frozen(Brush brush)
    {
        var copy = brush.CloneCurrentValue();
        copy.Freeze();
        return copy;
    }
}
