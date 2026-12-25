using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Design 7, "Dosya" (case file): a paper sheet on a dark grainy page. Header row, polaroid with tape, the trial
/// name and four dotted-leader rows, then the code area (<see cref="CodeLayout7"/>) in paper look. The scene text
/// is a small paper card. While the code area asks for it (the Win the Truth entry), the header is compact: a smaller
/// photo, the name and the fields in two columns beside it, and the code area moved up (truth-entry-d7).
/// </summary>
public partial class Design7Layout : UserControl, ILiveLayout
{
    static readonly Brush PaperColor = SpacedText.Hex("#D9D6CF");

    // The scene card's text box, alone and with the last trial's strip under it.
    const double SceneTextHeight = 220;
    const double SceneTextHeightOverStrip = 150;

    readonly LastTrialStrip strip;
    readonly LastTrialBackBar backBar;
    string? mapName;
    bool compact;

    public Design7Layout()
    {
        InitializeComponent();
        var paperButton = (Style)CodeArea.Resources["PaperButton"];
        strip = new LastTrialStrip(CodeLook.Paper, paperButton);
        backBar = new LastTrialBackBar(CodeLook.Paper, paperButton);
        SceneColumn.Children.Add(strip.Root);
        // The last trial view's bar: the sheet's top-left corner, before the file title.
        backBar.Root.Margin = new Thickness(0, -8, 26, -3);
        HeaderLeft.Children.Insert(0, backBar.Root);
        PageHost.Child = BuildPage();
        FillPaper(PaperBack);
        FillPaper(SceneBack);
        FrameImage.Source = Art.Image(ArtNames.PhotoFrame);
        ClipImage.Source = Art.Image(ArtNames.Clip);
        TapeImage.Source = Art.Image(ArtNames.ScratchesTape);
        SpacedText.Fill(FileTitle, WindowText.FileHeader, 16, PaperInk.Ink, "TitleFont", FontWeights.Normal, 5.4);
        Label(DifficultyLabel, WindowText.LabelDifficulty);
        Label(SeedLabel, WindowText.LabelSeed);
        Label(RegionLabel, WindowText.LabelRegion);
        Label(TimeLabel, WindowText.LabelTime);
        CodeArea.WantsCompactHeaderChanged += (_, _) => SetCompactHeader(CodeArea.WantsCompactHeader);
    }

    public FrameworkElement View => this;

    public ICodeLayout Code => CodeArea;

    public bool ShowsTrial => TrialRoot.Visibility == Visibility.Visible;

    public bool ShowsScene => SceneCard.Visibility == Visibility.Visible;

    public void ShowPage(bool shown) => PageHost.Visibility = shown ? Visibility.Visible : Visibility.Hidden;

    // The desk again, for the live view to draw over the whole live page where the own page is hidden (FullDesk); without the
    // grain art the page is the shell's page art, which shows there already.
    public FrameworkElement? CreateFullPage() => FullDesk();

    // Nothing of this design runs to the page's edge (the desk is the full page).
    public void ReachLeft(double width) { }

    public void ShowScene(string text, LastTrialLine? last, Button open)
    {
        TrialRoot.Visibility = Visibility.Collapsed;
        SceneLabel.Text = text;
        SceneTextBox.Height = last is null ? SceneTextHeight : SceneTextHeightOverStrip;
        SceneCard.Height = last is null ? SceneTextHeight : SceneTextHeightOverStrip + LastTrialStrip.PaperHeight;
        strip.Show(last, open);
        SceneCard.Visibility = Visibility.Visible;
    }

    public void ShowNothing()
    {
        TrialRoot.Visibility = Visibility.Collapsed;
        SceneCard.Visibility = Visibility.Collapsed;
    }

