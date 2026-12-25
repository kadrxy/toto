using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using TrialsOverlay.App;
using TrialsOverlay.Core;
using static VisualReading;

// The --pages lines of Ayarlar > Düzen, Kısayollar and Veriler.
//   segment-row: the four size rows of Düzen: 34 high, radius 10, the fill under the picked option.
//   block-lift: a Modern HudBlock has no blur of its own; its Shade is an outline 5 px outside it, shown at once and only while dragged.
//   keys-flow: Modern Kısayollar is not mirrored in Arabic (the text still flows right to left); Outlast is.
//   data-rows: Veriler's rows are split by one line, the delete row has no wash, and the list is the title plate's 64 px taller.
//   drag-guides, delete-red: Düzen's two snap guides and Veriler's delete box are the Modern red.
// ToolPictures draws modern/settings-layout-drag.png: the island mid drag on the centre lines, its outline and both guides shown.

static partial class ModernPageChecks
{
    static readonly KeyAction[] KeyRows = { KeyAction.Hide, KeyAction.Info, KeyAction.Quick };

    static partial void ToolPages()
    {
        Line("segment-row", SegmentRows);
        Line("block-lift", BlockLift);
        Line("keys-flow", KeysFlowRows);
        Line("data-rows", DataRows);
        Line("drag-guides", DragGuides);
        Line("delete-red", DeleteRed);
        foreach (var (page, scene) in new[] { ("layout", "settings-layout"), ("keys", "settings-keys"), ("data", "settings-list-many-result") })
        {
            Cards(page, scene);
            Fits(page, scene);
            Textures(page, scene);
        }
        foreach (var scene in new[] { "settings-layout", "settings-keys", "settings-list", "settings-empty", "settings-broken", "settings-list-many-result" })
            Budget(scene);
    }

    static void DragGuides()
    {
        var page = Build("settings-layout", AppTheme.Modern, Locales.Turkish).Settings.Layout;
        foreach (var name in new[] { "GuideVertical", "GuideHorizontal" })
            Colour(((System.Windows.Shapes.Rectangle)page.FindName(name)).Fill, "#D9E5484D", name);
    }

    static void DeleteRed()
    {
        var box = (Border)DataOf(Build("settings-list", AppTheme.Modern, Locales.Turkish)).FindName("DeleteBox");
        Colour(box.Background, "#14E5484D", "the delete box");
        Colour(box.BorderBrush, Over("#14E5484D", "#33E5484D"), "the delete box's edge");
    }

    static partial void ToolPictures(string outDir)
    {
        var shell = Build("settings-layout", AppTheme.Modern, Locales.Turkish);
        var page = shell.Settings.Layout;
        var block = page.IslandBlock;
        // Grabbed at its centre and carried to the frame's centre, where it snaps to both centre lines.
        block.BeginDrag(new Point(block.Bounds.Left + block.Bounds.Width / 2, block.Bounds.Top + block.Bounds.Height / 2));
        block.DragTo(new Point(page.Miniature.ActualWidth / 2, page.Miniature.ActualHeight / 2));
        KeysChecks.Save(shell, System.IO.Path.Combine(outDir, "modern"), "settings-layout-drag");
        block.CancelDrag();
        Shells.LetGo();
    }

    static void SegmentRows()
    {
        var shell = Build("settings-layout", AppTheme.Modern, Locales.Turkish);
        var page = shell.Settings.Layout;
        foreach (var (name, row) in new[] { ("island size", page.IslandSizeRow), ("panel size", page.PanelSizeRow), ("per row", page.PerRowRow), ("flow", page.FlowRow) })
        {
            var bar = row.Content as PageCard ?? throw new InvalidOperationException(name + ": the track is a " + row.Content?.GetType().Name);
            Need(Near(bar.ActualHeight, 34) && bar.CornerRadius.TopLeft == 10, name + ": the track is " + bar.ActualHeight + " high, radius " + bar.CornerRadius.TopLeft);
            var host = (Grid)bar.Child;
            var fill = (Border)host.Children[0];
            Colour(fill.Background, "#29FFFFFF", name + "'s fill");
            Colour(fill.BorderBrush, Over("#29FFFFFF", "#33FFFFFF"), name + "'s fill edge");
            Need(fill.CornerRadius.TopLeft == 6, name + ": the fill is radius " + fill.CornerRadius.TopLeft);
            foreach (var picked in new[] { 0, row.Options.Count - 1 })
            {
                row.Selected = picked;
                LayOut(shell);
                var option = Bounds(row.Options[picked], host);
                var under = Bounds(fill, host);
                Need(fill.Visibility == Visibility.Visible, name + ": the fill is hidden");
                Need(Near(under.Left, option.Left) && Near(under.Width, option.Width), name + ": the fill is at " + Text(under) + ", option " + picked + " at " + Text(option));
            }
        }
    }

