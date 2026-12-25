using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// What a laid-out tree shows, read the same way by NotesChecks and FontChecks: an element's box in an ancestor, the shown elements, the
// glyph runs a visual drew and whether a text drew an ellipsis; and the colour a translucent edge has over its part's own fill.
// Program.cs has top-level functions named Descendants and Shown, which hide a `using static` import of these two: call them as
// VisualReading.Descendants and VisualReading.Shown.

/// <summary>Readings of a laid-out visual tree that several checks share.</summary>
static class VisualReading
{
    /// <summary>The element's box (its actual size) in <paramref name="ancestor"/>'s coordinates.</summary>
    public static Rect Bounds(FrameworkElement element, Visual ancestor) =>
        element.TransformToAncestor(ancestor).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));

    /// <summary>
    /// The colour of a part's edge laid over the part's own fill, as #AARRGGBB. The approved pictures' fill also lies under the edge; WPF's
    /// Border paints it only inside, so the theme holds this sum and a check names the two colours it is made of.
    /// </summary>
    public static string Over(string fill, string edge)
    {
        var under = (Color)ColorConverter.ConvertFromString(fill);
        var top = (Color)ColorConverter.ConvertFromString(edge);
        double a = under.A / 255.0, b = top.A / 255.0, sum = b + a * (1 - b);
        byte Mix(byte below, byte above) => (byte)Math.Round(sum == 0 ? 0 : (above * b + below * a * (1 - b)) / sum);
        return Color.FromArgb((byte)Math.Round(sum * 255), Mix(under.R, top.R), Mix(under.G, top.G), Mix(under.B, top.B)).ToString();
    }

    /// <summary>The text on one line, cut to 40 characters (for a check's line).</summary>
    public static string Short(string text)
    {
        var line = text.Replace("\n", " ");
        return line.Length > 40 ? line[..40] + "..." : line;
    }

    /// <summary>Every element under <paramref name="node"/> in its visual tree, depth first.</summary>
    public static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            // A Viewbox whose child was taken out keeps an empty place for it.
            if (child is null) continue;
            yield return child;
            foreach (var deeper in Descendants(child)) yield return deeper;
        }
    }

    /// <summary>Visible itself and every element above it up to <paramref name="root"/> (IsVisible needs a window; the harness has none).</summary>
    public static bool Shown(DependencyObject element, DependencyObject root)
    {
        for (DependencyObject? at = element; at is not null; at = VisualTreeHelper.GetParent(at))
        {
            if (at is UIElement node && node.Visibility != Visibility.Visible) return false;
            if (ReferenceEquals(at, root)) return true;
        }
        return false;
    }

    /// <summary>The glyph runs <paramref name="visual"/> itself drew (its drawing's groups walked, not its children).</summary>
    public static IEnumerable<GlyphRun> GlyphRuns(Visual visual)
    {
        var found = new List<GlyphRun>();
        void Walk(Drawing? drawing)
        {
            switch (drawing)
            {
                case GlyphRunDrawing run:
                    found.Add(run.GlyphRun);
                    break;
                case DrawingGroup group:
                    foreach (var child in group.Children) Walk(child);
                    break;
            }
        }
        Walk(VisualTreeHelper.GetDrawing(visual));
        return found;
    }

    /// <summary>Whether the block drew an ellipsis (its glyph runs hold U+2026); a block that drew no glyphs is an error.</summary>
    public static bool Trimmed(TextBlock block)
    {
        var runs = GlyphRuns(block).ToList();
        if (runs.Count == 0) throw new InvalidOperationException("no glyphs of '" + Short(block.Text) + "'");
        return runs.Any(run => run.Characters?.Contains('\u2026') == true);
    }
}
