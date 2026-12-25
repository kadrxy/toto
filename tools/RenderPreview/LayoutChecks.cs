using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// LAYOUT-CHECK: Ayarlar > Düzen (LayoutPage, HudBlock). Drags are driven through the block's own drag methods with points in the miniature's
// own coordinates (what a mouse event's GetPosition gives for it); the maximized drags go through the block's measuring seam instead (the
// window's points measured against the element the block picks, as its mouse handlers do). Keys go through its key path with the
// modifiers given (never the real keyboard). Writes only into the <outDir> it is given (one PNG of the maximized drag).

/// <summary>The Düzen tab's scene and its checks.</summary>
static partial class LayoutChecks
{
    /// <summary>The game area the scene and most checks use: 1440p at 150 % (2560 x 1440 px), in DIPs.</summary>
    public static readonly (double Width, double Height) Area = (2560 / 1.5, 1440 / 1.5);

    /// <summary>What the page handed its two picks, and what they answer (null: saved).</summary>
    public sealed class Picks
    {
        public List<(HudPlace Island, HudPlace Panel)> Places { get; } = new();
        public List<bool> Panel { get; } = new();
        public List<int> IslandSizes { get; } = new();
        public List<PanelShape> Shapes { get; } = new();
        public string? PlacesError { get; set; }
        public string? PanelError { get; set; }
        public string? SizesError { get; set; }
        public List<HudPlace> RivalPlaces { get; } = new();
        public List<bool> Rivals { get; } = new();
        public List<int> RivalSizes { get; } = new();
        public string? RivalError { get; set; }
        public string? OnRivalPlace(HudPlace place)
        {
            RivalPlaces.Add(place);
            return RivalError;
        }
        public string? OnRivals(bool on)
        {
            Rivals.Add(on);
            return RivalError;
        }
        public string? OnRivalSize(int size)
        {
            RivalSizes.Add(size);
            return RivalError;
        }
        public string? OnPlaces(HudPlace island, HudPlace panel)
        {
            Places.Add((island, panel));
            return PlacesError;
        }
        public string? OnPanel(bool on)
        {
            Panel.Add(on);
            return PanelError;
        }
        public string? OnIslandSize(int size)
        {
            IslandSizes.Add(size);
            return SizesError;
        }
        public string? OnShape(PanelShape shape)
        {
            Shapes.Add(shape);
            return SizesError;
        }
    }

    /// <summary>
    /// Ayarlar on Düzen, every page bound as the app binds it (in memory; nothing is saved): the two places, the panel's switch, the
    /// island design, the area, the island's size and the panel's shape (default: 100 %, 4 per row, side by side). The picks are recorded
    /// unless <paramref name="placesPick"/> is given.
    /// </summary>
    public static Picks Scene(ShellView shell, HudPlace? island = null, HudPlace? panel = null, bool panelOn = true,
        IslandDesign design = IslandDesign.Classic, (double Width, double Height)? area = null, Func<HudPlace, HudPlace, string?>? placesPick = null,
        int islandSize = HudSize.Default, PanelShape? shape = null)
    {
        var picks = new Picks();
        var size = area ?? Area;
        shell.Settings.BindDesign(DesignId.Design5, _ => null);
        shell.Settings.BindIslandDesign(design, _ => null);
        shell.Settings.BindGeneral(Strings.Current.Language, CursorChoice.Game, false, _ => null, _ => null, _ => null);
        shell.Settings.Bind(new AnswerStore(AnswerTable.Empty, _ => null), null, false, new Window());
        shell.Settings.BindLayout(island ?? HudPlace.IslandDefault, panel ?? HudPlace.PanelDefault, panelOn, design, () => size,
            placesPick ?? picks.OnPlaces, picks.OnPanel);
        shell.Settings.Layout.BindSizes(islandSize, shape ?? PanelShape.Default, picks.OnIslandSize, picks.OnShape);
        shell.Settings.Layout.BindRivals(HudPlace.RivalDefault, true, HudSize.Default, picks.OnRivalPlace, picks.OnRivals, picks.OnRivalSize);
        shell.Settings.ShowPage(SettingsPage.Layout);
        shell.ShowTab(ShellTab.Settings);
        return picks;
    }

    /// <summary>
    /// The language switch gate's scene: the island at the left edge, low (the island sample is wider in Arabic than in Turkish; a place a
    /// third of the frame in would turn a key press into a Start place in one language and a Center place in the other), the panel at
    /// the top right and off, and an arrow key whose save failed (the error on the row).
    /// </summary>
    public static void GateScene(ShellView shell)
    {
        var picks = Scene(shell, new HudPlace(0.05, 0.6), new HudPlace(1, 0), panelOn: false, design: IslandDesign.Strip,
            islandSize: 125, shape: new PanelShape(75, 2, PanelFlow.Columns));
        LayOut(shell);
        picks.PlacesError = "disk dolu";
        shell.Settings.Layout.IslandBlock.HandleKey(Key.Right, ModifierKeys.None);
    }

    /// <summary>Runs every check (one LAYOUT-CHECK line each); returns the number of BAD lines.</summary>
    public static int Run(string outDir, string localesFolder)
    {
        // The island-fit checks claim a screen's DPI (SetRootDpi), so WPF is told the process is per-monitor aware (DpiScope).
        using var perMonitor = DpiScope.PerMonitor();
        var checks = new List<(string Name, string Language, Action<ShellView> Check)>();
        foreach (var (name, fx, fy) in Targets) checks.Add(("drag-to-" + name, Locales.Turkish, s => DragTo(s, fx, fy)));
        checks.Add(("snap-centre-x", Locales.Turkish, SnapCentreX));
        checks.Add(("snap-centre-y", Locales.Turkish, SnapCentreY));
        checks.Add(("snap-edge", Locales.Turkish, SnapEdge));
        checks.Add(("keys-arrow", Locales.Turkish, KeysArrow));
        checks.Add(("keys-shift-arrow", Locales.Turkish, KeysShiftArrow));
        checks.Add(("esc-cancels-drag", Locales.Turkish, EscCancelsDrag));
        checks.Add(("arrows-held-in-drag", Locales.Turkish, ArrowsHeldInDrag));
        checks.Add(("reset", Locales.Turkish, Reset));
        checks.Add(("reset-puts-sizes-back", Locales.Turkish, ResetPutsSizesBack));
        checks.Add(("reset-keeps-panel-switch", Locales.Turkish, ResetKeepsPanelSwitch));
        checks.Add(("reset-shows-save-error", Locales.Turkish, ResetShowsSaveError));
        checks.Add(("switch-dims-and-saves", Locales.Turkish, SwitchDimsAndSaves));
        checks.Add(("save-error-on-row", Locales.Turkish, SaveErrorOnRow));
        checks.Add(("preview-saves-nothing", Locales.Turkish, PreviewSavesNothing));
        checks.Add(("sizes-bound", Locales.Turkish, SizesBound));
        checks.Add(("sizes-bound-invalid", Locales.Turkish, SizesBoundInvalid));
        checks.Add(("sizes-island-pick", Locales.Turkish, SizesIslandPick));
        checks.Add(("sizes-island-pick-draws-once", Locales.Turkish, SizesIslandPickDrawsOnce));
        checks.Add(("sizes-panel-picks", Locales.Turkish, SizesPanelPicks));
        checks.Add(("sizes-arrows-pick", Locales.Turkish, SizesArrowsPick));
        checks.Add(("sizes-panel-fit", Locales.Turkish, SizesPanelFit));
        checks.Add(("sizes-save-error-on-row", Locales.Turkish, SizesSaveErrorOnRow));
        checks.Add(("sizes-preview-saves-nothing", Locales.Turkish, SizesPreviewSavesNothing));
        checks.Add(("sizes-named", Locales.Turkish, SizesNamed));
        checks.Add(("miniature-equals-hudfit", Locales.Turkish, MiniatureEqualsHudFit));
        checks.Add(("miniature-title-whole", Locales.Turkish, MiniatureTitleWhole));
        checks.Add(("design-follows-pick", Locales.Turkish, DesignFollowsPick));
        checks.Add(("blocks-named-and-inert", Locales.Turkish, BlocksNamedAndInert));
        checks.Add(("drag-maximized-150", Locales.Turkish, s => DragMaximized150(s, outDir)));
        checks.Add(("drag-maximized-150-control", Locales.Turkish, DragMaximized150Control));
        foreach (var language in Locales.All) checks.Add(("fits-" + language[..2], language, Fits));
        // The same arrangement on a Modern shell (Düzen is mirrored in Arabic in both themes).
        foreach (var language in Locales.All) checks.Add(("fits-" + language[..2] + "-m", language, _ => Fits(Shells.New(AppTheme.Modern))));
        foreach (var language in new[] { Locales.Turkish, "ar-SA" })
            foreach (var theme in new[] { AppTheme.Modern, AppTheme.Outlast })
                checks.Add(("room-75-" + language[..2] + "-" + theme.ToString().ToLowerInvariant(), language, _ => Room75(theme)));
        checks.Add(("room-normal-16x9", Locales.Turkish, RoomNormal16x9));
        checks.Add(("room-share-75", Locales.Turkish, RoomShare));
        checks.Add(("room-auto-maximized", Locales.Turkish, RoomAuto));
        checks.Add(("room-tabs-normal", Locales.Turkish, _ => RoomTabs(false)));
        checks.Add(("room-tabs-75", Locales.Turkish, _ => RoomTabs(true)));

        foreach (var theme in new[] { AppTheme.Modern, AppTheme.Outlast })
        {
            var suffix = theme == AppTheme.Modern ? "-m" : "";
            foreach (var (name, check) in new (string, Action<ShellView>)[]
            {
                ("rivals-drag", RivalsDrag), ("rivals-keys", RivalsKeys), ("rivals-size", RivalsSize), ("rivals-switch", RivalsSwitch),
                ("rivals-reset", RivalsReset), ("rivals-save-error", RivalsSaveError), ("rivals-reach", RivalsReach),
            })
                checks.Add((name + suffix, Locales.Turkish, _ => check(Shells.New(theme))));
            foreach (var language in Locales.All)
                checks.Add(("rivals-fits-" + language[..2] + suffix, language, _ => RivalsFit(Shells.New(theme))));
        }

        var bad = 0;
        var previous = Art.LocalesFolder;
        try
        {
            foreach (var (name, language, check) in checks)
            {
                Art.LocalesFolder = localesFolder;
                UiLanguage.Use(language);
                var shell = Shells.New();
                try
                {
                    check(shell);
                    Console.WriteLine("LAYOUT-CHECK ok " + name);
                }
                catch (Exception e)
                {
                    bad++;
                    Console.WriteLine("LAYOUT-CHECK BAD " + name + " " + e.Message);
                }
            }
        }
        finally
        {
            Art.LocalesFolder = previous;
            UiLanguage.Use(Locales.Turkish);
        }
        return bad;
    }

