using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>A piece TOTO draws over the game, as Düzen sets it.</summary>
public enum HudPiece { Island, Panel, Level, Goal }

/// <summary>
/// The Düzen page: a miniature of the game screen (the aspect of the area the overlay last used, else the window's monitor) with the four
/// pieces where the overlay would put them, each in a <see cref="HudBlock"/> drawn at the frame's scale from the samples
/// (<see cref="PreviewData"/>, the player's own level once there is one), and beside it the settings of the picked piece
/// (LayoutPage.Piece.cs). A block is picked by a press, by the keyboard or by the icon row over the settings; a drop or an arrow key saves its
/// place. The goal counter hangs on a side of the level panel, which then draws it, or stands on a place of its own; the Kapsül look's map line
/// hangs on a side of the island: both are dragged as covers over the part (<see cref="HudBlock.Docking"/>). Everything is one
/// <see cref="HudSetup"/>: each change is drawn at once and goes through one pick, as the overlay takes it. A piece that is switched off is
/// dimmed. No caption text. The miniature's size follows the page area the settings view hands over
/// (<see cref="SetPageArea"/>, <see cref="MiniatureFit"/>): 620 x 428 at most in the normal window, a box grown by the extra room in a larger one.
/// </summary>
public partial class LayoutPage : UserControl
{
    const double Dimmed = 0.28;
    // The photo behind the pieces: the sample trial's.
    const string SceneTrial = "CHJ_MT02";
    const int SceneWidth = 640;
    // How far off the level panel the goal counter still hangs on it, beyond half its own size.
    const double DockReach = 14;
    // What the page keeps of its height: the room under the screen and its own top margin.
    const double Under = 12, PageTop = 8;

    readonly IslandPill pill = new();
    readonly ModifierPanel panel = new();
    readonly LevelPanel levelPanel = new();
    readonly GoalPanel goalPanel = new();
    Func<(double Width, double Height)> area = () => (1920, 1080);
    Func<HudSetup, string?> pick = _ => null;
    HudSetup hud = HudSetup.Default;
    // İlerleme's state: the goal, and the player's own level in the miniature; null in a shell without data.
    ProgressStore? progress;
    // What each miniature was last drawn from (null: draw it again): a drag and most picks change one of them.
    (IslandParts Says, bool Info)? islandDrawn;
    (HudAnchor Horizontal, HudAnchor Vertical, PanelShape Shape, bool Names, Size Room)? panelDrawn;
    (LevelView View, LevelDesign Design, int Size, LevelParts Parts, HudSide Goal, Size Room)? levelDrawn;
    (LevelGoal Goal, LevelDesign Design, int Size, Size Room)? goalDrawn;
    // The side a dragged goal counter hangs on now (null: none is dragged), and the piece a dragged part hangs on as it was when the drag
    // began: it may shift under the pointer as the part changes sides.
    HudSide? goalOver;
    Rect holds;
    Size room = new(1920, 1080);
    // The page area the settings view has, in design px (the design size until it is laid out).
    Size pageArea = new(ShellFrame.PageWidth, ShellFrame.PageHeight);
    // The height the screen has (NaN until the settings view is laid out).
    double screenRoom = double.NaN;
    string? error;
    bool bound;

