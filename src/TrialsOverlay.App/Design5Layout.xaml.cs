using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>Design 5, "Plaka" (stage 1): title plate, polaroid and info panel, the code centred below.</summary>
public partial class Design5Layout : UserControl, ILiveLayout
{
    static readonly Brush DarkInk = SpacedText.Hex("#0D0E12");
    static readonly Brush LabelInk = SpacedText.Hex("#73FFFFFF");

    readonly LastTrialStrip strip = new(CodeLook.Dark);
    readonly LastTrialBackBar backBar = new(CodeLook.Dark);

    public Design5Layout()
    {
        InitializeComponent();
        SceneGroup.Children.Add(strip.Root);
        // The last trial view's bar: top-left, left of the title plate.
        Canvas.SetLeft(backBar.Root, 24);
        Canvas.SetTop(backBar.Root, 20);
        TrialRoot.Children.Add(backBar.Root);
        PageHost.Child = LayoutArt.StagePage();
        PlateImage.Source = Art.Image(ArtNames.BlackveilMedium);
        HeroPlate.Source = Art.Image(ArtNames.BlackveilMedium);
        FrameImage.Source = Art.Image(ArtNames.PhotoFrame);
        ClipImage.Source = Art.Image(ArtNames.Clip);
        InfoPanel.Background = ArtBrush.Fill(ArtNames.ListBackgroundDouble, ArtWidths.Plate);
        SeedIcon.Source = Art.Image(ArtNames.Copy);
        RegionIcon.Source = Art.Image(ArtNames.ObjectivePing);
        TimeIcon.Source = Art.Image(ArtNames.ItemTimeExtender);
        Label(DifficultyLabel, WindowText.LabelDifficulty);
        Label(SeedLabel, WindowText.LabelSeed);
        Label(RegionLabel, WindowText.LabelRegion);
        Label(TimeLabel, WindowText.LabelTime);
    }

    public FrameworkElement View => this;

    public ICodeLayout Code => CodeArea;

    public bool ShowsTrial => TrialRoot.Visibility == Visibility.Visible;

    public bool ShowsScene => ScenePlate.Visibility == Visibility.Visible;

    public void ShowPage(bool shown) => PageHost.Visibility = shown ? Visibility.Visible : Visibility.Hidden;

    // The page is the shell's page art: where the own page is hidden the shell's own art shows across the live page.
    public FrameworkElement? CreateFullPage() => null;

    // Nothing of this design runs to the page's edge.
    public void ReachLeft(double width) { }

    public void ShowScene(string text, LastTrialLine? last, Button open)
    {
        TrialRoot.Visibility = Visibility.Collapsed;
        SceneLabel.Text = text;
        ScenePlate.Visibility = Visibility.Visible;
        strip.Show(last, open);
    }

    public void ShowNothing()
    {
        TrialRoot.Visibility = Visibility.Collapsed;
        ScenePlate.Visibility = Visibility.Collapsed;
        strip.Root.Visibility = Visibility.Collapsed;
    }

    public void ShowTrial(TrialCard card, string? logDifficulty, Button? back, FrameworkElement? refEntry)
    {
        ScenePlate.Visibility = Visibility.Collapsed;
        strip.Root.Visibility = Visibility.Collapsed;
        TrialRoot.Visibility = Visibility.Visible;
        backBar.Show(back);

        TrialTitle.Text = card.Title;
        MapName.Visibility = card.MapName is null ? Visibility.Collapsed : Visibility.Visible;
        if (card.MapName is { } map)
            SpacedText.Fill(MapName, map.ToUpperInvariant(), 14, (Brush)FindResource("Muted"), "MonoFont", FontWeights.Normal, 3);

        var photo = card.Photo is { } name ? Art.Image(name) : null;
        PhotoImage.Source = photo;
        Polaroid.Visibility = photo is null ? Visibility.Collapsed : Visibility.Visible;

        if (card.Difficulty is { } badge)
        {
            DifficultyBadge.Visibility = Visibility.Visible;
            DifficultyUnknown.Visibility = Visibility.Collapsed;
            DifficultyBadge.Background = SpacedText.Hex(badge.Color);
            DifficultyText.Text = badge.Label;
            var light = logDifficulty is "Hard" or "Insane";
            DifficultyText.Foreground = light ? Brushes.White : DarkInk;
            DifficultyIcon.Source = Art.Image(logDifficulty == "Insane" ? ArtNames.VariatorPsychosurgery : ArtNames.VariatorStandard);
        }
        else
        {
            DifficultyBadge.Visibility = Visibility.Collapsed;
            DifficultyUnknown.Visibility = Visibility.Visible;
            DifficultyUnknown.Text = WindowText.Unknown;
            DifficultyIcon.Source = Art.Image(ArtNames.VariatorStandard);
        }

        // Without a seed in the log the row is left out (no empty row, no dash).
        SeedRow.Visibility = card.Seed is null ? Visibility.Collapsed : Visibility.Visible;
        // A run that takes a REF number shows the entry (the seed as its button) in place of the seed text. Its seed row is taller
        // (the red line under the field takes two lines) at the cost of the row under it; the short label (the candidates' count)
        // steps aside while the field is open.
        RefHost.Child = refEntry;
        InfoRow0.Height = refEntry is null ? new GridLength(1, GridUnitType.Star) : new GridLength(70);
        InfoRow1.Height = new GridLength(refEntry is null ? 10 : 6);
        InfoRow2.Height = refEntry is null ? new GridLength(1, GridUnitType.Star) : new GridLength(44);
        RefHost.Visibility = refEntry is null ? Visibility.Collapsed : Visibility.Visible;
        SeedText.Visibility = refEntry is null ? Visibility.Visible : Visibility.Collapsed;
        SeedText.Text = card.Seed ?? "";
        SeedShort.Text = card.SeedShort ?? "";
        SeedShort.Visibility = card.SeedShort is null || RefEntry.IsOpenOn(refEntry) ? Visibility.Collapsed : Visibility.Visible;
        // A seed label is data and reads left to right; the piece candidates' count is language text (right to left in Arabic)
        // on its own line under ???, as a three-digit count in a long language is wider than the column.
        if (card.SeedShortIsText) SeedShort.SetResourceReference(FlowDirectionProperty, ShellView.TextFlowKey);
        else SeedShort.FlowDirection = FlowDirection.LeftToRight;
        SeedValueRow.Orientation = card.SeedShortIsText ? Orientation.Vertical : Orientation.Horizontal;
        SeedShort.Margin = card.SeedShortIsText ? new Thickness(0, 1, 0, 0) : new Thickness(7, 0, 0, 0);
        RegionText.Text = card.Region;
        PingText.Text = card.Ping is { } ping ? "· " + ping : "";
        PingText.Visibility = card.Ping is null ? Visibility.Collapsed : Visibility.Visible;
        TimeText.Text = card.TimeText ?? OverlayText.NoTime;
    }

    static void Label(StackPanel host, string text) =>
        SpacedText.Fill(host, text.ToUpper(Strings.Current.Culture), 10.5, LabelInk, "UiFont", FontWeights.SemiBold, 1.5);
}
