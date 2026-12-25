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
/// is shown, and while it is the shown page it redraws at once on every change of the store (a record saved, changed or
/// removed, new community codes); the card also follows the store's community changes.
/// </summary>
public partial class StatsView : UserControl
{
    const int BarMs = 400;
    const int RowStaggerMs = 40;

    /// <summary>How many of the server's contributors the Katkı verenler card shows (most codes first).</summary>
    public const int ContributorsShown = 10;

    static readonly Brush NoPhoto = SpacedText.Hex("#0DFFFFFF");

    // Each trial's picture, made once for this page: the grey one of a chip and the colour one of a row.
    readonly Dictionary<(string Name, bool Grey), ImageBrush?> _photos = new();

    AnswerStore? _store;
    // The list the Katkı verenler card was built from: a vote keeps the store's list, so it does not rebuild the card.
    IReadOnlyList<Contributor>? _shownContributors;

    public StatsView()
    {
        InitializeComponent();
        TotalIcon.Source = PageGlyphs.Icon(ArtNames.TagSave, PageGlyphs.Save);
        TrialsIcon.Source = PageGlyphs.Icon(ArtNames.ObjectifTargetPractice, PageGlyphs.Bundled("crosshair"));
        if (!PageGlyphs.DrawsArt) HoldColumn();
        ApplyLanguage();
    }

    // Modern: the column stands under the page's title, where the pages that do not scroll have theirs, so it is placed from the
    // scroller's whole width and the scroll bar takes only the margin beside it. Centred in what the bar leaves, it would move.
    void HoldColumn()
    {
        Column.HorizontalAlignment = HorizontalAlignment.Left;
        Scroll.SizeChanged += (_, e) => Column.Margin = new Thickness(Math.Max(0, (e.NewSize.Width - Column.Width) / 2), 0, 0, 20);
    }

    /// <summary>
    /// Hands the page the saved-codes store; it is read at each <see cref="Refresh"/>. While the page is the shown one it
    /// follows the store's changes at once (<see cref="AnswerStore.Changed"/>); the Katkı verenler card also follows the
    /// store's community changes at once (a codes sync, a sign-out), shown or not.
    /// </summary>
    public void Bind(AnswerStore store)
    {
        if (_store is { } old)
        {
            old.Changed -= FollowCodes;
            old.CommunityChanged -= FollowContributors;
        }
        _store = store;
        store.Changed += FollowCodes;
        store.CommunityChanged += FollowContributors;
        Refresh(false);
    }

    /// <summary>Stops following the store (the shell is being replaced, <see cref="ShellView.Release"/>).</summary>
    public void Release()
    {
        if (_store is not { } store) return;
        store.Changed -= FollowCodes;
        store.CommunityChanged -= FollowContributors;
    }

    // A record saved, changed or removed, or new community codes. The page that is shown (its own Visibility: ShellView shows one
    // page at a time) redraws at once, also while the window is hidden or minimized, so it is current when the window shows again;
    // a page that is not shown is read again when it is next shown (ShellView.Show).
    void FollowCodes()
    {
        if (Visibility == Visibility.Visible) Refresh(false);
    }

    /// <summary>Re-texts the page in the active language and rebuilds it without animation.</summary>
    public void ApplyLanguage()
    {
        Title.Text = WindowText.TabStats;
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
        var stats = CodeStats.For(_store?.Table ?? AnswerTable.Empty, _store?.Own);
        TotalNumber.Text = stats.Total.ToString(CultureInfo.InvariantCulture);
        TrialsNumber.Inlines.Clear();
        TrialsNumber.Inlines.Add(new System.Windows.Documents.Run(stats.WithCodes.ToString(CultureInfo.InvariantCulture)));
        TrialsNumber.Inlines.Add(new System.Windows.Documents.Run(" / " + stats.CodeTrials.ToString(CultureInfo.InvariantCulture))
        {
            Style = (Style)FindResource("StatOf"),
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
    UIElement ContributorRow(int rank, Contributor entry, bool first)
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
            Foreground = InkScale.Active.At(0x66),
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
            Foreground = (Brush)FindResource("Text"),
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
            Foreground = InkScale.Active.At(0x80),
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
            BorderBrush = (Brush)FindResource("CardLine"),
            BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0),
        };
    }