    // The island miniature draws the sample's title whole, as the overlay does: its holder is the overlay window's size (the extent in
    // whole device pixels with two to spare), not the bare extent. Every design, every language, at 100 % and at 150 % (the page's own
    // DPI). The title counts as trimmed when its drawn glyph runs hold U+2026, never by a width. Control: the same pill in a box
    // narrower than its extent must read as trimmed, in at least one design and language, so the reading can see a trim.
    static void MiniatureTitleWhole(ShellView unused)
    {
        var cases = new (string Name, double Scale, (double Width, double Height) Area)[] { ("100%", 1, (2560, 1440)), ("150%", 1.5, Area) };
        var shown = 0;
        var controlTrims = 0;
        foreach (var language in Locales.All)
        {
            UiLanguage.Use(language);
            foreach (var (caseName, scale, area) in cases)
                foreach (var design in Enum.GetValues<IslandDesign>())
                {
                    var shell = Shells.New();
                    Scene(shell, design: design, area: area);
                    LayOut(shell);
                    // The page's DPI is the tree's (SetRootDpi raises no DpiChanged, which a window would): the blocks measure again, as a
                    // DPI change makes them.
                    VisualTreeHelper.SetRootDpi(shell, new DpiScale(scale, scale));
                    shell.Settings.Layout.IslandBlock.InvalidateMeasure();
                    shell.Settings.Layout.PanelBlock.InvalidateMeasure();
                    LayOut(shell);
                    var page = shell.Settings.Layout;
                    var pill = Pill(page);
                    var what = language[..2] + " " + caseName + " " + design;
                    var holder = Extent(page.IslandBlock);
                    Need(VisualTreeHelper.GetDpi(page.IslandBlock).DpiScaleX == scale, what + ": the block's DPI is " + VisualTreeHelper.GetDpi(page.IslandBlock).DpiScaleX);
                    Need(holder.Width > 0 && holder.Height > 0, what + ": the island block has no extent");
                    // The overlay window's size: whole device pixels, the body (itself rounded up to a pixel) short of it.
                    Need(Near(holder.Width * scale, Math.Round(holder.Width * scale), 1e-6) && Near(holder.Height * scale, Math.Round(holder.Height * scale), 1e-6),
                        what + ": the holder " + holder + " is not whole device pixels");
                    Need(holder.Width * scale >= pill.Body.ActualWidth * scale + 0.5, what + ": the holder " + holder.Width + " has no slack over the body " + pill.Body.ActualWidth);
                    Need(pill.TitleBlock is { } title, what + ": the miniature has no title");
                    Need(!Trimmed(pill.TitleBlock!), what + ": the miniature's title '" + pill.TitleBlock!.Text + "' ends in an ellipsis (holder " + holder + ")");
                    shown++;

                    // The control: the pill alone in a box 6 DIP narrower than the extent.
                    var box = new IslandPill { Cap = pill.Cap };
                    Size extent = default;
                    box.ExtentChanged += e => extent = e;
                    var root = new Grid();
                    Art.Apply(root.Resources);
                    VisualTreeHelper.SetRootDpi(root, new DpiScale(scale, scale));
                    root.Children.Add(box);
                    box.ApplyLanguage();
                    box.Design = design;
                    box.Show(PreviewData.IslandSample(), false);
                    root.Width = Math.Max(1, extent.Width - 6);
                    root.Height = extent.Height;
                    root.Measure(new Size(root.Width, root.Height));
                    root.Arrange(new Rect(0, 0, root.Width, root.Height));
                    root.UpdateLayout();
                    if (box.TitleBlock is { } narrow && Trimmed(narrow)) controlTrims++;
                }
        }
        Need(shown == Locales.All.Count * cases.Length * Enum.GetValues<IslandDesign>().Length, "the check ran " + shown + " cases");
        Need(controlTrims > 0, "the control (a box 6 DIP narrower than the extent) trims no title, so the reading cannot see a trim");
        Console.WriteLine("LAYOUT-CONTROL miniature-title-whole " + controlTrims + " of " + shown + " narrow boxes trim");
    }

    // Whether the block really drew an ellipsis (its glyph runs hold U+2026); a block that drew no glyphs is an error.
    static bool Trimmed(TextBlock block)
    {
        var glyphs = 0;
        var ellipsis = false;
        void Walk(Drawing? drawing)
        {
            switch (drawing)
            {
                case GlyphRunDrawing run:
                    glyphs++;
                    if (run.GlyphRun.Characters?.Contains('\u2026') == true) ellipsis = true;
                    break;
                case DrawingGroup group:
                    foreach (var child in group.Children) Walk(child);
                    break;
            }
        }
        Walk(VisualTreeHelper.GetDrawing(block));
        if (glyphs == 0) throw new InvalidOperationException("the trim reading found no glyphs of '" + block.Text + "' (is the block laid out?)");
        return ellipsis;
    }

    // The nine drop targets (the block's centre to that point of the frame, past the inset where it is an edge) and the place each gives.
    static readonly (string Name, double X, double Y)[] Targets =
    {
        ("top-left", 0, 0), ("top", 0.5, 0), ("top-right", 1, 0),
        ("left", 0, 0.5), ("centre", 0.5, 0.5), ("right", 1, 0.5),
        ("bottom-left", 0, 1), ("bottom", 0.5, 1), ("bottom-right", 1, 1),
    };

    // Both blocks, from a place in the open to the target: the expected place within 0.005, one save per drop and none during the drag.
    static void DragTo(ShellView s, double fx, double fy)
    {
        var picks = Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        var (fw, fh) = FrameSize(page);
        foreach (var block in Blocks(page))
        {
            block.Place = new HudPlace(0.3, 0.4);
            var saves = picks.Places.Count;
            Drag(block, new Point(fx * fw, fy * fh), () => Need(picks.Places.Count == saves, "a save during the drag"));
            Need(picks.Places.Count == saves + 1, NameOf(block) + ": " + (picks.Places.Count - saves) + " saves for one drop");
            NearPlace(block.Place, fx, fy, 0.005, NameOf(block));
            Need(picks.Places[^1] == (page.IslandBlock.Place, page.PanelBlock.Place), "the save did not hand over both places");
            AtItsPlace(page, block);
        }
    }

    // The island's centre a few DIP off the vertical centre line: it snaps to it, the guide shows during the drag, X is 0.5.
    static void SnapCentreX(ShellView s)
    {
        var picks = Scene(s, island: new HudPlace(0.25, 0.4));
        LayOut(s);
        var page = s.Settings.Layout;
        var (fw, fh) = FrameSize(page);
        var block = page.IslandBlock;
        Drag(block, new Point(fw / 2 + 5, 0.42 * fh), () =>
        {
            Need(Guide(page, "GuideVertical") && !Guide(page, "GuideHorizontal"), "the guides during the drag are " + Guides(page));
            Need(Near(block.Bounds.Left, fw / 2 - block.Bounds.Width / 2, 1e-9), "the block did not snap to the centre line: " + block.Bounds);
        });
        Need(!Guide(page, "GuideVertical") && !Guide(page, "GuideHorizontal"), "a guide stayed after the drop: " + Guides(page));
        Need(Near(block.Place.X, 0.5, 1e-9) && Near(block.Place.Y, 0.42, 1e-9), "the place is " + block.Place);
        Need(picks.Places.Count == 1, picks.Places.Count + " saves");
    }

