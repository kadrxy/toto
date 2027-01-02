using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The Modern theme's Canlı durum (spec 2026-12-23, section 7), for every design: a photo hero (the trial's photo cropped to fill it, a
/// shade, the live pill, the name and the map), its glass tiles and the trial's own area under them;
/// a scene is a glass card with the scene text and the online line (<see cref="ShowOnline"/>), the last trial's strip under it. It has no page of its own (Ruling): the shell's ambient
/// light, or the plain window background, is the page at every window size, so nothing stands in for it (<see cref="ShowPage"/>,
/// <see cref="CreateFullPage"/> and <see cref="ReachLeft"/> do nothing). Colours come from the theme's keys. <see cref="ShowTrial"/> runs
/// every second: the photo's brush, the map's letters, the meter and the bars change only when what they show changes.
/// </summary>
public partial class ModernLayout : UserControl, ILiveLayout
{
    static readonly Brush UnlitSegment = SpacedText.Hex("#29FFFFFF");
    static readonly Brush LitBar = SpacedText.Hex("#EBFFFFFF");
    static readonly Brush UnlitBar = SpacedText.Hex("#2EFFFFFF");

    // The hero's shade: #BF000000 at the bottom to clear at 60 % of its height.
    static readonly Brush Shade = ShadeBrush();

    readonly LastTrialStrip strip;
    readonly LastTrialBackBar backBar;
    readonly Border[] segments = new Border[LiveTiles.Segments];
    readonly Rectangle[] bars = new Rectangle[LiveTiles.Segments];
    bool photoSet;
    string? photo;
    string? map;
    (int Level, string? Colour)? meter;
    int? barsShown;
    IReadOnlyList<string?> plusShown = [];
    OnlineCounts? onlineShown;
    MatchSummary? summaryShown;

    public ModernLayout()
    {
        InitializeComponent();
        strip = new LastTrialStrip(LiveLook.Glass, (Style)Resources["GlassPrimary"]);
        backBar = new LastTrialBackBar(LiveLook.Glass, (Style)Resources["GlassSecondary"]);
        HeroShade.Background = Shade;
        // Half its height, whatever the font makes that height, never more: WPF scales a larger radius per axis and draws an oval.
        LivePill.SizeChanged += (_, e) => LivePill.CornerRadius = new CornerRadius(e.NewSize.Height / 2);
        // The strip takes the tiles' place under the scene card, across the column; the back bar sits at the hero's top left.
        StripHost.Child = strip.Root;
        BackHost.Child = backBar.Root;
        DifficultyLabel.Text = WindowText.LabelDifficulty;
        RegionLabel.Text = WindowText.LabelRegion;
        TimeLabel.Text = WindowText.LabelTime;
        for (var i = 0; i < segments.Length; i++)
        {
            segments[i] = new Border
            {
                Width = 16, Height = 4, CornerRadius = new CornerRadius(2), Background = UnlitSegment,
                Margin = new Thickness(0, 0, i < segments.Length - 1 ? 3 : 0, 0),
            };
            DifficultyMeter.Children.Add(segments[i]);
        }
        // Bar i of the signal on the 24 grid: at x 3 + 5 i and y 16 - 4 i, 3.4 wide and 5 + 4 i high, radius 1.
        for (var i = 0; i < bars.Length; i++)
        {
            bars[i] = new Rectangle { Width = 3.4, Height = 5 + 4 * i, RadiusX = 1, RadiusY = 1, Fill = UnlitBar };
            Canvas.SetLeft(bars[i], 3 + 5 * i);
            Canvas.SetTop(bars[i], 16 - 4 * i);
            RegionIcon.Children.Add(bars[i]);
        }
    }

    public FrameworkElement View => this;

    public LiveLook Look => LiveLook.Glass;

    public Decorator NoteHost => NoteArea;

    public bool ShowsTrial => TrialRoot.Visibility == Visibility.Visible;

    public bool ShowsScene => SceneRoot.Visibility == Visibility.Visible;

    /// <summary>True while the trial view shows the live pill: the run being played now, never a past trial opened from the strip.</summary>
    public bool LiveShown => ShowsTrial && LivePill.Visibility == Visibility.Visible;

