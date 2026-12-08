using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The İstatistik tab: how many codes are saved in total and per trial (a bar per trial against its 1000 seeds), the
/// code trials that still have none, and under them the Katkı verenler card (release 1.3.0: the server's first ten
/// contributors with their badges and code counts; hidden without any). It reads the store's current table each time it
/// is shown; the card also follows the store's community changes.
/// </summary>
public partial class StatsView : UserControl
{
    const int BarMs = 400;
    const int RowStaggerMs = 40;

    /// <summary>How many of the server's contributors the Katkı verenler card shows (most codes first).</summary>
    public const int ContributorsShown = 10;

    static readonly Brush RankInk = SpacedText.Hex("#66FFFFFF");
    static readonly Brush CountInk = SpacedText.Hex("#80FFFFFF");
    static readonly Brush RowLine = SpacedText.Hex("#0FFFFFFF");

    AnswerStore? _store;
    // The list the Katkı verenler card was built from: a vote keeps the store's list, so it does not rebuild the card.
    IReadOnlyList<Contributor>? _shownContributors;

    public StatsView()
    {
        InitializeComponent();
        PlateImage.Source = Art.Image(ArtNames.BlackveilMedium);
        TotalIcon.Source = Art.Image(ArtNames.TagSave);
        TrialsIcon.Source = Art.Image(ArtNames.ObjectifTargetPractice);
        ApplyLanguage();
    }

    /// <summary>
    /// Hands the page the saved-codes store; it is read at each <see cref="Refresh"/>. The Katkı verenler card also follows
    /// the store's community changes at once (a codes sync, a sign-out), shown or not.
    /// </summary>
    public void Bind(AnswerStore store)
    {
        if (_store is { } old) old.CommunityChanged -= FollowContributors;
        _store = store;
        store.CommunityChanged += FollowContributors;
        Refresh(false);
    }

    /// <summary>Re-texts the page in the active language and rebuilds it without animation.</summary>
    public void ApplyLanguage()
    {
        PlateTitle.Text = WindowText.TabStats;
        TotalCaption.Text = WindowText.StatsSavedCodes;
        TrialsCaption.Text = WindowText.StatsTrialsWithCodes;
        SettingsView.SetLabel(MissingLabel, WindowText.StatsNoCodesYet);
        SettingsView.SetLabel(ContributorsLabel, WindowText.CreditsContributors);
        Refresh(false);
    }

    /// <summary>Scrolls the page to its end (the render harness uses it to show the last chips).</summary>
    public void ScrollToEnd()
    {
        UpdateLayout();
        Scroll.ScrollToEnd();
    }

    /// <summary>Scrolls the page back to its top.</summary>
    public void ScrollToTop() => Scroll.ScrollToTop();

    /// <summary>
    /// Rebuilds the page from the store's current table (an unbound page shows an empty table). With
    /// <paramref name="animate"/> every bar grows from zero over 400 ms, each row 40 ms after the one above it.
    /// </summary>
    public void Refresh(bool animate)
    {
        var stats = CodeStats.For(_store?.Table ?? AnswerTable.Empty);
        TotalNumber.Text = stats.Total.ToString(CultureInfo.InvariantCulture);
        TrialsNumber.Inlines.Clear();
        TrialsNumber.Inlines.Add(new System.Windows.Documents.Run(stats.WithCodes.ToString(CultureInfo.InvariantCulture)));
        TrialsNumber.Inlines.Add(new System.Windows.Documents.Run(" / " + stats.CodeTrials.ToString(CultureInfo.InvariantCulture))
        {
            FontSize = 18,
            Foreground = new SolidColorBrush(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF)),
        });