    public LayoutPage()
    {
        InitializeComponent();
        GuideVertical.Fill = GuideHorizontal.Fill = InkScale.Active.Red(0xD9);
        IslandBlock = new HudBlock(pill, HudPlace.IslandDefault);
        PanelBlock = new HudBlock(panel, HudPlace.PanelDefault);
        LevelBlock = new HudBlock(levelPanel, HudPlace.LevelDefault);
        GoalBlock = new HudBlock(goalPanel, HudPlace.GoalDefault) { Docking = DockGoal };
        MapBlock = new HudBlock(new NoContent(), HudPlace.IslandDefault) { Docking = DockMap, Visibility = Visibility.Collapsed };
        // Tab order: the pieces in the icon row's order, the map line after its island (the dragged block rises above the others, which
        // reorders the drawing only).
        var blocks = new[] { IslandBlock, MapBlock, PanelBlock, LevelBlock, GoalBlock };
        for (var i = 0; i < blocks.Length; i++)
        {
            var piece = PieceOf(blocks[i]);
            KeyboardNavigation.SetTabIndex(blocks[i], i);
            Panel.SetZIndex(blocks[i], blocks[i].Docking is null ? 0 : 2);
            Stage.Children.Add(blocks[i]);
            blocks[i].Guides += ShowGuides;
            blocks[i].Chosen += () => Choose(piece);
        }
        IslandBlock.Moved += place => Set(hud with { Island = hud.Island with { Place = place } });
        PanelBlock.Moved += place => Set(hud with { Panel = hud.Panel with { Place = place } });
        LevelBlock.Moved += place => Set(hud with { Level = hud.Level with { Place = place } });
        IslandBlock.Shifted += PlaceParts;
        LevelBlock.Shifted += PlaceParts;
        GoalBlock.DragStarted += () =>
        {
            goalOver = hud.Goal.Side;
            holds = LevelBlock.On(levelPanel.MainBounds);
        };
        GoalBlock.Docked += () => DropGoal(hud.Goal with { Side = goalOver ?? hud.Goal.Side });
        GoalBlock.Moved += place => DropGoal(hud.Goal with { Side = HudSide.Free, Place = place });
        GoalBlock.SidePicked += side => Set(hud with { Goal = hud.Goal with { Side = side } });
        GoalBlock.DragEnded += () =>
        {
            goalOver = null;
            Draw();
        };
        MapBlock.DragStarted += () => holds = IslandBlock.On(pill.PodsBounds);
        MapBlock.Docked += () => Set(hud with { Island = hud.Island with { MapSide = pill.MapSide } });
        MapBlock.SidePicked += side => Set(hud with { Island = hud.Island with { MapSide = side } });
        MapBlock.DragEnded += Draw;
        BuildPiece();
        Screen.SizeChanged += (_, e) => Screen.Clip = new RectangleGeometry(new Rect(e.NewSize), 6, 6);
        IsVisibleChanged += (_, e) =>
        {
            var shown = (bool)e.NewValue;
            ShowScene(shown);
            if (!shown) goalPicker.Commit();
            // A game area seen since the last visit (the overlay placed itself on it) gives the screen its aspect; a level reached since is drawn.
            if (!bound || !shown) return;
            goalPicker.Show();
            Refit();
            ShowPiece();
        };
        ApplyLanguage();
        Choose(HudPiece.Island);
    }

    /// <summary>The island's block (Tab stop 1).</summary>
    public HudBlock IslandBlock { get; }

    /// <summary>The Kapsül look's map line, over the part the island draws (Tab stop 2 while there is one).</summary>
    public HudBlock MapBlock { get; }

    /// <summary>The modifier panel's block (Tab stop 3).</summary>
    public HudBlock PanelBlock { get; }

    /// <summary>The level panel's block (Tab stop 4).</summary>
    public HudBlock LevelBlock { get; }

    /// <summary>The goal counter's block (Tab stop 5): over the part the level panel draws, or a piece of its own.</summary>
    public HudBlock GoalBlock { get; }

    /// <summary>The screen the blocks sit on; a drag's points are in its coordinates.</summary>
    public FrameworkElement Miniature => Stage;

    /// <summary>What the page shows and last handed to its pick.</summary>
    public HudSetup Setup => hud;

    /// <summary>The screen's scale: its width over the area's width in DIPs.</summary>
    public double FrameScale { get; private set; } = 1;