    public void ShowTrial(TrialCard card, string? logDifficulty, Button? back, FrameworkElement? refEntry)
    {
        SceneCard.Visibility = Visibility.Collapsed;
        TrialRoot.Visibility = Visibility.Visible;
        backBar.Show(back);

        // Without a seed in the log the header has no SEED No. (hidden, so the ruled line stays where it is) and the
        // seed row is left out (no empty row, no dash).
        // The piece candidates' count is no seed number: the header then reads SEED No. ??? (card.Seed).
        SeedNo.Text = card.Seed is { } fileSeed
            ? WindowText.FileSeedNo(SeedNumber.ShortLabel(fileSeed)?.TrimStart('#') ?? fileSeed)
            : "";
        SeedNo.Visibility = card.Seed is null ? Visibility.Hidden : Visibility.Visible;
        SeedRow.Visibility = card.Seed is null ? Visibility.Collapsed : Visibility.Visible;
        TrialTitle.Text = card.Title;
        MapName.Visibility = card.MapName is null ? Visibility.Collapsed : Visibility.Visible;
        mapName = card.MapName;
        FillMapName();

        var photo = card.Photo is { } name ? Art.Image(name) : null;
        PhotoImage.Source = photo;
        Polaroid.Visibility = photo is null ? Visibility.Collapsed : Visibility.Visible;

        if (card.Difficulty is { } badge)
        {
            DifficultyMark.Background = Highlighter(badge.Color);
            DifficultyText.Text = badge.Label;
        }
        else
        {
            DifficultyMark.Background = null;
            DifficultyText.Text = WindowText.Unknown;
        }

        // A run that takes a REF number shows the entry (the seed as its button) in place of the seed text; the short form stays.
        RefHost.Child = refEntry;
        RefHost.Visibility = refEntry is null ? Visibility.Collapsed : Visibility.Visible;
        SeedText.Text = refEntry is null ? card.Seed ?? "" : "";
        // The short form steps aside while the REF field is open (its red line takes the leader's room).
        SeedShort.Text = card.SeedShort is { } shortForm && !RefEntry.IsOpenOn(refEntry) ? " (" + shortForm + ")" : "";
        // The ping is data and reads left to right; in right-to-left text the dot stays with the region, outside the ping.
        // Read here, not watched: correct only because LiveView.ApplyLanguage re-creates the layout on a language switch.
        var dotWithRegion = card.Ping is not null && Strings.Current.RightToLeft;
        RegionText.Text = dotWithRegion ? card.Region + " · " : card.Region;
        PingText.Text = card.Ping is { } ping ? (dotWithRegion ? ping : " · " + ping) : "";
        TimeText.Text = card.TimeText ?? OverlayText.NoTime;
    }

    /// <summary>
    /// The compact header (truth-entry-d7) or the full one: the photo 190 x 120 instead of 300 x 190 (no tape), the name
    /// at 32 px beside it, the four fields in two columns, and the code area from paper y 210 instead of 310.
    /// </summary>
    public void SetCompactHeader(bool on)
    {
        if (on == compact) return;
        compact = on;
        Canvas.SetTop(Polaroid, on ? 78 : 96);
        Polaroid.Width = on ? 190 : 300;
        Polaroid.Height = on ? 120 : 190;
        Polaroid.RenderTransform = new RotateTransform(on ? 2 : 2.2);
        Polaroid.Effect = (Effect)Resources[on ? "SmallPhotoShadow" : "PhotoShadow"];
        ClipImage.Width = on ? 16 : 22;
        ClipImage.Height = on ? 32 : 44;
        ClipImage.Margin = on ? new Thickness(22, -14, 0, 0) : new Thickness(30, -18, 0, 0);
        TapeImage.Visibility = on ? Visibility.Collapsed : Visibility.Visible;

        Canvas.SetLeft(Info, on ? 262 : 396);
        Canvas.SetTop(Info, on ? 68 : 88);
        Info.Width = on ? 624 : 490;
        TitleFit.MaxWidth = Info.Width;
        TitleFit.Height = on ? 36 : 40;
        TrialTitle.FontSize = on ? 32 : 38;
        TrialTitle.LineHeight = on ? 36 : 40;
        MapName.Margin = new Thickness(0, on ? 2 : 6, 0, 0);
        FillMapName();
        // Compact: the grid's 6 px and each column's own 8 px (the full header's field margin) in the mockup.
        Fields.Margin = new Thickness(0, on ? 14 : 8, 0, 0);
        var rows = new[] { DifficultyRow, SeedRow, RegionRow, TimeRow };
        for (var i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            row.Height = on ? 30 : 34;
            row.ColumnDefinitions[0].MinWidth = on ? 66 : 92;
            // Compact: difficulty and seed on the left, region and time on the right.
            Grid.SetRow(row, on ? i % 2 : i);
            Grid.SetColumn(row, on ? 2 * (i / 2) : 0);
            Grid.SetColumnSpan(row, on ? 1 : 3);
        }
        foreach (var value in new[] { DifficultyText, SeedValue, RegionValue, TimeText }) value.FontSize = on ? 16 : 17;

        Canvas.SetTop(CodeArea, on ? 210 : 310);
    }