    UIElement BuildRow(TrialStat stat, int index, bool animate)
    {
        var row = new Grid { Height = 58, Margin = new Thickness(0) };
        foreach (var width in new[] { 66.0, 250, 0, 104, 72 })
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = width == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(width) });

        // The 66 px column cuts a 66 px photo at 10 to 56; Modern's photo is that wide itself, so its right corners stay round.
        var photo = Photo(stat.TrialId, PageGlyphs.DrawsArt ? 66 : 56, 40, "StatThumb", grey: false);
        photo.Margin = new Thickness(10, 0, 0, 0);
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
            Foreground = InkScale.Active.At(0xCC),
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
            Foreground = InkScale.Active.At(0x66),
        });
        Place(row, count, 3);

        Place(row, new TextBlock
        {
            Style = (Style)FindResource("StatPercent"),
            FlowDirection = FlowDirection.LeftToRight,
            Text = CodeStats.PercentText(stat.Count, Strings.Current.Culture),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Right,
        }, 4);

        return new Border
        {
            Child = row,
            Padding = new Thickness(0, 0, 18, 0),
            BorderBrush = (Brush)FindResource("CardLine"),
            BorderThickness = new Thickness(0, index == 0 ? 0 : 1, 0, 0),
        };
    }

    // The track and the red fill (the theme's StatTrack and StatFill). The fill is Share of the track wide (at least 3 px when
    // there is a code) and grows from the left edge through ScaleX.
    UIElement BuildBar(TrialStat stat, int index, bool animate)
    {
        var scale = new ScaleTransform(animate ? 0 : 1, 1);
        var fill = new Border
        {
            Style = (Style)FindResource("StatFill"),
            HorizontalAlignment = HorizontalAlignment.Left,
            RenderTransform = scale,
            RenderTransformOrigin = new Point(0, 0.5),
        };
        // The fill is never wider than the track and both have rounded ends, so Modern sets no clip. Outlast keeps the one its
        // pixels were drawn with (it snaps the bar's edges).
        var track = new Border
        {
            Style = (Style)FindResource("StatTrack"),
            Height = 8,
            Margin = new Thickness(16, 0, 16, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = fill,
            ClipToBounds = PageGlyphs.DrawsArt,
        };
        track.SizeChanged += (_, e) =>
            fill.Width = stat.Count > 0 ? Math.Min(e.NewSize.Width, Math.Max(3, Math.Round(stat.Share * e.NewSize.Width))) : 0;
        if (animate)
        {
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(BarMs)))
            {
                BeginTime = TimeSpan.FromMilliseconds(RowStaggerMs * index),
                EasingFunction = Motion.OutCurve,
            });
        }
        return track;
    }

    UIElement BuildChip(string id)
    {
        var name = new TextBlock
        {
            Style = (Style)FindResource("BodyText"),
            Text = TrialCatalog.TrialName(id),
            FontSize = 13,
            FontWeight = FontWeights.Medium,
            Foreground = InkScale.Active.At(0xA6),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(Photo(id, 38, 24, "StatChipThumb", grey: true));
        content.Children.Add(name);
        return new Border
        {
            Style = (Style)FindResource("StatChip"),
            Height = 34,
            Padding = new Thickness(5, 0, 12, 0),
            Margin = new Thickness(0, 0, 8, 8),
            Child = content,
        };
    }

    // The trial photo cropped to the box (its look is the theme's), or a plain dark box when the trial has no photo. A chip's photo
    // is grey and dimmed.
    Border Photo(string trialId, double width, double height, string style, bool grey)
    {
        var box = new Border
        {
            Style = (Style)FindResource(style),
            Width = width,
            Height = height,
            Background = NoPhoto,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (ArtNames.Photo(trialId) is not { } name || PhotoBrush(name, grey) is not { } brush) return box;
        box.Background = brush;
        if (grey) box.Opacity = 0.55;
        return box;
    }

    ImageBrush? PhotoBrush(string name, bool grey)
    {
        if (_photos.TryGetValue((name, grey), out var made)) return made;
        if (Art.Image(name, ArtWidths.ListPhoto) is { } image)
        {
            if (grey && image is BitmapSource bitmap) image = Grey(bitmap);
            made = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
            made.Freeze();
        }
        return _photos[(name, grey)] = made;
    }

    // <photo> in grey, frozen. The art's clear rim has #646464 under it, which shows as the thin frame of a chip's photo; a photo decoded
    // small has lost that colour (its clear pixels are black), so it goes under the photo again.
    static BitmapSource Grey(BitmapSource photo)
    {
        const int Rim = 0x64;
        int width = photo.PixelWidth, height = photo.PixelHeight;
        var pixels = new byte[width * height * 4];
        new FormatConvertedBitmap(photo, PixelFormats.Pbgra32, null, 0).CopyPixels(pixels, width * 4, 0);
        for (var i = 0; i < pixels.Length; i += 4)
        {
            var under = Rim * (255 - pixels[i + 3]) / 255;
            for (var c = 0; c < 3; c++) pixels[i + c] = (byte)Math.Min(255, pixels[i + c] + under);
        }
        // The grey pixels are copied out: the converted picture would hold the coloured one too.
        var shades = new byte[width * height];
        new FormatConvertedBitmap(Art.Opaque(pixels, width, height), PixelFormats.Gray8, null, 0).CopyPixels(shades, width, 0);
        var grey = BitmapSource.Create(width, height, 96, 96, PixelFormats.Gray8, null, shades, width);
        grey.Freeze();
        return grey;
    }

    static void Place(Grid grid, UIElement child, int column)
    {
        Grid.SetColumn(child, column);
        grid.Children.Add(child);
    }
}