    /// <summary>The photo behind the pieces, kept only while the page is shown: the part inside the art's soft edge, over the whole screen.</summary>
    public void ShowScene(bool shown)
    {
        if (!shown || ArtNames.Photo(SceneTrial) is not { } name || Art.Passing(name, SceneWidth) is not { } photo)
        {
            Scene.Background = null;
            return;
        }
        var brush = new ImageBrush(photo) { Stretch = Stretch.UniformToFill, Viewbox = new Rect(0.056, 0.092, 0.88, 0.815) };
        brush.Freeze();
        Scene.Background = brush;
    }

    HudPiece PieceOf(HudBlock block) =>
        block == PanelBlock ? HudPiece.Panel : block == LevelBlock ? HudPiece.Level : block == GoalBlock ? HudPiece.Goal : HudPiece.Island;

    /// <summary>
    /// The page area the settings view has (design px: the shell's page row right of the rail, less a bar above it), which the screen's
    /// box grows with (<see cref="MiniatureFit"/>). A change that gives the screen another scale fits it again on the area last read;
    /// the page's own size never feeds back into it. An empty size (the view collapsed) is ignored. <paramref name="under"/> is the height
    /// under the tab strip, whatever stands in it.
    /// </summary>
    internal void SetPageArea(Size size, double under)
    {
        if (!(size.Width > 0 && size.Height > 0 && under > 0)) return;
        pageArea = size;
        screenRoom = under - PageTop - Under;
        if (bound && ScaleNow() != FrameScale) Fit();
    }

    /// <summary>The height the screen has (NaN until laid out).</summary>
    public double ScreenRoom => screenRoom;

    double ScaleNow() => MiniatureFit.Scale(pageArea.Width, pageArea.Height, room.Width, room.Height, screenRoom);

    /// <summary>
    /// Shows <paramref name="setup"/> (a value that is not a valid one takes its default) without a pick, on a screen with the aspect of
    /// <paramref name="area"/> (read again whenever the page shows). <paramref name="pick"/> hands every later change to the overlay, saves it
    /// and returns a save error or null.
    /// </summary>
    public void Bind(HudSetup setup, Func<(double Width, double Height)> area, Func<HudSetup, string?> pick)
    {
        this.area = area;
        this.pick = pick;
        hud = setup.Valid();
        bound = true;
        ShowError(null);
        Refit();
        ShowPiece();
    }

    /// <summary>The overlay's setup changed elsewhere (the info key): shown without a pick.</summary>
    public void Use(HudSetup setup)
    {
        hud = setup.Valid();
        if (!bound) return;
        Draw();
        ShowPiece();
    }

    /// <summary>A change made on another page (Tasarım's looks): shown here, handed to the pick; its save error is the answer.</summary>
    public string? Pick(Func<HudSetup, HudSetup> change)
    {
        Use(change(hud));
        return pick(hud);
    }

    // A change made on this page.
    void Set(HudSetup next) => ShowError(Pick(_ => next));

    /// <summary>The goal and the player's own level come from <paramref name="store"/>; the page follows it while it is shown.</summary>
    public void BindGoal(ProgressStore store)
    {
        ReleaseGoal();
        progress = store;
        store.Changed += FollowGoal;
        goalPicker.Bind(store);
        if (!bound) return;
        Draw();
        ShowPiece();
    }

    /// <summary>Stops following the store (the shell is being replaced).</summary>
    public void ReleaseGoal()
    {
        if (progress is not null) progress.Changed -= FollowGoal;
    }

    void FollowGoal()
    {
        if (!IsVisible) return;
        goalPicker.Show();
        Draw();
        DrawSample();
    }

    /// <summary>Re-texts the page and redraws the samples in the active language.</summary>
    public void ApplyLanguage()
    {
        AutomationProperties.SetName(IslandBlock, WindowText.LayoutIsland);
        AutomationProperties.SetName(MapBlock, WindowText.HudMapSide);
        AutomationProperties.SetName(PanelBlock, WindowText.LayoutPanel);
        AutomationProperties.SetName(LevelBlock, WindowText.LayoutLevel);
        AutomationProperties.SetName(GoalBlock, WindowText.LevelCounter);
        TextPiece();
        ShowError(error);
        if (!bound) return;
        pill.ApplyLanguage();
        (islandDrawn, panelDrawn, levelDrawn, goalDrawn) = (null, null, null, null);
        Draw();
        ShowPiece();
    }