    // The panel's centre a few DIP above the horizontal centre line: it snaps, its guide shows, Y is 0.5.
    static void SnapCentreY(ShellView s)
    {
        var picks = Scene(s, panel: new HudPlace(0.3, 0.4));
        LayOut(s);
        var page = s.Settings.Layout;
        var (fw, fh) = FrameSize(page);
        var block = page.PanelBlock;
        var centreX = Edge(page) + 40 + block.Bounds.Width / 2;
        Drag(block, new Point(centreX, fh / 2 - 6), () =>
        {
            Need(!Guide(page, "GuideVertical") && Guide(page, "GuideHorizontal"), "the guides during the drag are " + Guides(page));
            Need(Near(block.Bounds.Top, fh / 2 - block.Bounds.Height / 2, 1e-9), "the block did not snap to the centre line: " + block.Bounds);
        });
        Need(Near(block.Place.Y, 0.5, 1e-9), "the place is " + block.Place);
        var expected = HudFit.PlaceOf(centreX - block.Bounds.Width / 2, 0, block.Bounds.Width, block.Bounds.Height, fw, fh).X;
        Need(Near(block.Place.X, expected, 1e-9), "X is " + block.Place.X + ", the drop point says " + expected);
        Need(picks.Places.Count == 1, picks.Places.Count + " saves");
        AtItsPlace(page, block);
    }

    // An edge a few DIP inside the inset snaps to it (no guide): the panel to the bottom left gives (0, 1), the island to the top right (1, 0).
    static void SnapEdge(ShellView s)
    {
        var picks = Scene(s, island: new HudPlace(0.4, 0.5), panel: new HudPlace(0.3, 0.4));
        LayOut(s);
        var page = s.Settings.Layout;
        var (fw, fh) = FrameSize(page);
        var edge = Edge(page);
        var panel = page.PanelBlock;
        var p = panel.Bounds;
        Drag(panel, new Point(edge + 5 + p.Width / 2, fh - edge - 6 - p.Height / 2), () =>
        {
            Need(!Guide(page, "GuideVertical") && !Guide(page, "GuideHorizontal"), "an edge snap showed a guide: " + Guides(page));
            Need(Near(panel.Bounds.Left, edge, 1e-9) && Near(panel.Bounds.Bottom, fh - edge, 1e-9), "the panel did not snap to the inset: " + panel.Bounds);
        });
        Need(panel.Place == new HudPlace(0, 1), "the panel's place is " + panel.Place);
        var island = page.IslandBlock;
        var i = island.Bounds;
        Drag(island, new Point(fw - edge - 4 - i.Width / 2, edge + 3 + i.Height / 2));
        Need(Near(island.Bounds.Right, fw - edge, 1e-9) && Near(island.Bounds.Top, edge, 1e-9), "the island did not snap to the inset: " + island.Bounds);
        Need(island.Place == new HudPlace(1, 0), "the island's place is " + island.Place);
        Need(picks.Places.Count == 2, picks.Places.Count + " saves for two drops");
        AtItsPlace(page, panel);
        AtItsPlace(page, island);
    }

    // The arrows move the island 0.01 of the frame per press and save each press; another key, Ctrl or Alt is not the block's.
    static void KeysArrow(ShellView s)
    {
        var picks = Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        var (fw, fh) = FrameSize(page);
        var edge = Edge(page);
        var block = page.IslandBlock;
        var start = block.Bounds;
        Need(Press(block, Key.Right) && Near(block.Bounds.Left, start.Left + 0.01 * fw, 1e-9), "Right moved it to " + block.Bounds);
        Need(Near(block.Place.X, 0.51, 1e-9) && block.Place.Y == 0, "after Right the place is " + block.Place);
        Need(Press(block, Key.Down) && Near(block.Bounds.Top, edge + 0.01 * fh, 1e-9), "Down moved it to " + block.Bounds);
        Need(Near(block.Place.Y, block.Bounds.Top / fh, 1e-9), "after Down the place is " + block.Place);
        Need(Press(block, Key.Up) && block.Place.Y == 0 && Near(block.Bounds.Top, edge, 1e-9), "Up gave " + block.Place);
        Need(Press(block, Key.Left) && Near(block.Place.X, 0.5, 1e-9), "Left gave " + block.Place);
        Need(picks.Places.Count == 4, picks.Places.Count + " saves for four presses");
        Need(!block.HandleKey(Key.A, ModifierKeys.None), "the block took A");
        Need(!block.HandleKey(Key.Right, ModifierKeys.Control), "the block took Ctrl+Right");
        Need(!block.HandleKey(Key.Right, ModifierKeys.Alt | ModifierKeys.Shift), "the block took Alt+Shift+Right");
        Need(picks.Places.Count == 4 && Near(block.Place.X, 0.5, 1e-9), "a key that is not the block's moved or saved it");
        Need(picks.Places.All(p => p.Panel == HudPlace.PanelDefault), "the panel's place changed with the island's keys");
        AtItsPlace(page, block);
    }

    // Shift moves 0.05; the block stops at the inset, and a press that moves nothing saves nothing.
    static void KeysShiftArrow(ShellView s)
    {
        var picks = Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        var (fw, fh) = FrameSize(page);
        var edge = Edge(page);
        var block = page.PanelBlock;
        var start = block.Bounds;
        Need(Press(block, Key.Right, ModifierKeys.Shift) && Near(block.Bounds.Left, edge + 0.05 * fw, 1e-9), "Shift+Right moved it to " + block.Bounds);
        Need(Press(block, Key.Up, ModifierKeys.Shift) && Near(block.Bounds.Top, start.Top - 0.05 * fh, 1e-9), "Shift+Up moved it to " + block.Bounds);
        Need(Near(block.Place.Y, block.Bounds.Bottom / fh, 1e-9), "a bottom block's place is not its bottom edge: " + block.Place);
        Need(Press(block, Key.Left, ModifierKeys.Shift) && block.Place.X == 0 && Near(block.Bounds.Left, edge, 1e-9), "Shift+Left gave " + block.Place);
        Need(picks.Places.Count == 3, picks.Places.Count + " saves for three presses");
        Need(Press(block, Key.Left, ModifierKeys.Shift) && picks.Places.Count == 3, "a press at the inset saved");
        AtItsPlace(page, block);
    }

    // Varsayılana dön: both places back, one save, the switch untouched.
    static void Reset(ShellView s)
    {
        var picks = Scene(s, island: new HudPlace(0.2, 0.7), panel: new HudPlace(0.9, 0.2));
        LayOut(s);
        var page = s.Settings.Layout;
        Click(page.PanelSwitch);
        Press(page.IslandBlock, Key.Right);
        var saves = picks.Places.Count;
        Click(ResetButton(page));
        Need(picks.Places.Count == saves + 1, picks.Places.Count - saves + " saves for one reset");
        Need(picks.Places[^1] == (HudPlace.IslandDefault, HudPlace.PanelDefault), "the reset saved " + picks.Places[^1]);
        Need(page.IslandBlock.Place == HudPlace.IslandDefault && page.PanelBlock.Place == HudPlace.PanelDefault, "the blocks are at " + page.IslandBlock.Place + ", " + page.PanelBlock.Place);
        Need(page.PanelSwitch.IsChecked == false && picks.Panel.SequenceEqual(new[] { false }) && page.PanelBlock.Opacity == 0.5, "the reset touched the switch");
        LayOut(s);
        AtItsPlace(page, page.IslandBlock);
        AtItsPlace(page, page.PanelBlock);
    }