    /// <summary>How many segments of the difficulty meter are lit (<see cref="LiveTiles.Level"/>; none without a difficulty).</summary>
    public int LitSegments { get; private set; }

    /// <summary>How many signal bars are lit (<see cref="LiveTiles.Bars"/>; none without a ping).</summary>
    public int LitBars { get; private set; }

    // Nothing of a page here: the ambient light (or the plain window background) is the page.
    public void ShowPage(bool shown) { }

    public FrameworkElement? CreateFullPage() => null;

    public void ReachLeft(double width) { }

    public void ShowScene(string text, LastTrialLine? last, Button open)
    {
        TrialRoot.Visibility = Visibility.Collapsed;
        SceneLabel.Text = text;
        SceneRoot.Visibility = Visibility.Visible;
        strip.Show(last, open);
    }

    public void ShowNothing()
    {
        TrialRoot.Visibility = Visibility.Collapsed;
        SceneRoot.Visibility = Visibility.Collapsed;
        strip.Root.Visibility = Visibility.Collapsed;
    }

    /// <summary>The match summary under the strip; null lets the card go. The same summary again builds nothing.</summary>
    public void ShowSummary(MatchSummary? summary)
    {
        if (ReferenceEquals(summary, summaryShown)) return;
        summaryShown = summary;
        MatchSummaryCard? card = null;
        if (summary is not null)
        {
            card = new MatchSummaryCard();
            card.Show(summary);
        }
        SummaryHost.Child = card;
    }

    /// <summary>The online line under the scene text: each known count with its icon and words; null hides the line. The same counts
    /// again build nothing.</summary>
    public void ShowOnline(OnlineCounts? counts)
    {
        if (Equals(counts, onlineShown)) return;
        onlineShown = counts;
        OnlineRow.Children.Clear();
        if (counts?.Game is { } game)
        {
            var figure = new Path
            {
                Data = LiveGlyphs.Players, StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
            };
            figure.SetResourceReference(Shape.StrokeProperty, "Muted");
            var grid = new Canvas { Width = 24, Height = 24, FlowDirection = FlowDirection.LeftToRight };
            grid.Children.Add(figure);
            AddCount("game", new Viewbox { Width = 18, Height = 18, Child = grid }, game, WindowText.OnlineGame);
        }
        if (counts?.App is { } app)
            AddCount("app", new Image { Source = AppLogo.Mark, Width = 18, Height = 18, FlowDirection = FlowDirection.LeftToRight }, app, WindowText.OnlineApp);
        OnlineRow.Visibility = OnlineRow.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The players with the TOTO+ badge, the player first (null: the name is not known, the badge stands alone); null or none
    /// hides the row. The same names again build nothing.</summary>
    public void ShowPlus(IReadOnlyList<string?>? names)
    {
        names ??= [];
        if (names.SequenceEqual(plusShown)) return;
        plusShown = names;
        PlusRow.Children.Clear();
        foreach (var name in names)
        {
            var person = PlusBadge.Person(name, 15);
            person.Margin = new Thickness(12, 4, 12, 0);
            AutomationProperties.SetAutomationId(person, "plus-person");
            PlusRow.Children.Add(person);
        }
        PlusRow.Visibility = names.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // One count: the icon, the number and its words, read as one text.
    void AddCount(string key, FrameworkElement icon, int count, string words)
    {
        var number = new TextBlock { Text = OnlineCounts.Text(count, Strings.Current.Culture), FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 0, 6, 0) };
        number.SetResourceReference(TextBlock.ForegroundProperty, "Text");
        var label = new TextBlock { Text = words };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        var part = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(OnlineRow.Children.Count > 0 ? 32 : 0, 0, 0, 0) };
        icon.VerticalAlignment = VerticalAlignment.Center;
        part.Children.Add(icon);
        foreach (var text in new[] { number, label })
        {
            text.FontSize = 15;
            text.VerticalAlignment = VerticalAlignment.Center;
            text.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
            part.Children.Add(text);
        }
        AutomationProperties.SetAutomationId(number, "online-" + key);
        AutomationProperties.SetName(number, number.Text + " " + words);
        OnlineRow.Children.Add(part);
    }