    void FillMapName()
    {
        if (mapName is { } map)
            SpacedText.Fill(MapName, map.ToUpperInvariant(), compact ? 14 : 15, PaperInk.Soft, "MonoFont", FontWeights.Bold, 3.6);
    }

    // The difficulty colour as a highlighter stroke: a band over the middle of the line, dark ink text on top.
    static Brush Highlighter(string color)
    {
        var solid = ((SolidColorBrush)SpacedText.Hex(color)).Color;
        var band = Color.FromArgb(0xCC, solid.R, solid.G, solid.B);
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        brush.GradientStops.Add(new GradientStop(Colors.Transparent, 0.18));
        brush.GradientStops.Add(new GradientStop(band, 0.18));
        brush.GradientStops.Add(new GradientStop(band, 0.86));
        brush.GradientStops.Add(new GradientStop(Colors.Transparent, 0.86));
        brush.Freeze();
        return brush;
    }

    // The sheet: the paper art stretched over its box (the shadow follows the art's own edge), a plain paper
    // colour when the art is missing.
    static void FillPaper(Border host)
    {
        if (Art.Image(ArtNames.NewspaperPaper) is { } art) host.Child = new Image { Source = art, Stretch = Stretch.Fill };
        else host.Background = PaperColor;
    }

    // Dark grainy desk with a vignette; without the grain art the stage 1 page.
    static FrameworkElement BuildPage() => Desk() ?? LayoutArt.StagePage();

    // The dark grainy desk with a vignette, the grain covering its box (the layout's own 1120 x 684 page); null without the grain art.
    static FrameworkElement? Desk() =>
        Art.Image(ArtNames.Grain) is { } grain ? DeskPage(new Image { Source = grain, Stretch = Stretch.UniformToFill }) : null;

    // The desk over a whole live page (the live feedback of 2026-12-24, ruling L21): blown up to cover a maximized page about twice
    // as wide as the layout, the grain would be drawn about 1.8 times larger than on the layout's own page. So it keeps that size
    // (the grain covering 1120 x 684: 1216 x 684 for the 1920 x 1080 art) and that place (centred on the layout, at the live page's
    // top, where the layout sits) and is tiled outward mirror-wise (no hard seam between tiles); the shade and the vignette span the
    // whole page. A grain with no pixel size to tile by is the own page's covering desk (Desk), so the two stay one picture; null
    // without the grain art.
    static FrameworkElement? FullDesk()
    {
        if (Art.Image(ArtNames.Grain) is not BitmapSource grain || grain.PixelWidth <= 0 || grain.PixelHeight <= 0) return Desk();
        var cover = Math.Max(ShellFrame.PageWidth / grain.PixelWidth, ShellFrame.PageHeight / grain.PixelHeight);
        var tile = new Size(grain.PixelWidth * cover, grain.PixelHeight * cover);
        var fill = new Rectangle();
        var page = DeskPage(fill);
        page.SizeChanged += (_, e) =>
        {
            var brush = new ImageBrush(grain)
            {
                TileMode = TileMode.FlipXY,
                Stretch = Stretch.Fill,
                ViewportUnits = BrushMappingMode.Absolute,
                Viewport = new Rect((e.NewSize.Width - tile.Width) / 2, (ShellFrame.PageHeight - tile.Height) / 2, tile.Width, tile.Height),
            };
            brush.Freeze();
            fill.Fill = brush;
        };
        return page;
    }

    // The desk's layers over <grain>: the page colour under it, a 72 % black shade and the vignette over it, clipped to the box.
    static Grid DeskPage(UIElement grain)
    {
        var vignette = new RadialGradientBrush { Center = new Point(0.5, 0.45), GradientOrigin = new Point(0.5, 0.45), RadiusX = 0.75, RadiusY = 0.75 };
        vignette.GradientStops.Add(new GradientStop(Colors.Transparent, 0.35));
        vignette.GradientStops.Add(new GradientStop(Color.FromArgb(0xC0, 0, 0, 0), 1));
        vignette.Freeze();
        var page = new Grid { Background = SpacedText.Hex("#0D0E12"), ClipToBounds = true, IsHitTestVisible = false };
        page.Children.Add(grain);
        page.Children.Add(new Rectangle { Fill = SpacedText.Hex("#B8000000") });
        page.Children.Add(new Rectangle { Fill = vignette });
        return page;
    }

    static void Label(StackPanel host, string text) =>
        SpacedText.Fill(host, text.ToUpper(Strings.Current.Culture), 14, PaperInk.Ink, "MonoFont", FontWeights.Bold, 1.7);
}
