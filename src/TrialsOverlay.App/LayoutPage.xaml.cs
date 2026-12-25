using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The Düzen page: a miniature of the game screen (the aspect of the area the overlay last used, else the window's monitor) holding the
/// island (the current island design, <see cref="PreviewData.IslandSample"/>), the modifier panel (<see cref="PreviewData.PanelSample"/>)
/// and the rival panel (<see cref="PreviewData.RivalSample"/>, its own switch and size: <see cref="BindRivals"/>; off takes its block away),
/// each in a <see cref="HudBlock"/> drawn at the frame's scale where the overlay would put it. A drop or an arrow key saves both places
/// (one save each), and the panel's switch card shows and hides the panel
/// (its block dims while the panel is off). Beside the screen four <see cref="SegmentRow"/>s set the island's size and the panel's size, per
/// row and direction (<see cref="BindSizes"/>); the miniature follows a pick at once, as the overlay does (the island at its size under its
/// cap, the panel in its shape under the fit to the area). Varsayılana dön puts the places, the size and the shape back (not the switch). A
/// save error shows above it. No caption text. The miniature's size follows the page area the settings view hands over
/// (<see cref="SetPageArea"/>, <see cref="MiniatureFit"/>): 620 x 428 at most in the normal window, a box grown by the extra room in a larger one.
/// </summary>
public partial class LayoutPage : UserControl
{
    const double Dimmed = 0.5;

    readonly IslandPill pill = new();
    readonly ModifierPanel panel = new();
    readonly RivalPanel rivals = new();
    Func<HudPlace, string?> rivalPlacePick = _ => null;
    Func<bool, string?> rivalsPick = _ => null;
    Func<int, string?> rivalSizePick = _ => null;
    // What the rival miniature was last drawn from: its size and the room.
    (int Size, Size Room)? rivalDrawn;
    int rivalSize = HudSize.Default;
    Func<(double Width, double Height)> area = () => (1920, 1080);
    Func<HudPlace, HudPlace, string?> placesPick = (_, _) => null;
    Func<bool, string?> panelPick = _ => null;
    Func<int, string?> islandSizePick = _ => null;
    Func<PanelShape, string?> shapePick = _ => null;
    // What the panel's miniature was last drawn from: its anchors, its shape and the room (the area in DIPs).
    (HudAnchor Horizontal, HudAnchor Vertical, PanelShape Shape, Size Room)? panelDrawn;
    int islandSize = HudSize.Default;
    PanelShape shape = PanelShape.Default;
    Size room = new(1920, 1080);
    // The page area the settings view has, in design px (the design size until it is laid out).
    Size pageArea = new(ShellFrame.PageWidth, ShellFrame.PageHeight);
    string? error;
    bool bound;
    bool binding;

    public LayoutPage()
    {
        InitializeComponent();
        GuideVertical.Fill = GuideHorizontal.Fill = InkScale.Active.Red(0xD9);
        IslandBlock = new HudBlock(pill, HudPlace.IslandDefault);
        PanelBlock = new HudBlock(panel, HudPlace.PanelDefault);
        // Tab order: the island, then the panel (the dragged block rises above the other, which reorders the drawing only).
        KeyboardNavigation.SetTabIndex(IslandBlock, 0);
        KeyboardNavigation.SetTabIndex(PanelBlock, 1);
        RivalBlock = new HudBlock(rivals, HudPlace.RivalDefault);
        KeyboardNavigation.SetTabIndex(RivalBlock, 2);
        Stage.Children.Add(IslandBlock);
        Stage.Children.Add(PanelBlock);
        Stage.Children.Add(RivalBlock);
        RivalBlock.Moved += place => ShowError(rivalPlacePick(place));
        RivalBlock.Guides += ShowGuides;
        RivalSwitch.FlowDirection = FlowDirection.LeftToRight;
        RivalSwitchHost.Child = RivalSwitch;
        RivalSwitch.Checked += OnRivalSwitch;
        RivalSwitch.Unchecked += OnRivalSwitch;
        RivalSizeHost.Child = RivalSizeRow;
        RivalSizeRow.Picked += OnRivalSize;
        foreach (var block in new[] { IslandBlock, PanelBlock })
        {
            block.Moved += _ => SavePlaces();
            block.Guides += ShowGuides;
        }
        PanelBlock.Moved += _ => DrawPanel();
        PanelSwitch.FlowDirection = FlowDirection.LeftToRight;
        SwitchHost.Child = PanelSwitch;
        PanelSwitch.Checked += OnSwitch;
        PanelSwitch.Unchecked += OnSwitch;
        IslandSizeHost.Child = IslandSizeRow;
        PanelSizeHost.Child = PanelSizeRow;
        PerRowHost.Child = PerRowRow;
        FlowHost.Child = FlowRow;
        IslandSizeRow.Picked += OnIslandSize;
        PanelSizeRow.Picked += _ => OnShape();
        PerRowRow.Picked += _ => OnShape();
        FlowRow.Picked += _ => OnShape();
        Screen.SizeChanged += (_, e) => Screen.Clip = new RectangleGeometry(new Rect(e.NewSize), 6, 6);
        // A game area seen since the last visit (the overlay placed itself on it) gives the screen its aspect.
        IsVisibleChanged += (_, e) =>
        {
            if (bound && (bool)e.NewValue) Refit();
        };
        ApplyLanguage();
    }

    /// <summary>The island's block (Tab stop 1).</summary>
    public HudBlock IslandBlock { get; }

    /// <summary>The modifier panel's block (Tab stop 2).</summary>
    public HudBlock PanelBlock { get; }

    /// <summary>The rival panel's block (Tab stop 3).</summary>
    public HudBlock RivalBlock { get; }

    /// <summary>The rival panel's switch (on: it shows over the game in a Hunt).</summary>
    public ToggleSwitch RivalSwitch { get; } = new();

    /// <summary>The rival panel's size: one option per <see cref="AppSettings.Sizes"/> step.</summary>
    public SegmentRow RivalSizeRow { get; } = new(AppSettings.Sizes.Count);

    /// <summary>The screen the blocks sit on; a drag's points are in its coordinates.</summary>
    public FrameworkElement Miniature => Stage;

    /// <summary>The panel's switch (on: the panel shows over the game).</summary>
    public ToggleSwitch PanelSwitch { get; } = new();

    /// <summary>The island's size: one option per <see cref="AppSettings.Sizes"/> step.</summary>
    public SegmentRow IslandSizeRow { get; } = new(AppSettings.Sizes.Count);

    /// <summary>The panel's size: one option per <see cref="AppSettings.Sizes"/> step.</summary>
    public SegmentRow PanelSizeRow { get; } = new(AppSettings.Sizes.Count);

    /// <summary>Modifiers per line: 1 to <see cref="PanelGrid.PerRowMost"/>.</summary>
    public SegmentRow PerRowRow { get; } = new(PanelGrid.PerRowMost);

    /// <summary>The panel's direction: side by side (<see cref="PanelFlow.Rows"/>) or stacked (<see cref="PanelFlow.Columns"/>).</summary>
    public SegmentRow FlowRow { get; } = new(2);

    /// <summary>The screen's scale: its width over the area's width in DIPs.</summary>
    public double FrameScale { get; private set; } = 1;

    /// <summary>
    /// The page area the settings view has (design px: the shell's page row right of the rail, less a bar above it), which the screen's
    /// box grows with (<see cref="MiniatureFit"/>). A change that gives the screen another scale fits it again on the area last read;
    /// the page's own size never feeds back into it. An empty size (the view collapsed) is ignored.
    /// </summary>
    internal void SetPageArea(Size size)
    {
        if (!(size.Width > 0 && size.Height > 0)) return;
        pageArea = size;
        if (bound && MiniatureFit.Scale(size.Width, size.Height, room.Width, room.Height) != FrameScale) Fit();
    }

    /// <summary>
    /// Builds the page: both places (an invalid one takes its default), the panel's switch, the island's design and the area whose aspect the
    /// screen takes (read again whenever the page shows). <paramref name="placesPick"/> hands both places to the overlay and saves them,
    /// <paramref name="panelPick"/> the switch; each returns a save error or null. Binding calls neither.
    /// </summary>
    public void Bind(HudPlace island, HudPlace panelPlace, bool panelOn, IslandDesign design, Func<(double Width, double Height)> area,
        Func<HudPlace, HudPlace, string?> placesPick, Func<bool, string?> panelPick)
    {
        this.area = area;
        this.placesPick = placesPick;
        this.panelPick = panelPick;
        bound = true;
        ShowError(null);
        IslandBlock.Place = island.IsValid ? island : HudPlace.IslandDefault;
        PanelBlock.Place = panelPlace.IsValid ? panelPlace : HudPlace.PanelDefault;
        binding = true;
        PanelSwitch.IsChecked = panelOn;
        binding = false;
        PanelBlock.Opacity = panelOn ? 1 : Dimmed;
        pill.Design = design;
        Refit();
        DrawSamples();
    }

    /// <summary>
    /// Sets the four size rows: the island's size and the panel's shape (a size failing <see cref="AppSettings.IsSize"/> is 100 %, per row is
    /// clamped to 1-8, an unknown direction is side by side), without a pick. <paramref name="islandSizePick"/> and
    /// <paramref name="panelShapePick"/> apply and save a user's pick and return a save error or null. Works before or after <see cref="Bind"/>;
    /// once bound the miniature is drawn again.
    /// </summary>
    public void BindSizes(int islandSize, PanelShape panelShape, Func<int, string?> islandSizePick, Func<PanelShape, string?> panelShapePick)
    {
        this.islandSizePick = islandSizePick;
        shapePick = panelShapePick;
        this.islandSize = AppSettings.IsSize(islandSize) ? islandSize : HudSize.Default;
        shape = new PanelShape(AppSettings.IsSize(panelShape.Size) ? panelShape.Size : HudSize.Default,
            Math.Clamp(panelShape.PerRow, PanelGrid.PerRowLeast, PanelGrid.PerRowMost),
            Enum.IsDefined(panelShape.Flow) ? panelShape.Flow : PanelFlow.Rows);
        IslandSizeRow.Selected = IndexOfSize(this.islandSize);
        PanelSizeRow.Selected = IndexOfSize(shape.Size);
        PerRowRow.Selected = shape.PerRow - PanelGrid.PerRowLeast;
        FlowRow.Selected = (int)shape.Flow;
        if (!bound) return;
        Refit();
    }

    /// <summary>
    /// Sets the rival panel's block, switch and size row (an invalid place or size takes its default) without a pick; the three picks apply
    /// and save a user's change and return a save error or null. Works before or after <see cref="Bind"/>.
    /// </summary>
    public void BindRivals(HudPlace place, bool on, int size, Func<HudPlace, string?> placePick, Func<bool, string?> switchPick,
        Func<int, string?> sizePick)
    {
        rivalPlacePick = placePick;
        rivalsPick = switchPick;
        rivalSizePick = sizePick;
        rivalSize = AppSettings.IsSize(size) ? size : HudSize.Default;
        RivalBlock.Place = place.IsValid ? place : HudPlace.RivalDefault;
        binding = true;
        RivalSwitch.IsChecked = on;
        binding = false;
        RivalBlock.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        RivalSizeRow.Selected = IndexOfSize(rivalSize);
        if (bound) Refit();
    }

    static int IndexOfSize(int size)
    {
        for (var i = 0; i < AppSettings.Sizes.Count; i++)
            if (AppSettings.Sizes[i] == size) return i;
        return 0;
    }

    /// <summary>The island design pick: the island's miniature redraws in it at once.</summary>
    public void SetDesign(IslandDesign design) => pill.Design = design;

    /// <summary>Re-texts the page and redraws both samples in the active language.</summary>
    public void ApplyLanguage()
    {
        PanelLabel.Text = WindowText.LayoutPanel;
        AutomationProperties.SetName(PanelSwitch, WindowText.LayoutPanel);
        AutomationProperties.SetName(IslandBlock, WindowText.LayoutIsland);
        AutomationProperties.SetName(PanelBlock, WindowText.LayoutPanel);
        RivalLabel.Text = WindowText.LayoutRivals;
        AutomationProperties.SetName(RivalSwitch, WindowText.LayoutRivals);
        AutomationProperties.SetName(RivalBlock, WindowText.LayoutRivals);
        AutomationProperties.SetName(RivalSizeRow, WindowText.LayoutRivals);
        ResetButton.Content = WindowText.LayoutReset;
        AutomationProperties.SetName(ResetButton, WindowText.LayoutReset);
        Label(IslandSizeLabel, IslandSizeRow, WindowText.IslandSizeSetting);
        Label(PanelSizeLabel, PanelSizeRow, WindowText.PanelSizeSetting);
        Label(PerRowLabel, PerRowRow, WindowText.PanelPerRowSetting);
        Label(FlowLabel, FlowRow, WindowText.PanelFlowSetting);
        var culture = Strings.Current.Culture;
        var percents = AppSettings.Sizes.Select(size => HudSize.Text(size, culture)).ToList();
        IslandSizeRow.SetLabels(percents);
        PanelSizeRow.SetLabels(percents);
        RivalSizeRow.SetLabels(percents);
        PerRowRow.SetLabels(Enumerable.Range(PanelGrid.PerRowLeast, PanelGrid.PerRowMost - PanelGrid.PerRowLeast + 1)
            .Select(n => n.ToString(CultureInfo.InvariantCulture)).ToList());
        FlowRow.SetLabels(new[] { WindowText.PanelFlowRows, WindowText.PanelFlowColumns });
        ShowError(error);
        if (!bound) return;
        pill.ApplyLanguage();
        panelDrawn = null;
        rivalDrawn = null;
        DrawSamples();
    }

    // A row's label (letter-spaced, upper case) and the row's accessible name.
    static void Label(StackPanel label, SegmentRow row, string text)
    {
        SettingsView.SetLabel(label, text);
        AutomationProperties.SetName(row, text);
    }

    /// <summary>Shows a save error (raw reason, re-texted on a language change) above Varsayılana dön, or hides it for null.</summary>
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
    // sizes everything on it: the island is drawn at its size under the overlay's cap on the area, the panel in its shape fitted to the
    // area, both blocks at that scale move to their places, and their drags and arrow keys measure against the screen.
    void Fit()
    {
        var s = MiniatureFit.Scale(pageArea.Width, pageArea.Height, room.Width, room.Height);
        FrameScale = s;
        Screen.Width = room.Width * s;
        Screen.Height = room.Height * s;
        ShowIslandSize();
        IslandBlock.Fit(s, room.Width * s, room.Height * s);
        PanelBlock.Fit(s, room.Width * s, room.Height * s);
        DrawPanel();
        RivalBlock.Fit(s, room.Width * s, room.Height * s);
        DrawRivals();
    }

    // The island at its size and the cap that keeps it at most the overlay's width on the area, set together (SetSize redraws the pill
    // once) and only when one of them moved.
    void ShowIslandSize()
    {
        var factor = HudSize.Factor(islandSize);
        var cap = IslandFit.Cap(room.Width, factor);
        if (pill.Scale != factor || pill.Cap != cap) pill.SetSize(factor, cap);
    }

    // The island sample (no morph) and the panel sample hanging from the panel's anchors, in the active language.
    void DrawSamples()
    {
        pill.Show(PreviewData.IslandSample(), false);
        DrawPanel();
        DrawRivals();
    }

    // The panel's lines follow its anchors and its shape and fit the area, as the overlay's do: drawn again only when one of them changed.
    void DrawPanel()
    {
        var drawn = (Horizontal: PanelBlock.Place.Horizontal, Vertical: PanelBlock.Place.Vertical, Shape: shape, Room: room);
        if (panelDrawn == drawn) return;
        panelDrawn = drawn;
        panel.Show(PreviewData.PanelSample(), drawn.Horizontal, drawn.Vertical, shape, room);
    }

    // The rival sample at its size, fitted to the area as the overlay's is: drawn again only when one of them (or the language) changed.
    void DrawRivals()
    {
        var drawn = (Size: rivalSize, Room: room);
        if (rivalDrawn == drawn) return;
        rivalDrawn = drawn;
        rivals.Show(PreviewData.RivalSample(), rivalSize, room);
    }

    // The rival size pick: the miniature at once, then the save.
    void OnRivalSize(int index)
    {
        rivalSize = AppSettings.Sizes[index];
        DrawRivals();
        ShowError(rivalSizePick(rivalSize));
    }

    // Off takes the block away from the miniature; a toggle saves it.
    void OnRivalSwitch(object sender, RoutedEventArgs e)
    {
        var on = RivalSwitch.IsChecked == true;
        RivalBlock.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (binding) return;
        ShowError(rivalsPick(on));
    }

    // The island's size pick: the miniature at once, then the save.
    void OnIslandSize(int index)
    {
        islandSize = AppSettings.Sizes[index];
        ShowIslandSize();
        ShowError(islandSizePick(islandSize));
    }

    // A pick in any of the panel's three rows: the miniature in the new shape at once, then the save.
    void OnShape()
    {
        shape = new PanelShape(AppSettings.Sizes[PanelSizeRow.Selected], PerRowRow.Selected + PanelGrid.PerRowLeast, (PanelFlow)FlowRow.Selected);
        DrawPanel();
        ShowError(shapePick(shape));
    }

    void SavePlaces() => ShowError(placesPick(IslandBlock.Place, PanelBlock.Place));

    void ShowGuides(bool vertical, bool horizontal)
    {
        GuideVertical.Visibility = vertical ? Visibility.Visible : Visibility.Collapsed;
        GuideHorizontal.Visibility = horizontal ? Visibility.Visible : Visibility.Collapsed;
    }

    // The switch dims the panel's block at once (it stays draggable); a toggle (click, Space, the accessible toggle) saves it.
    void OnSwitch(object sender, RoutedEventArgs e)
    {
        var on = PanelSwitch.IsChecked == true;
        PanelBlock.Opacity = on ? 1 : Dimmed;
        if (binding) return;
        ShowError(panelPick(on));
    }

    // Varsayılana dön: all three places, the island's size, the panel's shape and the rival panel's size back to their defaults (the
    // switches stay). The rows show
    // the defaults (set without a pick), the miniature follows at once, and each value goes through its own pick, as a drop and a row pick
    // do (the overlay redraws, the settings save); the first save error shows on the row, none hides it.
    void OnReset(object sender, RoutedEventArgs e)
    {
        IslandBlock.Place = HudPlace.IslandDefault;
        PanelBlock.Place = HudPlace.PanelDefault;
        islandSize = HudSize.Default;
        shape = PanelShape.Default;
        IslandSizeRow.Selected = IndexOfSize(islandSize);
        PanelSizeRow.Selected = IndexOfSize(shape.Size);
        PerRowRow.Selected = shape.PerRow - PanelGrid.PerRowLeast;
        FlowRow.Selected = (int)shape.Flow;
        RivalBlock.Place = HudPlace.RivalDefault;
        rivalSize = HudSize.Default;
        RivalSizeRow.Selected = IndexOfSize(rivalSize);
        ShowIslandSize();
        DrawPanel();
        DrawRivals();
        var placesError = placesPick(IslandBlock.Place, PanelBlock.Place);
        var sizeError = islandSizePick(islandSize);
        var shapeError = shapePick(shape);
        var rivalPlaceError = rivalPlacePick(RivalBlock.Place);
        var rivalSizeError = rivalSizePick(rivalSize);
        ShowError(placesError ?? sizeError ?? shapeError ?? rivalPlaceError ?? rivalSizeError);
    }
}