        Rows.Children.Clear();
        for (var i = 0; i < stats.Rows.Count; i++) Rows.Children.Add(BuildRow(stats.Rows[i], i, animate));
        RowsCard.Visibility = stats.Rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        Chips.Children.Clear();
        foreach (var id in stats.Missing) Chips.Children.Add(BuildChip(id));
        var anyMissing = stats.Missing.Count > 0;
        MissingLabel.Visibility = anyMissing ? Visibility.Visible : Visibility.Collapsed;
        Chips.Visibility = anyMissing ? Visibility.Visible : Visibility.Collapsed;
        BuildContributors();
    }

    // A new list from the store (a vote keeps the old one): the card follows it.
    void FollowContributors()
    {
        if (_store is { } store && !ReferenceEquals(store.Contributors, _shownContributors)) BuildContributors();
    }

    // Katkı verenler: the first ten, #1-#5 down the left column and the rest down the right (an odd count: the left gets
    // the extra one); hidden when the server sent nobody (offline, signed out, an empty list).
    void BuildContributors()
    {
        var list = _store?.Contributors ?? Array.Empty<Contributor>();
        _shownContributors = list;
        LeftContributors.Children.Clear();
        RightContributors.Children.Clear();
        var top = list.Take(ContributorsShown).ToArray();
        ContributorsBlock.Visibility = top.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        var left = (top.Length + 1) / 2;
        for (var i = 0; i < top.Length; i++)
        {
            var column = i < left ? LeftContributors : RightContributors;
            column.Children.Add(ContributorRow(i + 1, top[i], column.Children.Count == 0));
        }
    }

    // One row: the rank, the avatar badge (its chip hangs below it), the name (trimmed) and "{n} kod" at the right.
    static UIElement ContributorRow(int rank, Contributor entry, bool first)
    {
        var row = new Grid();
        foreach (var width in new[] { 26.0, 14, 34, 14, 0, 12, -1 })
            row.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = width == 0 ? new GridLength(1, GridUnitType.Star) : width < 0 ? GridLength.Auto : new GridLength(width),
            });
        var number = new TextBlock
        {
            Text = rank.ToString(CultureInfo.InvariantCulture),
            FontSize = 15,
            Foreground = RankInk,
            FlowDirection = FlowDirection.LeftToRight,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        number.SetResourceReference(TextBlock.FontFamilyProperty, "TitleFont");
        Place(row, number, 0);
        Place(row, new PlayerBadge(entry.Player, 34) { VerticalAlignment = VerticalAlignment.Center }, 2);
        var name = new TextBlock
        {
            Text = entry.Player.Name,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White,
            FlowDirection = FlowDirection.LeftToRight,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        name.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        Place(row, name, 4);
        var count = new TextBlock
        {
            Text = WindowText.CreditsCodeCount(entry.Count),
            FontSize = 13,
            FontWeight = FontWeights.Medium,
            Foreground = CountInk,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        count.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        count.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
        Place(row, count, 6);
        return new Border
        {
            Child = row,
            Padding = new Thickness(14, 9, 20, 15),
            BorderBrush = RowLine,
            BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0),
        };
    }

    UIElement BuildRow(TrialStat stat, int index, bool animate)
    {
        var row = new Grid { Height = 58, Margin = new Thickness(0) };
        foreach (var width in new[] { 66.0, 250, 0, 104, 72 })
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = width == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(width) });

        var photo = Photo(stat.TrialId, 66, 40, 4, grey: false);
        photo.Margin = new Thickness(10, 0, 0, 0);
        photo.BorderBrush = new SolidColorBrush(Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF));
        photo.BorderThickness = new Thickness(1);
        Place(row, photo, 0);

        Place(row, new TextBlock
        {
            Style = (Style)FindResource("BodyText"),
            Text = stat.Name,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 0, 0, 0),
        }, 1);

        Place(row, BuildBar(stat, index, animate), 2);

        var count = new TextBlock
        {
            Style = (Style)FindResource("MonoText"),
            FlowDirection = FlowDirection.LeftToRight,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF)),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Right,
        };
        var text = CodeStats.CountText(stat.Count);
        var cut = text.IndexOf(" /", StringComparison.Ordinal);
        count.Inlines.Add(new System.Windows.Documents.Run(text[..cut]));
        count.Inlines.Add(new System.Windows.Documents.Run(text[cut..])
        {
            FontSize = 13,
            Foreground = new SolidColorBrush(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF)),
        });
        Place(row, count, 3);

        Place(row, new TextBlock
        {
            Style = (Style)FindResource("BodyText"),
            FlowDirection = FlowDirection.LeftToRight,
            Text = CodeStats.PercentText(stat.Count, Strings.Current.Culture),
            FontSize = 17,
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Right,
        }, 4);

        return new Border
        {
            Child = row,
            Padding = new Thickness(0, 0, 18, 0),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x0F, 0xFF, 0xFF, 0xFF)),
            BorderThickness = new Thickness(0, index == 0 ? 0 : 1, 0, 0),
        };
    }

    // The track and the red fill. The fill is Share of the track wide (at least 3 px when there is a code) and grows
    // from the left edge through ScaleX.
    UIElement BuildBar(TrialStat stat, int index, bool animate)
    {
        var track = new Grid();
        var scale = new ScaleTransform(animate ? 0 : 1, 1);
        var fill = new Border
        {
            CornerRadius = new CornerRadius(4),
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = new LinearGradientBrush(Color.FromRgb(0xD9, 0x36, 0x36), Color.FromRgb(0xF4, 0x5B, 0x5B), 0),
            RenderTransform = scale,
            RenderTransformOrigin = new Point(0, 0.5),
        };
        var shell = new Border { Height = 8, Margin = new Thickness(16, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF)), ClipToBounds = true, Child = track };
        track.Children.Add(fill);
        track.SizeChanged += (_, e) =>
            fill.Width = stat.Count > 0 ? Math.Max(3, Math.Round(stat.Share * e.NewSize.Width)) : 0;
        if (animate)
        {
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(BarMs)))
            {
                BeginTime = TimeSpan.FromMilliseconds(RowStaggerMs * index),
                EasingFunction = Motion.OutCurve,
            });
        }
        return shell;
    }

    UIElement BuildChip(string id)
    {
        var name = new TextBlock
        {
            Style = (Style)FindResource("BodyText"),
            Text = TrialCatalog.TrialName(id),
            FontSize = 13,
            FontWeight = FontWeights.Medium,
            Foreground = new SolidColorBrush(Color.FromArgb(0xA6, 0xFF, 0xFF, 0xFF)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(Photo(id, 38, 24, 3, grey: true));
        content.Children.Add(name);
        return new Border
        {
            Height = 34,
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(5, 0, 12, 0),
            Margin = new Thickness(0, 0, 8, 8),
            Background = new SolidColorBrush(Color.FromArgb(0xD9, 0x16, 0x17, 0x1C)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF)),
            BorderThickness = new Thickness(1),
            Child = content,
        };
    }

    // The trial photo cropped to the box, or a plain dark box when the trial has no photo. A chip's photo is grey and dimmed.
    static Border Photo(string trialId, double width, double height, double radius, bool grey)
    {
        var box = new Border
        {
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(radius),
            Background = new SolidColorBrush(Color.FromArgb(0x0D, 0xFF, 0xFF, 0xFF)),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var name = ArtNames.Photo(trialId);
        if (name is null || Art.Image(name) is not { } image) return box;
        if (grey && image is BitmapSource bitmap)
        {
            var gray = new FormatConvertedBitmap(bitmap, PixelFormats.Gray8, null, 0);
            gray.Freeze();
            image = gray;
        }
        box.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        if (grey) box.Opacity = 0.55;
        return box;
    }

    static void Place(Grid grid, UIElement child, int column)
    {
        Grid.SetColumn(child, column);
        grid.Children.Add(child);
    }
}