    /// <summary>Shows a save error (raw reason, re-texted on a language change) under the screen, or hides it for null.</summary>
    internal void ShowError(string? reason)
    {
        error = reason;
        ErrorLine.Text = reason is null ? "" : WindowText.SaveFailed(reason);
        ErrorLine.ToolTip = ErrorLine.Text.Length == 0 ? null : ErrorLine.Text;
        ErrorLine.Visibility = reason is null ? Visibility.Collapsed : Visibility.Visible;
    }

    // Reads the game area again (a 16:9 1920 x 1080 stand-in for none) and fits the screen on it.
    void Refit()
    {
        var (width, height) = area();
        if (!(width > 0 && height > 0 && double.IsFinite(width) && double.IsFinite(height))) (width, height) = (1920, 1080);
        room = new Size(width, height);
        Fit();
    }

    // The screen takes the area's aspect in the box the page area gives (MiniatureFit; 620 x 428 in the normal window), and that one scale
    // sizes everything on it: the pieces are drawn as the overlay draws them on the area, the blocks at that scale move to their places, and
    // their drags and arrow keys measure against the screen.
    void Fit()
    {
        var s = ScaleNow();
        FrameScale = s;
        Screen.Width = room.Width * s;
        Screen.Height = room.Height * s;
        ScreenColumn.Width = Screen.Width;
        ScreenScroll.Width = ScreenColumn.Width + 40;   // the gutters: the page's column is as wide as the screen, with or without a scroll bar
        Draw();
        foreach (var block in new[] { IslandBlock, PanelBlock, LevelBlock, GoalBlock, MapBlock }) block.Fit(s, room.Width * s, room.Height * s);
        PlaceParts();
    }

    // The four pieces as the setup has them; each is drawn again only when something it shows changed.
    void Draw()
    {
        pill.Design = hud.Island.Design;
        if (!MapBlock.Dragging) pill.MapSide = hud.Island.MapSide;
        SizeIsland(pill);
        var says = (hud.Island.Says, hud.Island.Info);
        if (islandDrawn != says)
        {
            islandDrawn = says;
            pill.Show(HudSamples.Island(hud.Island), false);
        }
        DrawPanel();
        DrawLevel();
        DrawGoal();
        Stand(IslandBlock, hud.Island.Place, hud.Island.Opacity, hud.Island.When);
        Stand(PanelBlock, hud.Panel.Place, hud.Panel.Opacity, hud.Panel.When);
        Stand(LevelBlock, hud.Level.Place, hud.Level.Opacity, hud.Level.When);
        Stand(GoalBlock, hud.Goal.Place, hud.Goal.Opacity, hud.Goal.When);
        PlaceParts();
    }

    static void Stand(HudBlock block, HudPlace place, int opacity, HudWhen when)
    {
        if (!block.Dragging && block.Place != place) block.Place = place;
        block.Fade = when.IsOff ? Dimmed : opacity / 100.0;
    }

    // The island at its size and the cap that keeps it at most the overlay's width on the area, set together (SetSize redraws the pill
    // once) and only when one of them moved.
    void SizeIsland(IslandPill island)
    {
        var factor = hud.Island.Factor;
        var cap = IslandFit.Cap(room.Width, factor);
        if (island.Scale != factor || island.Cap != cap) island.SetSize(factor, cap);
    }

    // The panel's lines follow its anchors and its shape and fit the area, as the overlay's do.
    void DrawPanel()
    {
        var drawn = (hud.Panel.Place.Horizontal, hud.Panel.Place.Vertical, hud.Panel.Shape, hud.Panel.Names, room);
        if (panelDrawn == drawn) return;
        panelDrawn = drawn;
        panel.Show(PreviewData.PanelSample(), hud.Panel.Place.Horizontal, hud.Panel.Place.Vertical, hud.Panel.Shape, room, hud.Panel.Names);
    }