    // Varsayılana dön after Ada boyutu 50, Boyut 75, Satır başına 2 and Üst üste: the four rows show 100 %, 100 %, 4 and Yan yana again
    // (each its one checked option), the size and shape picks get the defaults (one each, as a row pick hands them over), the miniatures
    // are drawn at them (the island at 1 under the 100 % cap, the panel in the default grid fitted at 1) and both places are back.
    static void ResetPutsSizesBack(ShellView s)
    {
        var picks = Scene(s, island: new HudPlace(0.2, 0.7), panel: new HudPlace(0.9, 0.2));
        LayOut(s);
        var page = s.Settings.Layout;
        page.IslandSizeRow.Options[0].IsChecked = true;
        page.PanelSizeRow.Options[1].IsChecked = true;
        page.PerRowRow.Options[1].IsChecked = true;
        page.FlowRow.Options[1].IsChecked = true;
        LayOut(s);
        Need(Selections(page).SequenceEqual(new[] { 0, 1, 1, 1 }), "the picks left the rows at " + Show(Selections(page)));
        var (sizes, shapes, places) = (picks.IslandSizes.Count, picks.Shapes.Count, picks.Places.Count);
        Click(ResetButton(page));
        LayOut(s);
        Need(Selections(page).SequenceEqual(new[] { 2, 2, 3, 0 }), "after the reset the rows show " + Show(Selections(page)) + ", expected [2, 2, 3, 0] (100 %, 100 %, 4, Yan yana)");
        foreach (var row in Rows(page)) Need(row.Options[row.Selected].IsChecked == true && row.Options.Count(o => o.IsChecked == true) == 1, "a row's checked option is not its selection");
        Need(picks.IslandSizes.Count == sizes + 1 && picks.IslandSizes[^1] == HudSize.Default, "the reset handed the island size pick " + Show(picks.IslandSizes.Skip(sizes)));
        Need(picks.Shapes.Count == shapes + 1 && picks.Shapes[^1] == PanelShape.Default, "the reset handed the shape pick " + string.Join(", ", picks.Shapes.Skip(shapes)));
        Need(picks.Places.Count == places + 1 && picks.Places[^1] == (HudPlace.IslandDefault, HudPlace.PanelDefault), "the reset saved the places " + string.Join(", ", picks.Places.Skip(places)));
        Need(page.IslandBlock.Place == HudPlace.IslandDefault && page.PanelBlock.Place == HudPlace.PanelDefault, "the blocks are at " + page.IslandBlock.Place + ", " + page.PanelBlock.Place);
        Need(Pill(page).Scale == 1 && Pill(page).Cap == IslandFit.Cap(Area.Width, 1), "the island is drawn at " + Pill(page).Scale + " under a cap of " + Pill(page).Cap);
        var panel = Panel(page);
        var sample = PreviewData.PanelSample();
        SameGrid(panel, PanelGrid.Of(sample.Count, PanelShape.Default.PerRow, PanelShape.Default.Flow, page.PanelBlock.Place.Horizontal, page.PanelBlock.Place.Vertical), "after the reset");
        Need(panel.Scale == PanelFit.Scale((panel.Natural.Width, panel.Natural.Height), Area, PanelShape.Default.Factor), "the panel is drawn at " + panel.Scale);
        AtItsPlace(page, page.IslandBlock);
        AtItsPlace(page, page.PanelBlock);
    }

    // Varsayılana dön leaves Eklenti paneli as it is, with the sizes away from their defaults: off stays off (dimmed), on stays on, and
    // the switch's pick is never called.
    static void ResetKeepsPanelSwitch(ShellView s)
    {
        foreach (var on in new[] { false, true })
        {
            var shell = Shells.New();
            var picks = Scene(shell, panelOn: on, islandSize: 50, shape: new PanelShape(75, 2, PanelFlow.Columns));
            LayOut(shell);
            var page = shell.Settings.Layout;
            Click(ResetButton(page));
            Need(page.PanelSwitch.IsChecked == on && picks.Panel.Count == 0 && page.PanelBlock.Opacity == (on ? 1 : 0.5),
                "the reset touched the switch (" + (on ? "on" : "off") + " before, " + page.PanelSwitch.IsChecked + " after, " + picks.Panel.Count + " switch picks)");
        }
    }

    // A failed save in the reset shows on the row above Varsayılana dön, as a row pick's does (the size and shape saves as much as the
    // places'); a reset whose saves all work hides it.
    static void ResetShowsSaveError(ShellView s)
    {
        var picks = Scene(s, islandSize: 50);
        LayOut(s);
        var page = s.Settings.Layout;
        var line = (TextBlock)page.FindName("ErrorLine");
        picks.SizesError = "disk dolu";
        Click(ResetButton(page));
        Need(line.Visibility == Visibility.Visible && line.Text == WindowText.SaveFailed("disk dolu"), "a failed size save in the reset shows '" + line.Text + "' (" + line.Visibility + ")");
        picks.SizesError = null;
        Click(ResetButton(page));
        Need(line.Visibility != Visibility.Visible, "a reset whose saves work left the error up");
        picks.PlacesError = "kilitli";
        Click(ResetButton(page));
        Need(line.Visibility == Visibility.Visible && line.Text.Contains("kilitli", StringComparison.Ordinal), "a failed place save in the reset is not on the row");
    }

    // The switch dims the panel's block (it stays draggable) and hands the value to its pick; binding calls no pick.
    static void SwitchDimsAndSaves(ShellView s)
    {
        var picks = Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        Need(page.PanelSwitch.IsChecked == true && page.PanelBlock.Opacity == 1 && picks.Panel.Count == 0 && picks.Places.Count == 0, "the bind called a pick or dimmed the block");
        Click(page.PanelSwitch);
        Need(picks.Panel.SequenceEqual(new[] { false }) && page.PanelBlock.Opacity == 0.5 && page.IslandBlock.Opacity == 1, "off: picks " + string.Join(",", picks.Panel) + ", opacity " + page.PanelBlock.Opacity);
        var (fw, fh) = FrameSize(page);
        Drag(page.PanelBlock, new Point(0.6 * fw, 0.3 * fh));
        Need(picks.Places.Count == 1 && picks.Panel.Count == 1, "the dimmed block did not drag and save");
        Click(page.PanelSwitch);
        Need(picks.Panel.SequenceEqual(new[] { false, true }) && page.PanelBlock.Opacity == 1, "on again: picks " + string.Join(",", picks.Panel) + ", opacity " + page.PanelBlock.Opacity);

        var off = Shells.New();
        var offPicks = Scene(off, panelOn: false);
        LayOut(off);
        Need(off.Settings.Layout.PanelSwitch.IsChecked == false && off.Settings.Layout.PanelBlock.Opacity == 0.5 && offPicks.Panel.Count == 0, "bound off: the switch or the dim is wrong");
    }

    // A failed save shows on the row (re-texted), a working one hides it, and so does the app's ClearSaveErrors.
    static void SaveErrorOnRow(ShellView s)
    {
        var picks = Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        var line = (TextBlock)page.FindName("ErrorLine");
        picks.PlacesError = "disk dolu";
        Press(page.IslandBlock, Key.Down);
        Need(line.Visibility == Visibility.Visible && line.Text == WindowText.SaveFailed("disk dolu"), "a failed save shows '" + line.Text + "' (" + line.Visibility + ")");
        Click(page.PanelSwitch);
        Need(line.Visibility != Visibility.Visible, "a working save left the error up");
        picks.PanelError = "kilitli";
        Click(page.PanelSwitch);
        Need(line.Visibility == Visibility.Visible && line.Text.Contains("kilitli", StringComparison.Ordinal), "the switch's failed save is not on the row");
        s.Settings.ClearSaveErrors();
        Need(line.Visibility != Visibility.Visible, "ClearSaveErrors left the error up");
    }

    // --preview: the places and the switch change the settings in memory and never reach the save; a normal run saves and reports.
    static void PreviewSavesNothing(ShellView s)
    {
        var saves = 0;
        string? Save(AppSettings _)
        {
            saves++;
            return "never";
        }
        var a = new HudPlace(0.2, 0.8);
        var b = new HudPlace(1, 0);
        var (places, error) = LayoutPick.Places(AppSettings.Default, a, b, true, Save);
        Need(saves == 0 && error is null && places.IslandAt == a && places.PanelAt == b && places.Design == AppSettings.Default.Design, "--preview saved the places or lost them");
        var (panel, panelError) = LayoutPick.Panel(places, false, true, Save);
        Need(saves == 0 && panelError is null && !panel.Panel && panel.IslandAt == a, "--preview saved the switch or dropped a place");
        var (_, failed) = LayoutPick.Places(AppSettings.Default, a, b, false, _ => "disk dolu");
        Need(failed == "disk dolu", "a normal run hid the save error");
        var normal = 0;
        LayoutPick.Panel(AppSettings.Default, false, false, _ => { normal++; return null; });
        Need(normal == 1, "a normal run saved the switch " + normal + " times");

        // Through the page, wired as the app wires --preview.
        var settings = AppSettings.Default;
        Scene(s, placesPick: (island, p) =>
        {
            var (next, e) = LayoutPick.Places(settings, island, p, true, Save);
            settings = next;
            return e;
        });
        LayOut(s);
        var page = s.Settings.Layout;
        var (fw, fh) = FrameSize(page);
        Drag(page.IslandBlock, new Point(0.2 * fw, 0.7 * fh));
        Press(page.PanelBlock, Key.Up);
        Need(saves == 0 && settings.IslandAt == page.IslandBlock.Place && settings.PanelAt == page.PanelBlock.Place, "the page's --preview picks saved or lost a place");
    }

