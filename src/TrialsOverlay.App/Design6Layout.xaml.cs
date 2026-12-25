using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>Design 6, "Afiş": a poster strip with the trial on the left, the code large on the page at its right.</summary>
public partial class Design6Layout : UserControl, ILiveLayout
{
    static readonly Brush DarkInk = SpacedText.Hex("#0D0E12");
    static readonly Brush LabelInk = SpacedText.Hex("#73FFFFFF");
    static readonly Brush StickerInk = SpacedText.Hex("#1E1F23");
    static readonly Brush StickerPlain = SpacedText.Hex("#B3FFFFFF");

    // The strip's content top, without and with the last trial view's bar above it.
    const double ContentTop = 30;
    const double ContentTopUnderBar = 78;

    readonly LastTrialStrip strip = new(CodeLook.Dark);
    readonly LastTrialBackBar backBar = new(CodeLook.Dark);

    public Design6Layout()
    {
        InitializeComponent();
        SceneGroup.Children.Add(strip.Root);
        // The last trial view's bar: the page's top-left, on the poster strip above the polaroid.
        Canvas.SetLeft(backBar.Root, 34);
        Canvas.SetTop(backBar.Root, 22);
        Strip.Children.Add(backBar.Root);
        PageHost.Child = LayoutArt.StagePage();
        PlateImage.Source = Art.Image(ArtNames.BlackveilMedium);

        // Without the strip art the strip stays a plain dark panel with a straight edge.
        StripImage.Source = Art.Image(ArtNames.BaseMenuSlide);
        StripFill.Visibility = StripImage.Source is null ? Visibility.Visible : Visibility.Collapsed;
        StripImage.Visibility = StripImage.Source is null ? Visibility.Collapsed : Visibility.Visible;
        ReachImage.Source = StripImage.Source;
        ReachFill.Visibility = StripFill.Visibility;
        ReachImage.Visibility = StripImage.Visibility;

        FrameImage.Source = Art.Image(ArtNames.PhotoFrame);
        ClipImage.Source = Art.Image(ArtNames.Clip);
        Sticker.Background = ArtBrush.Fill(ArtNames.ProgramSticker);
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

    // The info column runs to the page's left edge: the room left of the scaled layout continues it (the column's art at
    // the same place as in the column, which shows its right part only; the fill without the art), 2 px under the column
    // so no seam shows. 0: none.
    public void ReachLeft(double width)
    {
        if (width <= 0)
        {
            StripReach.Visibility = Visibility.Collapsed;
            return;
        }
        StripReach.Width = width + 2;
        ReachFill.Width = width + 2;
        Canvas.SetLeft(StripReach, -width);
        Canvas.SetLeft(ReachImage, width + Canvas.GetLeft(StripImage));
        StripReach.Visibility = Visibility.Visible;
    }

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
        Canvas.SetTop(StripContent, back is null ? ContentTop : ContentTopUnderBar);

        TrialTitle.Text = card.Title;

        var photo = card.Photo is { } name ? Art.Image(name) : null;
        PhotoImage.Source = photo;
        Polaroid.Visibility = photo is null ? Visibility.Collapsed : Visibility.Visible;

        if (card.MapName is { } map)
        {
            Sticker.Visibility = Visibility.Visible;
            var onSticker = Sticker.Background is not null;
            Sticker.MinWidth = onSticker ? 170 : 0;
            StickerText.Margin = onSticker ? new Thickness(21, 0, 18, 0) : new Thickness(0);
            Sticker.RenderTransform = onSticker ? new RotateTransform(-2) : Transform.Identity;
            Sticker.Margin = new Thickness(0, photo is null ? 0 : 22, 0, 0);
            SpacedText.Fill(StickerText, map.ToUpperInvariant(), 17, onSticker ? StickerInk : StickerPlain, "SignFont", FontWeights.SemiBold, 3.7);
        }
        else
        {
            Sticker.Visibility = Visibility.Collapsed;
        }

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
        // A run that takes a REF number shows the entry (the seed as its button) in place of the seed text.
        RefHost.Child = refEntry;
        // The seed row is taller with the REF entry (the red line under the field takes two lines); the short label steps aside
        // while the field is open.
        if (refEntry is null) SeedRow.ClearValue(HeightProperty);
        else SeedRow.Height = 68;
        RefHost.Visibility = refEntry is null ? Visibility.Collapsed : Visibility.Visible;
        SeedText.Visibility = refEntry is null ? Visibility.Visible : Visibility.Collapsed;
        SeedText.Text = card.Seed ?? "";
        SeedShort.Text = card.SeedShort ?? "";
        SeedShort.Visibility = card.SeedShort is null || RefEntry.IsOpenOn(refEntry) ? Visibility.Collapsed : Visibility.Visible;
        // A seed label is data and reads left to right; the piece candidates' count is language text (right to left in Arabic).
        if (card.SeedShortIsText) SeedShort.SetResourceReference(FlowDirectionProperty, ShellView.TextFlowKey);
        else SeedShort.FlowDirection = FlowDirection.LeftToRight;
        RegionText.Text = card.Region;
        PingText.Text = card.Ping is { } ping ? "· " + ping : "";
        PingText.Visibility = card.Ping is null ? Visibility.Collapsed : Visibility.Visible;
        TimeText.Text = card.TimeText ?? OverlayText.NoTime;
    }

    static void Label(StackPanel host, string text) =>
        SpacedText.Fill(host, text.ToUpper(Strings.Current.Culture), 10.5, LabelInk, "UiFont", FontWeights.SemiBold, 1.5);
}