    static void BlockLift()
    {
        foreach (var theme in new[] { AppTheme.Modern, AppTheme.Outlast })
        {
            var shell = Build("settings-layout", theme, Locales.Turkish);
            foreach (var block in new[] { shell.Settings.Layout.IslandBlock, shell.Settings.Layout.PanelBlock })
            {
                var shade = block.Template.FindName("Shade", block) as Border ?? throw new InvalidOperationException(theme + ": no Shade");
                if (theme == AppTheme.Outlast)
                {
                    Need(shade.Effect is BlurEffect { Radius: 10 }, "Outlast's shade has " + (shade.Effect?.ToString() ?? "no effect"));
                    continue;
                }
                var blurred = PageParts(block).Where(e => e.Effect is BlurEffect).Select(e => e.GetType().Name + " '" + e.Name + "'").ToList();
                Need(blurred.Count == 0, "Modern's block has a blur on " + string.Join(", ", blurred));
                Colour(shade.BorderBrush, "#59FFFFFF", "the outline");
                Need(shade.BorderThickness == new Thickness(1), "the outline is " + shade.BorderThickness);
                var box = Bounds(shade, block);
                Need(Near(box.Left, -5) && Near(box.Top, -5) && Near(box.Width, block.ActualWidth + 10) && Near(box.Height, block.ActualHeight + 10),
                    "the outline is " + Text(box) + " on a " + block.ActualWidth.ToString("0.#") + " x " + block.ActualHeight.ToString("0.#") + " block");
                Need(shade.Opacity == 0, "at rest the outline is at " + shade.Opacity);
                block.BeginDrag(new Point(block.Bounds.Left + block.Bounds.Width / 2, block.Bounds.Top + block.Bounds.Height / 2));
                Need(block.Dragging, "no drag started");
                Need(shade.Opacity == 1 && !shade.HasAnimatedProperties, "a drag shows the outline at " + shade.Opacity + ", not at once");
                block.CancelDrag();
            }
        }
    }

    static void KeysFlowRows()
    {
        foreach (var (theme, language) in new[] { (AppTheme.Modern, "ar-SA"), (AppTheme.Modern, Locales.Turkish), (AppTheme.Outlast, "ar-SA") })
        {
            var shell = Build("settings-keys", theme, language);
            var page = shell.Settings.Keys;
            var mirrored = theme == AppTheme.Outlast;
            var card = new Rect();
            foreach (var action in KeyRows)
            {
                card = Bounds(page.RowCard(action), shell);
                var button = Bounds(page.KeyButton(action), shell);
                var name = (TextBlock)page.FindName(action + "Name");
                var what = theme + " " + language[..2] + " " + action;
                Need(name.FlowDirection == (language == "ar-SA" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight), what + ": the name flows " + name.FlowDirection);
                // The card's edge and padding: 17 in.
                Need(mirrored ? Near(button.Left, card.Left + 17) : Near(button.Right, card.Right - 17), what + ": the keycap is " + Text(button) + " in the card " + Text(card));
                if (theme != AppTheme.Modern || language != "ar-SA") continue;
                // The error line under the row keeps its 6 px inset on the side it reads from.
                var error = Ink(page.ErrorLine(action), shell);
                Need(Near(error.Right, card.Right - 6, 2), what + ": the error's glyphs " + Text(error) + " do not end 6 inside the card " + Text(card));
                var ink = Ink(name, shell);
                Need(Near(ink.Right, button.Left - 16, 3), what + ": the name's glyphs " + Text(ink) + " do not end 16 left of the keycap " + Text(button));
            }
            var reset = Bounds(page.ResetButton, shell);
            Need(mirrored ? Near(reset.Left, card.Left) : Near(reset.Right, card.Right), theme + " " + language[..2] + ": the reset button is " + Text(reset) + ", the rows " + Text(card));
            Shells.LetGo();
        }
    }

    static void DataRows()
    {
        var outlast = ListHeight(Build("settings-list-many", AppTheme.Outlast, Locales.Turkish));
        Shells.LetGo();
        var shell = Build("settings-list-many", AppTheme.Modern, Locales.Turkish);
        var tall = ListHeight(shell);
        Need(Near(tall - outlast, 64, 1), "the list is " + tall.ToString("0.#") + " high, Outlast's " + outlast.ToString("0.#"));

        var data = DataOf(shell);
        var list = (ItemsControl)data.FindName("Rows");
        var rows = VisualReading.Descendants(list).OfType<ListBoxItem>()
            .Select(item => VisualReading.Descendants(item).OfType<Border>().First(b => b.Height == 46))
            .OrderBy(row => Bounds(row, data).Top).ToList();
        Need(rows.Count > 3, rows.Count + " rows");
        for (var i = 0; i < rows.Count; i++)
        {
            Need(rows[i].BorderThickness == new Thickness(0, i == 0 ? 0 : 1, 0, 0), "row " + i + " has the lines " + rows[i].BorderThickness);
            Colour(rows[i].BorderBrush, "#14FFFFFF", "row " + i + "'s line");
            if (i > 0) Need(Near(Bounds(rows[i], data).Top, Bounds(rows[i - 1], data).Bottom), "a gap above row " + i);
        }
        var washed = VisualReading.Descendants((DependencyObject)data.FindName("ActsHost")).OfType<Border>()
            .Count(b => b.Background is LinearGradientBrush wash && wash.GradientStops.Any(s => s.Color.A > 0));
        Need(washed == 0, "the delete row has a wash");
    }

    static DataPage DataOf(ShellView shell) => (DataPage)shell.Settings.FindName("DataPageView");

    static double ListHeight(ShellView shell) => ((FrameworkElement)DataOf(shell).FindName("ListHost")).ActualHeight;
}