    // In the normal window the screen takes the area's aspect at most 620 x 428 (MiniatureFit's box for the design-size page area), and each
    // block sits exactly where the overlay's own placement puts it on that area, scaled down: the real HudFit.Place (edge 14 on the
    // device-pixel area) times the frame's scale.
    static void MiniatureEqualsHudFit(ShellView s)
    {
        var areas = new (string Name, double Width, double Height, double Scale)[]
        {
            ("1440p150", 2560, 1440, 1.5), ("720p100", 1280, 720, 1), ("ultra", 3440, 1440, 1), ("4x3", 1024, 768, 1), ("portrait", 1080, 1920, 1.25),
        };
        var places = new (HudPlace Island, HudPlace Panel)[]
        {
            (HudPlace.IslandDefault, HudPlace.PanelDefault), (new HudPlace(0.8, 0.5), new HudPlace(0.2, 0.75)), (new HudPlace(1, 1), new HudPlace(0.5, 0)),
        };
        foreach (var (name, pxWidth, pxHeight, scale) in areas)
            foreach (var design in new[] { IslandDesign.Classic, IslandDesign.Dossier })
                foreach (var (island, panel) in places)
                    MiniatureCase(name, pxWidth, pxHeight, scale, design, island, panel, HudSize.Default, PanelShape.Default);
        // The sizes: the island under its cap at its size and the panel in its shape fitted to the area, still where HudFit puts them.
        var sizes = new (int Island, PanelShape Shape)[] { (50, new PanelShape(150, 2, PanelFlow.Columns)), (150, new PanelShape(50, 8, PanelFlow.Rows)),
            (100, new PanelShape(150, 1, PanelFlow.Rows)) };
        foreach (var (name, pxWidth, pxHeight, scale) in areas.Where(a => a.Name is "1440p150" or "720p100"))
            foreach (var design in new[] { IslandDesign.Classic, IslandDesign.Dossier })
                foreach (var (islandSize, shape) in sizes)
                    MiniatureCase(name, pxWidth, pxHeight, scale, design, HudPlace.IslandDefault, HudPlace.PanelDefault, islandSize, shape);
    }

    static void MiniatureCase(string name, double pxWidth, double pxHeight, double scale, IslandDesign design, HudPlace island, HudPlace panel,
        int islandSize, PanelShape shape)
    {
        var shell = Shells.New();
        var area = (pxWidth / scale, pxHeight / scale);
        Scene(shell, island, panel, design: design, area: area, islandSize: islandSize, shape: shape);
        LayOut(shell);
        var page = shell.Settings.Layout;
        var what = name + " " + design + " " + island + " " + panel + " size " + islandSize + " " + shape;
        var s1 = Math.Min(MiniatureFit.BoxWidth / area.Item1, MiniatureFit.BoxHeight / area.Item2);
        Need(Near(page.FrameScale, s1, 1e-12), what + ": scale " + page.FrameScale);
        var (fw, fh) = FrameSize(page, area);
        Need(fw <= MiniatureFit.BoxWidth + 1e-9 && fh <= MiniatureFit.BoxHeight + 1e-9 && Near(fw / fh, area.Item1 / area.Item2, 1e-9), what + ": frame " + fw + " x " + fh);
        Need(Near(page.Miniature.ActualWidth, fw, 0.5) && Near(page.Miniature.ActualHeight, fh, 0.5), what + ": the screen is laid out " + page.Miniature.ActualWidth + " x " + page.Miniature.ActualHeight);
        Need(Pill(page).Scale == HudSize.Factor(islandSize), what + ": the island's scale is " + Pill(page).Scale);
        Need(Pill(page).Cap == IslandFit.Cap(area.Item1, Pill(page).Scale), what + ": the island's cap is " + Pill(page).Cap);
        var drawnPanel = Panel(page);
        var fitted = PanelFit.Scale((drawnPanel.Natural.Width, drawnPanel.Natural.Height), area, HudSize.Factor(shape.Size));
        Need(drawnPanel.Scale == fitted, what + ": the panel is drawn at " + drawnPanel.Scale + ", PanelFit gives " + fitted);
        foreach (var block in Blocks(page))
        {
            var extent = Extent(block);
            Need(extent.Width > 0 && extent.Height > 0, what + ": " + NameOf(block) + " has no extent");
            var (left, top) = HudFit.Place(new ScreenRect(0, 0, pxWidth, pxHeight), scale, block.Place, extent.Width, extent.Height);
            var b = block.Bounds;
            Need(Near(b.Left, left * page.FrameScale, 1e-6) && Near(b.Top, top * page.FrameScale, 1e-6)
                && Near(b.Width, extent.Width * page.FrameScale, 1e-9) && Near(b.Height, extent.Height * page.FrameScale, 1e-9),
                what + ": " + NameOf(block) + " at " + b + ", the overlay's place scaled is (" + left * page.FrameScale + ", " + top * page.FrameScale + ")");
            AtItsPlace(page, block, area);
        }
    }

    static IEnumerable<SegmentRow> Rows(LayoutPage page) => new[] { page.IslandSizeRow, page.PanelSizeRow, page.PerRowRow, page.FlowRow };

    static ModifierPanel Panel(LayoutPage page) => (ModifierPanel)((Grid)page.PanelBlock.Content).Children[0];

    // The island design pick redraws the miniature in the new design, and the block keeps its place at the new size.
    static void DesignFollowsPick(ShellView s)
    {
        Scene(s, island: new HudPlace(0.9, 0.9));
        LayOut(s);
        var page = s.Settings.Layout;
        var before = Extent(page.IslandBlock);
        s.Settings.SetLayoutDesign(IslandDesign.Dossier);
        LayOut(s);
        Need(Pill(page).Design == IslandDesign.Dossier, "the miniature is still " + Pill(page).Design);
        Need(Extent(page.IslandBlock) != before, "the block kept the Klasik size " + before);
        Need(page.IslandBlock.Place == new HudPlace(0.9, 0.9), "the place moved to " + page.IslandBlock.Place);
        AtItsPlace(page, page.IslandBlock);
    }

    // The blocks are named Tab stops (the island first); the pictures inside take no click and are not in the accessibility tree.
    static void BlocksNamedAndInert(ShellView s)
    {
        Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        Need(AutomationProperties.GetName(page.IslandBlock) == WindowText.LayoutIsland && AutomationProperties.GetName(page.PanelBlock) == WindowText.LayoutPanel,
            "the block names are " + AutomationProperties.GetName(page.IslandBlock) + ", " + AutomationProperties.GetName(page.PanelBlock));
        Need(AutomationProperties.GetName(page.PanelSwitch) == WindowText.LayoutPanel && AutomationProperties.GetName(ResetButton(page)) == WindowText.LayoutReset, "the switch or the reset button is unnamed");
        foreach (var block in Blocks(page))
        {
            Need(block.Focusable && block.IsTabStop, NameOf(block) + " is not a Tab stop");
            Need(block.Content is UIElement { IsHitTestVisible: false }, NameOf(block) + "'s picture takes clicks");
            var children = UIElementAutomationPeer.CreatePeerForElement(block).GetChildren();
            Need(children is null || children.Count == 0, NameOf(block) + " exposes its picture to the accessibility tree");
        }
        Need(KeyboardNavigation.GetTabIndex(page.IslandBlock) < KeyboardNavigation.GetTabIndex(page.PanelBlock), "the panel comes first in Tab order");
        Need(KeyboardNavigation.GetTabNavigation(page.Miniature) == KeyboardNavigationMode.Local, "the Tab order is not the screen's own");
    }

    // The shell maximized on the 1440p work area at 150 % at Otomatik (laid out as MainWindow does it, in a Viewbox): the page is scaled up, yet a
    // block dragged with the window's points, each measured against the element the block picks (as a mouse event's GetPosition does),
    // lands with its centre on the drop point, and its place is the one the point gives in the frame.
    static void DragMaximized150(ShellView s, string outDir)
    {
        var (root, page, picks, toRoot, screen) = MaximizedScene(s);
        var (fw, fh) = FrameSize(page);
        foreach (var (block, fx, fy) in MaximizedDrops(page))
        {
            var b = block.Bounds;
            var drop = new Point(screen.Left + fx * screen.Width, screen.Top + fy * screen.Height);
            var saves = picks.Places.Count;
            DragInWindow(block, root, toRoot.Transform(Centre(b)), drop, picked => picked);
            Need(picks.Places.Count == saves + 1, NameOf(block) + ": " + (picks.Places.Count - saves) + " saves");
            var centre = toRoot.Transform(PlacedCentre(page, block, b.Size));
            Need((centre - drop).Length < 0.01, NameOf(block) + ": dropped at " + drop + ", its saved place puts its centre at " + centre);
            var expected = HudFit.PlaceOf(fx * fw - b.Width / 2, fy * fh - b.Height / 2, b.Width, b.Height, fw, fh);
            NearPlace(block.Place, expected.X, expected.Y, 0.005, NameOf(block));
        }
        // The picture shows the blocks where they were dropped (and the panel's rows drawn again for its new anchors).
        LayOut(root, new Size(MaximizedWidth, MaximizedHeight));
        var bmp = new RenderTargetBitmap((int)Math.Round(MaximizedWidth * 1.5), (int)Math.Round(MaximizedHeight * 1.5), 144, 144, PixelFormats.Pbgra32);
        bmp.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        File.WriteAllBytes(Path.Combine(outDir, "layout-drag-maximized-150.png"), stream.ToArray());
    }

