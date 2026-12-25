using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The Modern theme's Canlı durum (spec 2026-12-23, section 7), for every design: a photo hero (the trial's photo cropped to fill it, a
/// shade, the live pill, the name and the map), four glass tiles (Zorluk, Bölge, Süre, Seed) and the code area (<see cref="ModernCodeLayout"/>);
/// a scene is a glass card with the scene text, the last trial's strip under it. It has no page of its own (Ruling): the shell's ambient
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
    (bool Value, bool Text)? shortLook;
    MatchSummary? summaryShown;

    public ModernLayout()
    {
        InitializeComponent();
        strip = new LastTrialStrip(CodeLook.Glass, (Style)CodeArea.Resources["GlassPrimary"]);
        backBar = new LastTrialBackBar(CodeLook.Glass, (Style)CodeArea.Resources["GlassSecondary"]);
        HeroShade.Background = Shade;
        // Half its height, whatever the font makes that height, never more: WPF scales a larger radius per axis and draws an oval.
        LivePill.SizeChanged += (_, e) => LivePill.CornerRadius = new CornerRadius(e.NewSize.Height / 2);
        // The strip takes the tiles' place under the scene card, across the column; the back bar sits at the hero's top left.
        StripHost.Child = strip.Root;
        BackHost.Child = backBar.Root;
        DifficultyLabel.Text = WindowText.LabelDifficulty;
        RegionLabel.Text = WindowText.LabelRegion;
        TimeLabel.Text = WindowText.LabelTime;
        SeedLabel.Text = WindowText.LabelSeed;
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

    public ICodeLayout Code => CodeArea;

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

    public void ShowTrial(TrialCard card, string? logDifficulty, Button? back, FrameworkElement? refEntry)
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

        ShowSeed(card, refEntry);
    }

    // The seed tile (Ruling, spec: the value is the short seed): a real short label is the value and SeedText (the whole seed) steps aside;
    // otherwise SeedText, or the REF entry in its place, is the value and the short label (the candidates' count, seed yok, a compact
    // label) follows it small, language text flowing as the language does, and steps aside while the REF field is open. No seed at all (a
    // trial without a code): an unknown mark. While the REF field is open the label steps aside too, so the field and its two-line red
    // line fit the 68 high tile (Ruling).
    void ShowSeed(TrialCard card, FrameworkElement? refEntry)
    {
        var open = RefEntry.IsOpenOn(refEntry);
        RefHost.Child = refEntry;
        RefHost.Visibility = refEntry is null ? Visibility.Collapsed : Visibility.Visible;
        SeedLabel.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        var shortIsValue = card.SeedShort is not null && !card.SeedShortIsText && refEntry is null;
        SeedText.Text = card.Seed ?? WindowText.Unknown;
        SeedText.Visibility = shortIsValue || refEntry is not null ? Visibility.Collapsed : Visibility.Visible;
        SeedShort.Text = card.SeedShort ?? "";
        SeedShort.Visibility = card.SeedShort is null || open ? Visibility.Collapsed : Visibility.Visible;
        StyleShort(shortIsValue, card.SeedShortIsText);
    }

    // The short label as the value (17 Bold in the text colour) or after it (11 in the label colour, 6 after it, 2 above its bottom);
    // language text (the candidates' count, seed yok) flows as the language does, a seed label left to right.
    void StyleShort(bool value, bool text)
    {
        if (shortLook == (value, text)) return;
        shortLook = (value, text);
        SeedShort.FontSize = value ? 17 : 11;
        SeedShort.FontWeight = value ? FontWeights.Bold : FontWeights.Medium;
        SeedShort.Foreground = (Brush)FindResource(value ? "Text" : "Dim");
        SeedShort.Margin = value ? new Thickness(0) : new Thickness(6, 0, 0, 2);
        if (text) SeedShort.SetResourceReference(FlowDirectionProperty, ShellView.TextFlowKey);
        else SeedShort.FlowDirection = FlowDirection.LeftToRight;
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
