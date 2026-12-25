using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// LAYOUT-CHECK sizes-*: Düzen's four size rows (Ada boyutu, Boyut, Satır başına, Yan yana / Üst üste), their picks and the miniatures
// drawn at them. Part of LayoutChecks (the check list and the shared helpers are in LayoutChecks.cs).

static partial class LayoutChecks
{
    static int[] Selections(LayoutPage page) =>
        new[] { page.IslandSizeRow.Selected, page.PanelSizeRow.Selected, page.PerRowRow.Selected, page.FlowRow.Selected };

    static string Show(IEnumerable<int> values) => "[" + string.Join(", ", values) + "]";

    // Bound with a size, a shape and no pick: the four rows show them (the option checked is the selected one) and nothing is picked.
    static void SizesBound(ShellView s)
    {
        var picks = Scene(s, islandSize: 125, shape: new PanelShape(75, 6, PanelFlow.Columns));
        LayOut(s);
        var page = s.Settings.Layout;
        Need(Selections(page).SequenceEqual(new[] { 3, 1, 5, 1 }), "the rows show " + Show(Selections(page)) + ", expected [3, 1, 5, 1]");
        foreach (var row in Rows(page)) Need(row.Options[row.Selected].IsChecked == true && row.Options.Count(o => o.IsChecked == true) == 1, "a row's checked option is not its selection");
        Need(picks.IslandSizes.Count == 0 && picks.Shapes.Count == 0, "binding picked");
        Need(Pill(page).Scale == 1.25, "the island is drawn at " + Pill(page).Scale);
    }

    // A size that is not a step, a per-row out of range and an unknown direction take 100 %, the nearest end and side by side.
    static void SizesBoundInvalid(ShellView s)
    {
        var picks = Scene(s, islandSize: 60, shape: new PanelShape(0, 9, (PanelFlow)5));
        LayOut(s);
        var page = s.Settings.Layout;
        Need(Selections(page).SequenceEqual(new[] { 2, 2, 7, 0 }), "the rows show " + Show(Selections(page)) + ", expected [2, 2, 7, 0]");
        Need(picks.IslandSizes.Count == 0 && picks.Shapes.Count == 0, "binding picked");
        // The page's own clamp, not the row's: per row 9 is drawn as 8 (the miniature's grid), per row 0 as 1.
        var sample = PreviewData.PanelSample();
        var anchors = (page.PanelBlock.Place.Horizontal, page.PanelBlock.Place.Vertical);
        SameGrid(Panel(page), PanelGrid.Of(sample.Count, 8, PanelFlow.Rows, anchors.Item1, anchors.Item2), "per row 9");
        var zero = Shells.New();
        Scene(zero, shape: new PanelShape(100, 0, PanelFlow.Rows));
        LayOut(zero);
        Need(zero.Settings.Layout.PerRowRow.Selected == 0, "per row 0 shows " + zero.Settings.Layout.PerRowRow.Selected);
        SameGrid(Panel(zero.Settings.Layout), PanelGrid.Of(sample.Count, 1, PanelFlow.Rows, anchors.Item1, anchors.Item2), "per row 0");
    }

    static void SameGrid(ModifierPanel panel, PanelGrid want, string what)
    {
        var got = panel.Arrangement ?? throw new InvalidOperationException(what + ": the panel has no arrangement");
        Need(got.Shown == want.Shown && got.Plus == want.Plus && got.Columns == want.Columns && got.LineAlign == want.LineAlign && got.Lines.SequenceEqual(want.Lines),
            what + ": the miniature's grid is not PanelGrid.Of for the clamped per row");
    }

    // Left and Right on a row pick the previous and the next option, one pick each, wrapping at the ends; the fill follows.
    static void SizesArrowsPick(ShellView s)
    {
        var picks = Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        var row = page.PerRowRow;
        Need(row.HandleKey(Key.Right), "Right is not the row's");
        Need(picks.Shapes.Count == 1 && picks.Shapes[0].PerRow == 5 && row.Selected == 4, "Right from 4 gave " + string.Join(", ", picks.Shapes) + " (selected " + row.Selected + ")");
        Need(row.HandleKey(Key.Left) && row.HandleKey(Key.Left), "Left is not the row's");
        Need(picks.Shapes.Count == 3 && picks.Shapes[2].PerRow == 3, "two Lefts gave " + string.Join(", ", picks.Shapes.Select(x => x.PerRow)));
        row.Selected = 0;
        Need(row.HandleKey(Key.Left), "Left at the first option is not the row's");
        Need(picks.Shapes.Count == 4 && picks.Shapes[3].PerRow == 8 && row.Selected == 7, "Left from the first option did not wrap to 8: " + string.Join(", ", picks.Shapes.Select(x => x.PerRow)));
        Need(row.HandleKey(Key.Right) && picks.Shapes[^1].PerRow == 1 && row.Selected == 0, "Right from the last option did not wrap to 1");
        Need(!row.HandleKey(Key.Up) && !row.HandleKey(Key.Tab) && picks.Shapes.Count == 5, "another key was taken by the row");
        var flow = page.FlowRow;
        Need(flow.HandleKey(Key.Right) && picks.Shapes[^1].Flow == PanelFlow.Columns && flow.HandleKey(Key.Right) && picks.Shapes[^1].Flow == PanelFlow.Rows,
            "Right on the two-option row did not cycle");
    }