    // The guard has teeth: the same window points measured against a wrong element (the window itself, or the block itself) put the
    // block somewhere other than the drop, so drag-maximized-150 fails for a block that measured against either.
    static void DragMaximized150Control(ShellView s)
    {
        var (root, page, _, toRoot, screen) = MaximizedScene(s);
        var wrongs = new (string Name, Func<HudBlock, IInputElement> Element)[] { ("the window", _ => root), ("the block", block => block) };
        foreach (var (wrongName, wrong) in wrongs)
            foreach (var (block, fx, fy) in MaximizedDrops(page))
            {
                block.Place = block == page.IslandBlock ? HudPlace.IslandDefault : HudPlace.PanelDefault;
                LayOut(root, new Size(MaximizedWidth, MaximizedHeight));
                var b = block.Bounds;
                var drop = new Point(screen.Left + fx * screen.Width, screen.Top + fy * screen.Height);
                DragInWindow(block, root, toRoot.Transform(Centre(b)), drop, _ => wrong(block));
                var centre = toRoot.Transform(PlacedCentre(page, block, b.Size));
                Need((centre - drop).Length > 1, NameOf(block) + " measured against " + wrongName + " still lands on the drop " + drop + " (" + centre + ")");
            }
    }

    // The maximized work area of the 1440p monitor at 150 %, in DIPs.
    const double MaximizedWidth = 2560 / 1.5, MaximizedHeight = 1368 / 1.5;

    // Düzen in the shell maximized on that area, scaled up in a Viewbox as MainWindow lays it out: the window's root, the page, the picks,
    // the frame-to-window transform and the frame's rectangle in the window.
    static (Grid Root, LayoutPage Page, Picks Picks, GeneralTransform ToRoot, Rect Screen) MaximizedScene(ShellView s)
    {
        var picks = Scene(s);
        ShellFit.Maximize(s, ShellFrame.Maximized(new Edges(0, 0, 0, 0), MaximizedWidth, MaximizedHeight, UiScale.Auto));
        var root = new Grid { Width = MaximizedWidth, Height = MaximizedHeight, Background = new SolidColorBrush(Color.FromRgb(0x0D, 0x0E, 0x12)) };
        root.Children.Add(new Viewbox { Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, Child = s });
        LayOut(root, new Size(MaximizedWidth, MaximizedHeight));
        var page = s.Settings.Layout;
        var (fw, fh) = FrameSize(page);
        var toRoot = page.Miniature.TransformToAncestor(root);
        var screen = toRoot.TransformBounds(new Rect(0, 0, fw, fh));
        Need(screen.Width > fw * 1.2, "the maximized window does not scale the page up (" + screen.Width + " for " + fw + ")");
        return (root, page, picks, toRoot, screen);
    }

    // Where the maximized checks drop each block (its centre to that point of the frame).
    static (HudBlock Block, double X, double Y)[] MaximizedDrops(LayoutPage page) =>
        new[] { (page.IslandBlock, 0.65, 0.6), (page.PanelBlock, 0.25, 0.3) };

    // A mouse drag in the window from <grab> to <drop> (the window's points, through the midpoint) driven through the block's own
    // measuring seam: each point is measured against the element <reference> makes of the one the block hands over, as GetPosition
    // measures against its argument. The window lays out between the moves, as it does between mouse events.
    static void DragInWindow(HudBlock block, Grid root, Point grab, Point drop, Func<IInputElement, IInputElement> reference)
    {
        Point At(Point point, IInputElement picked) => root.TranslatePoint(point, (UIElement)reference(picked));
        var size = new Size(MaximizedWidth, MaximizedHeight);
        block.BeginDrag(picked => At(grab, picked));
        Need(block.Dragging, NameOf(block) + " did not start a drag");
        block.DragTo(picked => At(new Point((grab.X + drop.X) / 2, (grab.Y + drop.Y) / 2), picked));
        LayOut(root, size);
        block.DragTo(picked => At(drop, picked));
        LayOut(root, size);
        block.EndDrag();
    }

    // The centre of a block of <size> at its saved place on the frame (frame coordinates).
    static Point PlacedCentre(LayoutPage page, HudBlock block, Size size)
    {
        var (fw, fh) = FrameSize(page);
        var (left, top) = HudFit.Place(0, 0, fw, fh, block.Place, size.Width, size.Height, Edge(page));
        return new Point(left + size.Width / 2, top + size.Height / 2);
    }

    static Point Centre(Rect box) => new(box.Left + box.Width / 2, box.Top + box.Height / 2);

    // Esc during a drag: the block back where it started, the guides hidden, the drag over and nothing saved, the mouse-up after it
    // saves nothing either; Esc outside a drag is not the block's.
    static void EscCancelsDrag(ShellView s)
    {
        var picks = Scene(s, island: new HudPlace(0.25, 0.4));
        LayOut(s);
        var page = s.Settings.Layout;
        var (fw, fh) = FrameSize(page);
        var block = page.IslandBlock;
        var from = block.Place;
        var start = block.Bounds;
        block.BeginDrag(Centre(start));
        block.DragTo(new Point(fw / 2 + 3, fh / 2 + 3));
        Need(Guide(page, "GuideVertical") && Guide(page, "GuideHorizontal"), "the guides during the drag are " + Guides(page));
        Need(block.Bounds != start, "the drag did not move the block");
        Need(Press(block, Key.Escape), "Esc during a drag is not the block's");
        Need(!block.Dragging, "Esc did not end the drag");
        Need(block.Place == from && block.Bounds == start, "after Esc the block is at " + block.Bounds + " (" + block.Place + "), it started at " + start + " (" + from + ")");
        Need(!Guide(page, "GuideVertical") && !Guide(page, "GuideHorizontal"), "a guide stayed after Esc: " + Guides(page));
        block.EndDrag();
        Need(picks.Places.Count == 0, picks.Places.Count + " saves");
        Need(!Press(block, Key.Escape), "Esc outside a drag is taken by the block");
    }

    // The arrows during a drag stay the block's (focus does not move off it mid-drag), with any modifier, and neither move it, end the
    // drag nor save; the drop then saves once.
    static void ArrowsHeldInDrag(ShellView s)
    {
        var picks = Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        var block = page.PanelBlock;
        var grab = Centre(block.Bounds);
        block.BeginDrag(grab);
        block.DragTo(grab + new Vector(40, -40));
        var during = block.Bounds;
        foreach (var key in new[] { Key.Left, Key.Right, Key.Up, Key.Down })
            foreach (var modifiers in new[] { ModifierKeys.None, ModifierKeys.Shift, ModifierKeys.Control })
                Need(Press(block, key, modifiers), key + " (" + modifiers + ") during a drag is not the block's");
        Need(block.Dragging && block.Bounds == during, "an arrow moved the block or ended the drag: " + block.Bounds + ", was " + during);
        Need(picks.Places.Count == 0, "an arrow during the drag saved");
        block.EndDrag();
        Need(picks.Places.Count == 1, picks.Places.Count + " saves after the drop");
    }