    // The level panel with the goal counter while it hangs on it: where a drag has it now, else where the setup does.
    void DrawLevel()
    {
        var side = goalOver ?? hud.Goal.Side;
        var hangs = side != HudSide.Free && (goalOver is not null || !hud.Goal.When.IsOff);
        var view = HudSamples.Level(progress?.State, true);
        if (!hangs) view = view with { Goal = null };
        var drawn = (view, hud.Level.Design, hud.Level.Size, hud.Level.Parts, hangs ? side : HudSide.Free, room);
        if (levelDrawn == drawn) return;
        levelDrawn = drawn;
        levelPanel.Show(view, hud.Level.Design, hud.Level.Factor, room, parts: hud.Level.Parts, goal: side);
    }

    void DrawGoal()
    {
        if (HudSamples.Level(progress?.State, true).Goal is not { } goal) return;
        var drawn = (goal, hud.Level.Design, hud.Goal.Size, room);
        if (goalDrawn == drawn) return;
        goalDrawn = drawn;
        goalPanel.Show(goal, hud.Level.Design, hud.Goal.Factor, room);
    }

    // The two parts that hang on a piece follow it: their covers are where the piece draws them.
    void PlaceParts()
    {
        if (!GoalBlock.Dragging) Hang(GoalBlock, hud.Goal.IsFree, LevelBlock.On(levelPanel.GoalBounds));
        if (!MapBlock.Dragging) Hang(MapBlock, false, IslandBlock.On(pill.MapBounds));

        static void Hang(HudBlock block, bool free, Rect at)
        {
            block.Visibility = free || !at.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
            block.Cover = free || at.IsEmpty ? null : at;
        }
    }

    // A dragged goal counter hangs on the side of the level panel it is held at; away from the panel, or with one of the two switched off, it
    // is free.
    Rect? DockGoal(Point at)
    {
        // Its size as a piece of its own: a counter that hangs has not been laid out as one yet.
        var half = goalPanel.Scale * FrameScale / 2;
        var (reachX, reachY) = (goalPanel.Natural.Width * half + DockReach, goalPanel.Natural.Height * half + DockReach);
        var side = hud.Goal.When.IsOff || hud.Level.When.IsOff ? HudSide.Free
            : HudDock.SideAt(at.X, at.Y, holds.X, holds.Y, holds.Width, holds.Height, reachX, reachY);
        if (side != goalOver)
        {
            goalOver = side;
            DrawLevel();
        }
        return side == HudSide.Free ? null : LevelBlock.On(levelPanel.GoalBounds);
    }

    void DropGoal(GoalSetup goal)
    {
        goalOver = null;
        Set(hud with { Goal = goal });
    }

    // The map line has no place of its own: it hangs on the side of the island it is nearest to.
    Rect? DockMap(Point at)
    {
        var side = HudDock.Nearest(at.X, at.Y, holds.X, holds.Y, holds.Width, holds.Height);
        if (pill.MapSide != side) pill.MapSide = side;
        return IslandBlock.On(pill.MapBounds);
    }

    void ShowGuides(bool vertical, bool horizontal)
    {
        GuideVertical.Visibility = vertical ? Visibility.Visible : Visibility.Collapsed;
        GuideHorizontal.Visibility = horizontal ? Visibility.Visible : Visibility.Collapsed;
    }

    // Every piece back to its defaults; the looks and the info row stay.
    void ResetPieces()
    {
        var failed = Pick(now => now.Reset());
        ShowError(failed);
    }

    // What a block over another piece's part draws itself.
    sealed class NoContent : FrameworkElement, IOverlayContent
    {
        public FrameworkElement Body => this;

        public event Action<Size>? ExtentChanged { add { } remove { } }
    }
}