    // Ada boyutu 150: one pick, the island's miniature drawn at 1.5 under the overlay's cap for that size, the block at its place.
    static void SizesIslandPick(ShellView s)
    {
        var picks = Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        page.IslandSizeRow.Options[4].IsChecked = true;
        LayOut(s);
        Need(picks.IslandSizes.SequenceEqual(new[] { 150 }), "the picks are " + Show(picks.IslandSizes));
        Need(picks.Shapes.Count == 0, "an island pick handed over a shape");
        Need(Pill(page).Scale == 1.5, "the island is drawn at " + Pill(page).Scale);
        Need(Pill(page).Cap == IslandFit.Cap(Area.Width, 1.5), "the cap is " + Pill(page).Cap);
        AtItsPlace(page, page.IslandBlock);
    }

    // Ada boyutu 150 moves both the island's scale and its cap; the miniature is drawn once for it: one ExtentChanged, already the drawn
    // size the block ends at (set one after the other, the first draw would be at the new scale under the old cap, a frame at the wrong width).
    static void SizesIslandPickDrawsOnce(ShellView s)
    {
        Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        var raised = new List<Size>();
        Pill(page).ExtentChanged += raised.Add;
        page.IslandSizeRow.Options[4].IsChecked = true;
        LayOut(s);
        Need(raised.Count == 1, "one Ada boyutu pick drew the island " + raised.Count + " times (" + string.Join(", ", raised) + ")");
        // A redraw at the final scale and cap (the Cap setter redraws even for the same value) reports what the one draw must have reported.
        var pill = Pill(page);
        pill.Cap = pill.Cap;
        Need(raised.Count == 2 && Math.Abs(raised[0].Width - raised[1].Width) < 1e-6 && Math.Abs(raised[0].Height - raised[1].Height) < 1e-6,
            "the one draw reported " + raised[0] + ", the island at its size and cap is " + (raised.Count > 1 ? raised[1].ToString() : "not redrawn"));
    }

    // Boyut 50, Satır başına 2, Üst üste: each pick hands over the whole shape, and the panel's miniature is in it, fitted to the area.
    static void SizesPanelPicks(ShellView s)
    {
        var picks = Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        page.PanelSizeRow.Options[0].IsChecked = true;
        page.PerRowRow.Options[1].IsChecked = true;
        page.FlowRow.Options[1].IsChecked = true;
        LayOut(s);
        var want = new[] { new PanelShape(50, 4, PanelFlow.Rows), new PanelShape(50, 2, PanelFlow.Rows), new PanelShape(50, 2, PanelFlow.Columns) };
        Need(picks.Shapes.SequenceEqual(want), "the picks are " + string.Join(", ", picks.Shapes));
        Need(picks.IslandSizes.Count == 0, "a panel pick handed over an island size");
        var panel = Panel(page);
        var sample = PreviewData.PanelSample();
        var anchors = (page.PanelBlock.Place.Horizontal, page.PanelBlock.Place.Vertical);
        var grid = PanelGrid.Of(sample.Count, 2, PanelFlow.Columns, anchors.Item1, anchors.Item2);
        var got = panel.Arrangement ?? throw new InvalidOperationException("the panel has no arrangement");
        Need(got.Shown == grid.Shown && got.Plus == grid.Plus && got.Columns == grid.Columns && got.LineAlign == grid.LineAlign && got.Lines.SequenceEqual(grid.Lines),
            "the miniature's grid is not PanelGrid.Of(sample, 2, Columns, anchors)");
        var fit = PanelFit.Scale((panel.Natural.Width, panel.Natural.Height), Area, 0.5);
        Need(panel.Scale == fit, "the miniature's scale is " + panel.Scale + ", PanelFit gives " + fit);
        AtItsPlace(page, page.PanelBlock);
    }

    // On a 1280 x 720 area a 150 % panel of one modifier a line does not fit: it is drawn smaller, yet Boyut still shows 150.
    static void SizesPanelFit(ShellView s)
    {
        Scene(s, area: (1280, 720), shape: new PanelShape(150, 1, PanelFlow.Rows));
        LayOut(s);
        var page = s.Settings.Layout;
        var panel = Panel(page);
        Need(panel.Scale < 1.5, "the panel is drawn at " + panel.Scale + ", it should not fit at 1.5");
        Need(page.PanelSizeRow.Selected == 4 && page.PanelSizeRow.Options[4].IsChecked == true, "Boyut shows " + page.PanelSizeRow.Selected);
        Need(panel.Scale == PanelFit.Scale((panel.Natural.Width, panel.Natural.Height), (1280, 720), 1.5), "the scale is not PanelFit's");
    }