    // In one language: the four tab labels whole inside their tabs and the fill under Düzen; the screen beside the controls (mirrored in
    // Arabic), every option's text inside its option, the rows, labels, card and Row inside the controls, the card above the save error
    // above Varsayılana dön, all inside the page.
    static void Fits(ShellView s)
    {
        var picks = Scene(s);
        LayOut(s);
        picks.PlacesError = "disk dolu";
        s.Settings.Layout.IslandBlock.HandleKey(Key.Right, ModifierKeys.None);
        LayOut(s);
        var settings = s.Settings;
        var host = (FrameworkElement)settings.FindName("SegHost");
        foreach (var name in new[] { "SegDesign", "SegLayout", "SegGeneral", "SegData" })
        {
            var tab = (RadioButton)settings.FindName(name);
            var text = Descendants(tab).OfType<TextBlock>().SingleOrDefault() ?? throw new InvalidOperationException(name + " has no label");
            Need(text.Text.Length > 0, name + " has an empty label");
            Inside(text, tab, name + " label '" + text.Text + "'");
            if (name == "SegLayout") Need(text.Text == WindowText.SettingsLayout, "the Düzen tab says '" + text.Text + "'");
        }
        var layoutTab = (RadioButton)settings.FindName("SegLayout");
        var indicator = (FrameworkElement)settings.FindName("SegIndicator");
        var tabBox = Box(layoutTab, host);
        var fill = Box(indicator, host);
        Need(layoutTab.IsChecked == true && Near(fill.Left, tabBox.Left, 0.5) && Near(fill.Width, tabBox.Width, 0.5), "the fill is at " + fill + ", the Düzen tab at " + tabBox);

        var page = settings.Layout;
        var card = (FrameworkElement)page.FindName("PanelCard");
        var label = (TextBlock)page.FindName("PanelLabel");
        var reset = ResetButton(page);
        var error = (TextBlock)page.FindName("ErrorLine");
        var row = (FrameworkElement)page.FindName("Row");
        var controls = (FrameworkElement)page.FindName("Controls");
        var screen = (FrameworkElement)page.FindName("Screen");
        Inside(label, card, "the switch card's label '" + label.Text + "'");
        Inside(page.PanelSwitch, card, "the switch");
        foreach (var text in Descendants(reset).OfType<TextBlock>()) Inside(text, reset, "Varsayılana dön '" + text.Text + "'");
        Need(error.Visibility == Visibility.Visible, "no save error on the row");
        var labels = new[] { "IslandSizeLabel", "PanelSizeLabel", "PerRowLabel", "FlowLabel" }.Select(name => (FrameworkElement)page.FindName(name)).ToArray();
        foreach (var segment in Rows(page))
        {
            foreach (var option in segment.Options)
            {
                var text = Descendants(option).OfType<TextBlock>().SingleOrDefault() ?? throw new InvalidOperationException("an option has no text");
                Need(text.Text.Length > 0, "an option has an empty label");
                Inside(text, option, "the option '" + text.Text + "'");
            }
            var optionBoxes = segment.Options.Select(o => Box(o, s)).ToArray();
            for (var k = 1; k < optionBoxes.Length; k++)
                Need(optionBoxes[k - 1].Right <= optionBoxes[k].Left + 0.5, "the options of a row overlap or run right to left in " + Strings.Current.Language);
        }
        foreach (var part in labels.Concat(Rows(page)).Concat(new[] { card, row, reset, error }))
        {
            var inside = Box(part, controls);
            Need(inside.Left >= -0.5 && inside.Top >= -0.5 && inside.Right <= controls.ActualWidth + 0.5 && inside.Bottom <= controls.ActualHeight + 0.5,
                (part.Name.Length > 0 ? part.Name : part.GetType().Name) + " at " + inside + " leaves the controls (" + controls.ActualWidth + " x " + controls.ActualHeight + ")");
        }
        var screenBox = Box(screen, s);
        var controlsBox = Box(controls, s);
        Need(screenBox.Right <= controlsBox.Left + 0.5 || controlsBox.Right <= screenBox.Left + 0.5, "the controls " + controlsBox + " cover the screen " + screenBox);
        Need(Strings.Current.RightToLeft == controlsBox.Right <= screenBox.Left + 0.5, "the columns are " + (Strings.Current.RightToLeft ? "not " : "") + "mirrored in " + Strings.Current.Language);
        var cardBox = Box(card, s);
        var errorBox = Box(error, s);
        var resetBox = Box(reset, s);
        // Varsayılana dön sits at the column's trailing edge (the right one, the left in Arabic).
        Need(Strings.Current.RightToLeft ? Near(resetBox.Left, controlsBox.Left, 0.5) : Near(resetBox.Right, controlsBox.Right, 0.5),
            "Varsayılana dön " + resetBox + " is not at the trailing edge of the controls " + controlsBox);
        Need(cardBox.Bottom <= errorBox.Top + 0.5 && errorBox.Bottom <= resetBox.Top + 0.5, "the column overlaps: card " + cardBox + ", error " + errorBox + ", button " + resetBox);
        // The room the pages have: the page area right of the rail, the shell's height less the Ayarlar frame's own bottom margin.
        var frameBottom = ((FrameworkElement)settings.Content).Margin.Bottom;
        var visible = new Rect(ShellFrame.RailWidth, 0, ShellFrame.PageWidth, ShellFrame.DesignHeight - frameBottom);
        void Seen(params FrameworkElement[] parts)
        {
            foreach (var part in parts)
            {
                var box = Box(part, s);
                Need(box.Left >= visible.Left - 0.5 && box.Top >= visible.Top - 0.5 && box.Right <= visible.Right + 0.5 && box.Bottom <= visible.Bottom + 0.5,
                    (part.Name.Length > 0 ? part.Name : part.GetType().Name) + " at " + box + " leaves the page (" + visible + ")");
            }
        }
        // With the error up the controls may be taller than the room: their end is then a scroll away.
        var scroll = (ScrollViewer)page.FindName("ControlsScroll");
        Seen(screen, scroll, card);
        scroll.ScrollToEnd();
        LayOut(s);
        Seen(row, reset, error);
    }

    // Under the update bar (42 px off the page): the first row and, scrolled to the end, Varsayılana dön are both inside the page, and the
    // scroll bar covers no control. Without a bar and an error the controls need no scrolling.
    static void RivalsReach(ShellView s)
    {
        Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        var scroll = (ScrollViewer)page.FindName("ControlsScroll");
        var controls = (FrameworkElement)page.FindName("Controls");
        var reset = ResetButton(page);
        Need(scroll.ScrollableHeight <= 0.5, "the controls scroll by " + scroll.ScrollableHeight + " with the whole page to themselves");
        s.Settings.Margin = new Thickness(0, 42, 0, 0);
        LayOut(s);
        var bottom = ShellFrame.DesignHeight - ((FrameworkElement)s.Settings.Content).Margin.Bottom;
        Need(Box((FrameworkElement)page.FindName("IslandSizeHost"), s).Top >= Box(scroll, s).Top - 0.5, "the first row starts above the scroller");
        scroll.ScrollToEnd();
        LayOut(s);
        var end = Box(reset, s);
        Need(end.Bottom <= bottom + 0.5 && end.Bottom <= Box(scroll, s).Bottom + 0.5, "Varsayılana dön ends at " + end.Bottom + ", the page at " + bottom);
        foreach (var bar in Descendants(scroll).OfType<System.Windows.Controls.Primitives.ScrollBar>().Where(b => b.IsVisible))
            Need(Rect.Intersect(Box(bar, s), Box(controls, s)) is not { IsEmpty: false, Width: > 0.5 }, "the scroll bar " + Box(bar, s) + " covers the controls " + Box(controls, s));
    }

    // The rival block to the bottom centre: one save of its own place, none of the other two.
    static void RivalsDrag(ShellView s)
    {
        var picks = Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        var (fw, fh) = FrameSize(page);
        var block = page.RivalBlock;
        Drag(block, new Point(0.5 * fw, fh), () => Need(picks.RivalPlaces.Count == 0, "a save during the drag"));
        Need(picks.RivalPlaces.Count == 1 && picks.Places.Count == 0, picks.RivalPlaces.Count + " rival saves, " + picks.Places.Count + " other saves for one drop");
        NearPlace(block.Place, 0.5, 1, 0.005, NameOf(block));
        Need(picks.RivalPlaces[0] == block.Place, "the save handed over " + picks.RivalPlaces[0]);
        AtItsPlace(page, block);
    }

    static void RivalsKeys(ShellView s)
    {
        var picks = Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        var block = page.RivalBlock;
        Need(Press(block, Key.Down) && Press(block, Key.Left, ModifierKeys.Shift), "the arrows are not the block's");
        Need(picks.RivalPlaces.Count == 2 && picks.Places.Count == 0 && picks.RivalPlaces[^1] == block.Place, picks.RivalPlaces.Count + " saves for two presses");
        // Two long presses back to the right end at the inset exactly; a third press there moves and saves nothing.
        Need(Press(block, Key.Right, ModifierKeys.Shift) && Press(block, Key.Right, ModifierKeys.Shift), "Shift+Right is not the block's");
        var saves = picks.RivalPlaces.Count;
        Need(Press(block, Key.Right) && picks.RivalPlaces.Count == saves && block.Place.X == 1, "a press at the inset saved, or the block is at " + block.Place);
        Need(NameOf(block) == WindowText.LayoutRivals && block.IsTabStop, "the block is not a named Tab stop");
        AtItsPlace(page, block);
    }

    static void RivalsSize(ShellView s)
    {
        var picks = Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        page.RivalSizeRow.Options[4].IsChecked = true;
        LayOut(s);
        Need(picks.RivalSizes.SequenceEqual(new[] { 150 }), "the picks are " + Show(picks.RivalSizes));
        Need(picks.IslandSizes.Count == 0 && picks.Shapes.Count == 0, "a rival size pick handed over another size");
        Need(Rivals(page).Scale == 1.5, "the rival panel is drawn at " + Rivals(page).Scale);
        AtItsPlace(page, page.RivalBlock);
    }

    static void RivalsSwitch(ShellView s)
    {
        var picks = Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        Need(page.RivalSwitch.IsChecked == true && page.RivalBlock.Visibility == Visibility.Visible && picks.Rivals.Count == 0, "the bind picked or hid the block");
        Click(page.RivalSwitch);
        Need(picks.Rivals.SequenceEqual(new[] { false }) && page.RivalBlock.Visibility == Visibility.Collapsed, "off: the block stays");
        Need(picks.Panel.Count == 0 && page.PanelBlock.Opacity == 1, "the rival switch touched the modifier panel");
        Click(page.RivalSwitch);
        LayOut(s);
        Need(picks.Rivals.SequenceEqual(new[] { false, true }) && page.RivalBlock.Visibility == Visibility.Visible, "on again: the block is gone");
        AtItsPlace(page, page.RivalBlock);
    }

