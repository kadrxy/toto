using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using TrialsOverlay.App;
using TrialsOverlay.Core;
using static VisualReading;

// The --pages lines of İstatistik.
//   tiles: the two summary tiles are 68 high, radius 14; the 11 Medium label sits above the 22 Bold value, both 40 right of the icon.
//   rows: rounded thumbnails, the plain track and red fill, one line between rows, the count and percent columns tabular and flush right.
//   chips: the trials without a code are glass chips.
//   column-stays: the 1000 px column is at x 124-1124 of the shell under the title, whether or not the page scrolls.

static partial class ModernPageChecks
{
    static partial void StatsPages()
    {
        Line("tiles", StatTiles);
        Line("rows", StatRows);
        Line("chips", StatChips);
        Line("column-stays", StatColumn);
        Cards("stats", "stats-full");
        Textures("stats", "stats-full");
        Fits("stats", "stats-contributors-10");
        foreach (var scene in new[] { "stats", "stats-empty", "stats-full", "stats-contributors-10" }) Budget(scene);
    }

    static T Part<T>(FrameworkElement view, string name) where T : class =>
        view.FindName(name) as T ?? throw new InvalidOperationException("no " + name);

    static void StatTiles()
    {
        var shell = Build("stats", AppTheme.Modern, Locales.Turkish);
        var page = shell.Stats;
        foreach (var (prefix, run) in new[] { ("Total", false), ("Trials", true) })
        {
            var icon = Part<Image>(page, prefix + "Icon");
            var value = Part<TextBlock>(page, prefix + "Number");
            var label = Part<TextBlock>(page, prefix + "Caption");
            DependencyObject at = icon;
            while (at is not PageCard) at = VisualTreeHelper.GetParent(at) ?? throw new InvalidOperationException(prefix + ": the tile is no PageCard");
            var tile = (PageCard)at;
            Need(Near(tile.ActualHeight, 68) && tile.CornerRadius.TopLeft == 14, prefix + ": the tile is " + tile.ActualHeight + " high, radius " + tile.CornerRadius.TopLeft);
            Need(label.FontSize == 11 && label.FontWeight == FontWeights.Medium, prefix + ": the label is " + label.FontSize + " " + label.FontWeight);
            Colour(label.Foreground, "#8CFFFFFF", prefix + "'s label");
            Need(value.FontSize == 22 && value.FontWeight == FontWeights.Bold, prefix + ": the value is " + value.FontSize + " " + value.FontWeight);
            Colour(value.Foreground, "#ECECEF", prefix + "'s value");
            Need(Typography.GetNumeralAlignment(value) == FontNumeralAlignment.Tabular, prefix + ": the value's numerals are not tabular");
            var i = Bounds(icon, tile);
            var l = Bounds(label, tile);
            var v = Bounds(value, tile);
            Need(l.Bottom <= v.Top + 0.5, prefix + ": the label " + Text(l) + " is not above the value " + Text(v));
            Need(Near(l.Left, i.Left + 40) && Near(v.Left, i.Left + 40), prefix + ": the icon is " + Text(i) + ", the label " + Text(l) + ", the value " + Text(v));
            if (!run) continue;
            var of = value.Inlines.OfType<Run>().Last();
            Need(of.Text.StartsWith(" / ", StringComparison.Ordinal) && of.FontSize == 14, "the ' / n' run is '" + of.Text + "' at " + of.FontSize);
            Colour(of.Foreground, "#8CFFFFFF", "the ' / n' run");
        }
    }

    static void StatRows()
    {
        var shell = Build("stats-full", AppTheme.Modern, Locales.Turkish);
        var page = shell.Stats;
        var rows = Part<Panel>(page, "Rows").Children.OfType<Border>().ToList();
        Need(rows.Count > 5, rows.Count + " rows");
        var countRight = double.NaN;
        var percentRight = double.NaN;
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var what = "row " + i;
            Need(row.BorderThickness == new Thickness(0, i == 0 ? 0 : 1, 0, 0), what + " has the lines " + row.BorderThickness);
            Colour(row.BorderBrush, "#14FFFFFF", what + "'s line");
            var grid = (Grid)row.Child;
            UIElement At(int column) => grid.Children.OfType<UIElement>().Single(c => Grid.GetColumn(c) == column);
            var photo = (Border)At(0);
            Need(photo.CornerRadius.TopLeft == 8, what + ": the thumbnail has radius " + photo.CornerRadius.TopLeft);
            Need(LayoutInformation.GetLayoutClip(photo) is null, what + ": the thumbnail is clipped, its right corners are square");
            var track = (Border)At(2);
            Colour(track.Background, "#14FFFFFF", what + "'s track");
            var fill = track.Child as Border ?? throw new InvalidOperationException(what + ": the track's child is no fill");
            Colour(fill.Background, "#E5484D", what + "'s fill");
            // 3 px, on a whole pixel at 150%.
            Need(fill.ActualWidth >= 2.5 && fill.ActualWidth <= track.ActualWidth, what + ": the fill is " + fill.ActualWidth + " wide");
            var count = (TextBlock)At(3);
            var percent = (TextBlock)At(4);
            foreach (var block in new[] { count, percent })
                Need(Typography.GetNumeralAlignment(block) == FontNumeralAlignment.Tabular, what + ": '" + block.Text + "' is not tabular");
            var c = Bounds(count, page).Right;
            var p = Bounds(percent, page).Right;
            if (i == 0) (countRight, percentRight) = (c, p);
            Need(Near(c, countRight) && Near(p, percentRight), what + ": the columns end at " + c + " and " + p + ", not " + countRight + " and " + percentRight);
        }
    }

    static void StatColumn()
    {
        foreach (var (scene, scrolls) in new[] { ("stats", false), ("stats-full", true) })
        {
            var shell = Build(scene, AppTheme.Modern, Locales.Turkish);
            var page = shell.Stats;
            var scroll = Part<ScrollViewer>(page, "Scroll");
            Need(scroll.ScrollableHeight > 0 == scrolls, scene + " scrolls by " + scroll.ScrollableHeight);
            var card = Bounds(Part<FrameworkElement>(page, "RowsCard"), shell);
            var title = Bounds(Part<FrameworkElement>(page, "Title"), shell);
            Need(Near(card.Left, 124) && Near(card.Right, 1124), scene + ": the column is at x " + card.Left.ToString("0.#") + "-" + card.Right.ToString("0.#"));
            Need(Near(title.Left, card.Left), scene + ": the title starts at " + title.Left.ToString("0.#") + ", the cards at " + card.Left.ToString("0.#"));
            Shells.LetGo();
        }
    }

    static void StatChips()
    {
        var shell = Build("stats", AppTheme.Modern, Locales.Turkish);
        var chips = Part<Panel>(shell.Stats, "Chips").Children.OfType<Border>().ToList();
        Need(chips.Count > 0, "no chips");
        foreach (var chip in chips)
        {
            Colour(chip.Background, GlassFill, "a chip");
            Colour(chip.BorderBrush, Over(GlassFill, "#17FFFFFF"), "a chip's edge");
            Need(chip.CornerRadius.TopLeft == 10, "a chip has radius " + chip.CornerRadius.TopLeft);
            var content = (Panel)chip.Child;
            var photo = content.Children.OfType<Border>().Single();
            Need(photo.CornerRadius.TopLeft == 6, "a chip's thumbnail has radius " + photo.CornerRadius.TopLeft);
            Colour(content.Children.OfType<TextBlock>().Single().Foreground, "#B8FFFFFF", "a chip's text");
        }
    }
}