    public void ShowTrial(TrialCard card, string? logDifficulty, Button? back)
    {
        SceneRoot.Visibility = Visibility.Collapsed;
        strip.Root.Visibility = Visibility.Collapsed;
        TrialRoot.Visibility = Visibility.Visible;
        backBar.Show(back);
        LivePill.Visibility = back is null ? Visibility.Visible : Visibility.Collapsed;

        ShowPhoto(card.Photo);
        if (TrialTitle.Text != card.Title)
        {
            TrialTitle.Text = card.Title;
            TrialTitle.ToolTip = card.Title;
        }
        ShowMap(card.MapName);

        // Zorluk: the game's icon (psychosurgery for Insane), the level's name and the meter in the badge's colour.
        DifficultyIcon.Source = Art.Image(logDifficulty == "Insane" ? ArtNames.VariatorPsychosurgery : ArtNames.VariatorStandard);
        DifficultyText.Text = card.Difficulty?.Title ?? WindowText.Unknown;
        ShowMeter(LiveTiles.Level(logDifficulty), card.Difficulty?.Color);

        // Bölge: the bars lit by the ping, the region (cut with an ellipsis, whole in its tooltip: Ruling) and the ping.
        ShowBars(LiveTiles.Bars(card.PingMs));
        if (RegionText.Text != card.Region)
        {
            RegionText.Text = card.Region;
            RegionText.ToolTip = card.Region;
        }
        PingText.Text = card.Ping ?? "";
        PingText.Visibility = card.Ping is null ? Visibility.Collapsed : Visibility.Visible;

        TimeText.Text = card.TimeText ?? OverlayText.NoTime;

    }

    // The trial's photo cropped 8 % off each side (the photos' black side bars), filling the hero, centred; without one (or one that does
    // not decode) the theme's Glass.
    void ShowPhoto(string? name)
    {
        if (photoSet && name == photo) return;
        photoSet = true;
        photo = name;
        Hero.Background = name is not null && Art.Image(name) is { } image ? PhotoBrush(image) : (Brush)FindResource("Glass");
    }

    static Brush PhotoBrush(ImageSource image)
    {
        var brush = new ImageBrush(image)
        {
            Viewbox = new Rect(0.08, 0, 0.84, 1),
            ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
            Stretch = Stretch.UniformToFill,
            AlignmentX = AlignmentX.Center,
            AlignmentY = AlignmentY.Center,
        };
        brush.Freeze();
        return brush;
    }

    // The map in 12 px letter-spaced capitals in the soft text colour.
    void ShowMap(string? name)
    {
        MapName.Visibility = name is null ? Visibility.Collapsed : Visibility.Visible;
        if (name is null || name == map) return;
        map = name;
        SpacedText.Fill(MapName, name.ToUpperInvariant(), 12, (Brush)FindResource("Muted"), "UiFont", FontWeights.Medium, 1.2);
    }

    // The first <level> segments in the badge's <colour>, the rest unlit; none lit without a badge.
    void ShowMeter(int level, string? colour)
    {
        if (colour is null) level = 0;
        if (meter == (level, colour)) return;
        meter = (level, colour);
        var lit = colour is null ? UnlitSegment : SpacedText.Hex(colour);
        for (var i = 0; i < segments.Length; i++) segments[i].Background = i < level ? lit : UnlitSegment;
        LitSegments = level;
    }

    void ShowBars(int lit)
    {
        if (barsShown == lit) return;
        barsShown = lit;
        for (var i = 0; i < bars.Length; i++) bars[i].Fill = i < lit ? LitBar : UnlitBar;
        LitBars = lit;
    }

    static Brush ShadeBrush()
    {
        var shade = new LinearGradientBrush { StartPoint = new Point(0, 1), EndPoint = new Point(0, 0) };
        shade.GradientStops.Add(new GradientStop(Color.FromArgb(0xBF, 0, 0, 0), 0));
        shade.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0, 0, 0), 0.6));
        shade.Freeze();
        return shade;
    }
}