    // One press puts all three at their defaults, and the rival size back.
    static void RivalsReset(ShellView s)
    {
        var picks = Scene(s, island: new HudPlace(0.2, 0.7), panel: new HudPlace(0.9, 0.2));
        LayOut(s);
        var page = s.Settings.Layout;
        Press(page.RivalBlock, Key.Down, ModifierKeys.Shift);
        page.RivalSizeRow.Options[0].IsChecked = true;
        var (places, sizes) = (picks.RivalPlaces.Count, picks.RivalSizes.Count);
        Click(ResetButton(page));
        LayOut(s);
        Need(picks.RivalPlaces.Count == places + 1 && picks.RivalPlaces[^1] == HudPlace.RivalDefault, "the reset saved the rival place " + picks.RivalPlaces[^1]);
        Need(picks.RivalSizes.Count == sizes + 1 && picks.RivalSizes[^1] == HudSize.Default && page.RivalSizeRow.Selected == 2, "the reset left the rival size");
        Need(page.IslandBlock.Place == HudPlace.IslandDefault && page.PanelBlock.Place == HudPlace.PanelDefault && page.RivalBlock.Place == HudPlace.RivalDefault,
            "the blocks are at " + page.IslandBlock.Place + ", " + page.PanelBlock.Place + ", " + page.RivalBlock.Place);
        AtItsPlace(page, page.RivalBlock);
    }

    // A failed save shows its reason on the row; the block goes back to the default with the reset.
    static void RivalsSaveError(ShellView s)
    {
        var picks = Scene(s);
        LayOut(s);
        var page = s.Settings.Layout;
        var line = (TextBlock)page.FindName("ErrorLine");
        picks.RivalError = "disk dolu";
        Press(page.RivalBlock, Key.Down);
        Need(line.Visibility == Visibility.Visible && line.Text == WindowText.SaveFailed("disk dolu"), "a failed save shows '" + line.Text + "' (" + line.Visibility + ")");
        picks.RivalError = null;
        Click(ResetButton(page));
        Need(line.Visibility != Visibility.Visible && page.RivalBlock.Place == HudPlace.RivalDefault, "the reset left the error or the block");
    }

    // At the design size, with a save error up: the rival card, its switch and its size row inside the controls, the controls inside the page.
    static void RivalsFit(ShellView s)
    {
        var picks = Scene(s);
        LayOut(s);
        picks.PlacesError = "disk dolu";
        s.Settings.Layout.IslandBlock.HandleKey(Key.Right, ModifierKeys.None);
        LayOut(s);
        var page = s.Settings.Layout;
        var card = (FrameworkElement)page.FindName("RivalCard");
        var controls = (FrameworkElement)page.FindName("Controls");
        var label = (TextBlock)page.FindName("RivalLabel");
        Inside(label, card, "the rival card's label '" + label.Text + "'");
        Inside(page.RivalSwitch, card, "the rival switch");
        foreach (var option in page.RivalSizeRow.Options)
            foreach (var text in Descendants(option).OfType<TextBlock>()) Inside(text, option, "the option '" + text.Text + "'");
        Inside(card, controls, "the rival card");
        Inside(page.RivalSizeRow, controls, "the rival size row");
        var scroll = (ScrollViewer)page.FindName("ControlsScroll");
        scroll.ScrollToEnd();
        LayOut(s);
        var box = Box(controls, s);
        var bottom = ShellFrame.DesignHeight - ((FrameworkElement)s.Settings.Content).Margin.Bottom;
        Need(box.Bottom <= bottom + 0.5, "scrolled to the end, the controls end at " + box.Bottom + ", the page at " + bottom);
    }

    static RivalPanel Rivals(LayoutPage page) => (RivalPanel)((Grid)page.RivalBlock.Content).Children[0];

    // --- helpers ---

    static IEnumerable<HudBlock> Blocks(LayoutPage page) => new[] { page.IslandBlock, page.PanelBlock };

    static string NameOf(HudBlock block) => AutomationProperties.GetName(block);

    static Button ResetButton(LayoutPage page) => (Button)page.FindName("ResetButton");

    static IslandPill Pill(LayoutPage page) => (IslandPill)((Grid)page.IslandBlock.Content).Children[0];

    // The element's extent in its own DIPs: the picture's size inside the block (the overlay window's content size).
    static Size Extent(HudBlock block)
    {
        var holder = (Grid)block.Content;
        return new Size(holder.Width, holder.Height);
    }

    static (double Width, double Height) FrameSize(LayoutPage page) => FrameSize(page, Area);

    static (double Width, double Height) FrameSize(LayoutPage page, (double Width, double Height) area) =>
        (area.Width * page.FrameScale, area.Height * page.FrameScale);

    static double Edge(LayoutPage page) => HudFit.Edge * page.FrameScale;

    // The block's centre from where it is to <to> (frame coordinates) in two moves; <during> runs before the drop.
    static void Drag(HudBlock block, Point to, Action? during = null)
    {
        var b = block.Bounds;
        var grab = new Point(b.Left + b.Width / 2, b.Top + b.Height / 2);
        block.BeginDrag(grab);
        Need(block.Dragging, NameOf(block) + " did not start a drag");
        block.DragTo(new Point((grab.X + to.X) / 2, (grab.Y + to.Y) / 2));
        block.DragTo(to);
        during?.Invoke();
        block.EndDrag();
        Need(!block.Dragging, NameOf(block) + " is still dragging");
    }

    static bool Press(HudBlock block, Key key, ModifierKeys modifiers = ModifierKeys.None) => block.HandleKey(key, modifiers);

    // The block is where HudFit.Place puts its place on the frame, as numbers and as laid out on the screen (layout rounding: half a DIP).
    static void AtItsPlace(LayoutPage page, HudBlock block, (double Width, double Height)? area = null)
    {
        var (fw, fh) = FrameSize(page, area ?? Area);
        var b = block.Bounds;
        var (left, top) = HudFit.Place(0, 0, fw, fh, block.Place, b.Width, b.Height, Edge(page));
        Need(Near(b.Left, left, 1e-6) && Near(b.Top, top, 1e-6), NameOf(block) + " at " + b + ", its place " + block.Place + " says (" + left + ", " + top + ")");
        Need(Near(Canvas.GetLeft(block), b.Left, 1e-9) && Near(Canvas.GetTop(block), b.Top, 1e-9), NameOf(block) + "'s canvas place is not its bounds");
        page.UpdateLayout();
        var drawn = block.TransformToAncestor(page.Miniature).Transform(new Point(0, 0));
        Need(Near(drawn.X, b.Left, 0.51) && Near(drawn.Y, b.Top, 0.51), NameOf(block) + " is drawn at " + drawn + ", not " + b.TopLeft);
    }

    static void NearPlace(HudPlace got, double x, double y, double tolerance, string what) =>
        Need(Near(got.X, x, tolerance) && Near(got.Y, y, tolerance), what + ": the place is " + got + ", expected (" + x + ", " + y + ")");

    static bool Guide(LayoutPage page, string name) => ((UIElement)page.FindName(name)).Visibility == Visibility.Visible;

    static string Guides(LayoutPage page) => "vertical " + Guide(page, "GuideVertical") + ", horizontal " + Guide(page, "GuideHorizontal");

    // What a click does: the button's own click handling (a switch toggles and raises Checked or Unchecked).
    static void Click(ButtonBase button) =>
        typeof(ButtonBase).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(button, null);

    static void Inside(FrameworkElement part, FrameworkElement container, string what)
    {
        var box = Box(part, container);
        Need(box.Left >= -0.5 && box.Top >= -0.5 && box.Right <= container.ActualWidth + 0.5 && box.Bottom <= container.ActualHeight + 0.5,
            what + " at " + box + " is cut off in " + container.ActualWidth + " x " + container.ActualHeight);
    }

    static Rect Box(FrameworkElement part, Visual ancestor) =>
        part.TransformToAncestor(ancestor).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));

    static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            yield return child;
            foreach (var deeper in Descendants(child)) yield return deeper;
        }
    }

    static void LayOut(ShellView shell)
    {
        var size = new Size(double.IsNaN(shell.Width) ? ShellFrame.DesignWidth : shell.Width, double.IsNaN(shell.Height) ? ShellFrame.DesignHeight : shell.Height);
        LayOut(shell, size);
    }

    internal static void LayOut(FrameworkElement root, Size size)
    {
        root.Measure(size);
        root.Arrange(new Rect(size));
        root.UpdateLayout();
        root.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
    }

    static bool Near(double a, double b, double tolerance) => Math.Abs(a - b) <= tolerance;

    static void Need(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