    // A failed save of a size pick shows on the row above Varsayılana dön; a working pick hides it.
    static void SizesSaveErrorOnRow(ShellView s)
    {
        var picks = Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        var line = (TextBlock)page.FindName("ErrorLine");
        picks.SizesError = "disk dolu";
        page.IslandSizeRow.Options[0].IsChecked = true;
        Need(line.Visibility == Visibility.Visible && line.Text == WindowText.SaveFailed("disk dolu"), "a failed save shows '" + line.Text + "' (" + line.Visibility + ")");
        picks.SizesError = null;
        page.PerRowRow.Options[7].IsChecked = true;
        Need(line.Visibility != Visibility.Visible, "a working pick left the error up");
        picks.SizesError = "kilitli";
        page.FlowRow.Options[1].IsChecked = true;
        Need(line.Visibility == Visibility.Visible && line.Text.Contains("kilitli", StringComparison.Ordinal), "the shape's failed save is not on the row");
    }

    // --preview: both picks change the settings in memory and never reach the save; a normal run saves once and reports.
    static void SizesPreviewSavesNothing(ShellView s)
    {
        var saves = 0;
        string? Save(AppSettings _)
        {
            saves++;
            return null;
        }
        var shape = new PanelShape(75, 2, PanelFlow.Columns);
        var (island, error) = LayoutPick.IslandSize(AppSettings.Default, 150, true, Save);
        Need(saves == 0 && error is null && island.IslandSize == 150, "--preview saved the island size or lost it");
        var (panel, panelError) = LayoutPick.Shape(island, shape, true, Save);
        Need(saves == 0 && panelError is null && PanelShape.Of(panel) == shape && panel.IslandSize == 150, "--preview saved the shape or dropped the size");
        LayoutPick.IslandSize(AppSettings.Default, 150, false, Save);
        LayoutPick.Shape(AppSettings.Default, shape, false, Save);
        Need(saves == 2, "a normal run saved " + saves + " times for two picks");
        var (_, failed) = LayoutPick.Shape(AppSettings.Default, shape, false, _ => "disk dolu");
        Need(failed == "disk dolu", "a normal run hid the save error");

        // Through the page, wired as the app wires --preview.
        saves = 0;
        var settings = AppSettings.Default;
        Scene(s);
        var page = s.Settings.Layout;
        page.BindSizes(settings.IslandSize, PanelShape.Of(settings), size =>
        {
            var (next, e) = LayoutPick.IslandSize(settings, size, true, Save);
            settings = next;
            return e;
        }, picked =>
        {
            var (next, e) = LayoutPick.Shape(settings, picked, true, Save);
            settings = next;
            return e;
        });
        LayOut(s);
        page.IslandSizeRow.Options[0].IsChecked = true;
        page.PanelSizeRow.Options[1].IsChecked = true;
        page.PerRowRow.Options[2].IsChecked = true;
        page.FlowRow.Options[1].IsChecked = true;
        Need(saves == 0 && settings.IslandSize == 50 && PanelShape.Of(settings) == new PanelShape(75, 3, PanelFlow.Columns),
            "the page's --preview picks saved or lost a value: " + settings.IslandSize + " " + PanelShape.Of(settings));
    }

    // Every option is named by its text, the rows by their labels, and the four labels say the keys' texts (upper case, letter-spaced).
    static void SizesNamed(ShellView s)
    {
        Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        var culture = Strings.Current.Culture;
        var percents = AppSettings.Sizes.Select(size => HudSize.Text(size, culture)).ToArray();
        var rows = new (SegmentRow Row, StackPanel Label, string Key, string[] Texts)[]
        {
            (page.IslandSizeRow, (StackPanel)page.FindName("IslandSizeLabel"), WindowText.IslandSizeSetting, percents),
            (page.PanelSizeRow, (StackPanel)page.FindName("PanelSizeLabel"), WindowText.PanelSizeSetting, percents),
            (page.PerRowRow, (StackPanel)page.FindName("PerRowLabel"), WindowText.PanelPerRowSetting, new[] { "1", "2", "3", "4", "5", "6", "7", "8" }),
            (page.FlowRow, (StackPanel)page.FindName("FlowLabel"), WindowText.PanelFlowSetting, new[] { WindowText.PanelFlowRows, WindowText.PanelFlowColumns }),
        };
        foreach (var (row, label, key, texts) in rows)
        {
            Need(row.Options.Count == texts.Length, key + ": " + row.Options.Count + " options");
            for (var i = 0; i < texts.Length; i++)
            {
                Need(row.Options[i].Content as string == texts[i], key + ": option " + i + " says '" + row.Options[i].Content + "', expected '" + texts[i] + "'");
                Need(AutomationProperties.GetName(row.Options[i]) == texts[i], key + ": option " + i + " is named '" + AutomationProperties.GetName(row.Options[i]) + "'");
            }
            var text = string.Concat(label.Children.OfType<TextBlock>().Select(t => t.Text));
            Need(text == key.ToUpper(culture), "the label says '" + text + "', expected '" + key.ToUpper(culture) + "'");
            Need(AutomationProperties.GetName(row) == key, key + ": the row is named '" + AutomationProperties.GetName(row) + "'");
        }
    }
}
