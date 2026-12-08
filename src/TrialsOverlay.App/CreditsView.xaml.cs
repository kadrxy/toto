using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The Emeği geçenler tab (spec E, mockup D), one scrolling page: the hero, Geliştirici (with the owner's badge), Özel
/// teşekkürler (the site, Murkoff), Katkı verenler (the podium of the first three, drawn 2-1-3, and the ranked list from
/// #4 in 4 to 6 columns by the page width; hidden while nobody is on the board), Çevirmenler, Yazı tipleri and the legal
/// footer. Every translatable text is set in <see cref="ApplyLanguage"/>. The rows draw no effects, so hundreds stay cheap.
/// </summary>
public partial class CreditsView : UserControl
{
    // Podium tiles: the mockup's 1 : 1.18 : 1 split of the 900 px column with 14 px gaps.
    const double PodiumSide = 274;
    const double PodiumFirst = 324;
    const double PodiumGap = 14;
    // One arrow-key step: three wheel lines.
    const double KeyStep = 48;

    static readonly Brush HeadingInk = SpacedText.Hex("#F87171");
    static readonly Brush TileFill = SpacedText.Hex("#06FFFFFF");
    static readonly Brush TileEdge = SpacedText.Hex("#10FFFFFF");
    static readonly Brush FirstFill = SpacedText.Hex("#08FFFFFF");
    static readonly Brush FirstEdge = SpacedText.Hex("#66EF4444");
    static readonly Brush RowFill = SpacedText.Hex("#05FFFFFF");
    static readonly Brush RowEdge = SpacedText.Hex("#0BFFFFFF");
    static readonly Brush RowRank = SpacedText.Hex("#66FFFFFF");
    static readonly Brush DimInk = SpacedText.Hex("#73FFFFFF");
    static readonly Brush LanguagesInk = SpacedText.Hex("#D9FFFFFF");
    static readonly Brush FirstRank = SpacedText.Hex("#F87171");
    static readonly Brush SecondRank = SpacedText.Hex("#D1D5DB");
    static readonly Brush ThirdRank = SpacedText.Hex("#D6A26A");
    static readonly Brush GlowBase = SpacedText.Hex("#0D0E12");
    static readonly Brush FirstTint = Frozen(new RadialGradientBrush
    {
        Center = new Point(0.5, 0),
        GradientOrigin = new Point(0.5, 0),
        RadiusX = 0.9,
        RadiusY = 0.7,
        GradientStops = { new GradientStop(Color.FromArgb(0x30, 0xEF, 0x44, 0x44), 0), new GradientStop(Color.FromArgb(0, 0xEF, 0x44, 0x44), 0.7) },
    });
    static readonly Brush LeftRule = Frozen(new LinearGradientBrush(Color.FromArgb(0, 0xEF, 0x44, 0x44), Color.FromArgb(0x99, 0xEF, 0x44, 0x44), 0));
    static readonly Brush RightRule = Frozen(new LinearGradientBrush(Color.FromArgb(0x99, 0xEF, 0x44, 0x44), Color.FromArgb(0, 0xEF, 0x44, 0x44), 0));

    ContributorBoard board = ContributorBoard.For(Array.Empty<Contributor>());
    PlayerCard? owner;
    AnswerStore? store;
    IReadOnlyList<Contributor>? fedList; // what the store gave last (a vote keeps the same list: no rebuild)

    /// <summary>The page scrolled; the argument is the new offset from the top (the shell moves its page art with it).</summary>
    public event Action<double>? Scrolled;

    public CreditsView()
    {
        InitializeComponent();
        PillIcon.Source = Art.Image(ArtNames.ObjectifInteract);
        Scroll.ScrollChanged += (_, e) =>
        {
            if (e.VerticalChange != 0) Scrolled?.Invoke(Scroll.VerticalOffset);
        };
        SizeChanged += (_, _) => PlaceColumns();
        // Keys scroll the page only while it has focus, so the other tabs keep theirs; a click on the page gives it focus.
        Scroll.PreviewKeyDown += OnPageKey;
        Scroll.PreviewMouseLeftButtonDown += (_, _) =>
        {
            if (!Scroll.IsKeyboardFocusWithin) Scroll.Focus();
        };
        ApplyLanguage();
    }

    /// <summary>Gives the page keyboard focus (the user opened the tab), so the scroll keys work at once.</summary>
    public void FocusPage() => Scroll.Focus();

    // Page Up / Page Down by a screen, Up / Down by three lines, Home / End to the ends. Alt combinations stay with the system.
    void OnPageKey(object sender, KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) return;
        switch (e.Key)
        {
            case Key.PageUp: Scroll.PageUp(); break;
            case Key.PageDown: Scroll.PageDown(); break;
            case Key.Up: Scroll.ScrollToVerticalOffset(Scroll.VerticalOffset - KeyStep); break;
            case Key.Down: Scroll.ScrollToVerticalOffset(Scroll.VerticalOffset + KeyStep); break;
            case Key.Home: Scroll.ScrollToTop(); break;
            case Key.End: Scroll.ScrollToEnd(); break;
            default: return;
        }
        e.Handled = true;
    }

    /// <summary>How far the page is scrolled from its top.</summary>
    public double Offset => Scroll.VerticalOffset;

    /// <summary>
    /// Shows the contributors as the server sent them (most codes first) and the owner's card. An empty list hides the
    /// Katkı verenler block; the owner card only adds the developer's badge (when it has an icon), the name stays
    /// <see cref="WindowText.DeveloperName"/>. Callable any time on the UI thread.
    /// </summary>
    public void SetContributors(IReadOnlyList<Contributor> list, PlayerCard? owner)
    {
        board = ContributorBoard.For(list);
        this.owner = owner;
        BuildDeveloper();
        BuildBoard();
    }

    /// <summary>
    /// Feeds the page from <paramref name="answers"/>: its <see cref="AnswerStore.Contributors"/> and
    /// <see cref="AnswerStore.Owner"/> now and after every <see cref="AnswerStore.CommunityChanged"/> that changed them
    /// (a codes sync, a sign-out: empty, so the block hides; a vote keeps them and rebuilds nothing).
    /// </summary>
    public void Bind(AnswerStore answers)
    {
        if (store is { } old) old.CommunityChanged -= Feed;
        store = answers;
        fedList = null;
        answers.CommunityChanged += Feed;
        Feed();
    }

    void Feed()
    {
        if (store is not { } answers) return;
        if (fedList is not null && ReferenceEquals(fedList, answers.Contributors) && Equals(owner, answers.Owner)) return;
        fedList = answers.Contributors;
        SetContributors(answers.Contributors, answers.Owner);
    }

    /// <summary>Sets every text of the tab from the active language and rebuilds the parts that hold text.</summary>
    public void ApplyLanguage()
    {
        SpacedText.Fill(PillText, WindowText.CreditsPill, 10.5, SpacedText.Hex("#D9FFFFFF"), "UiFont", FontWeights.Bold, 1.68);
        SpacedText.Fill(OswaldText, WindowText.FontOswald, 13.5, SpacedText.Hex("#B3FFFFFF"), "SignFont", FontWeights.SemiBold, 0.54);
        SpacedText.Fill(ApacheText, WindowText.LicenseApache.ToUpperInvariant(), 11, HeadingInk, "MonoFont", FontWeights.Bold, 0.66);
        SpacedText.Fill(OflText, WindowText.LicenseOfl.ToUpperInvariant(), 11, HeadingInk, "MonoFont", FontWeights.Bold, 0.66);
        HeroTitle.Text = WindowText.TabCredits;
        DeveloperHeading.Content = Heading(WindowText.CreditsDeveloper);
        ThanksHeading.Content = Heading(WindowText.CreditsThanks);
        ThanksAssets.Text = WindowText.ThanksAssets;
        ThanksMurkoff.Text = WindowText.CreditsMurkoff;
        TranslatorsHeading.Content = Heading(WindowText.CreditsTranslators);
        FontsHeading.Content = Heading(WindowText.CreditsFonts);
        Footer.Text = WindowText.CreditsFooter;
        BuildTranslators(TranslatorList.Groups(TranslatorList.Rows(Art.Locale)));
        BuildDeveloper();
        BuildBoard();
    }

    /// <summary>Scrolls the page back to its top.</summary>
    public void ScrollToTop() => Scroll.ScrollToTop();

    /// <summary>Scrolls the page to its end (the render harness uses it).</summary>
    public void ScrollToEnd()
    {
        Scroll.UpdateLayout();
        Scroll.ScrollToEnd();
    }

    /// <summary>Scrolls the Katkı verenler heading to the top of the page (the render harness uses it; laid out first).</summary>
    public void ScrollToContributors()
    {
        Scroll.UpdateLayout();
        if (ContributorsBlock.Visibility != Visibility.Visible) return;
        Scroll.ScrollToVerticalOffset(Math.Max(0, ContributorsBlock.TranslatePoint(new Point(0, 0), Page).Y - 12));
    }

    void BuildDeveloper()
    {
        var withBadge = owner is { Icon: not null };
        DeveloperBadge.Content = withBadge ? new PlayerBadge(owner, 58) : null;
        DeveloperBadge.Visibility = withBadge ? Visibility.Visible : Visibility.Collapsed;
    }

    void BuildBoard()
    {
        Podium.Children.Clear();
        RankList.Children.Clear();
        ContributorsBlock.Visibility = board.IsEmpty ? Visibility.Collapsed : Visibility.Visible;
        if (board.IsEmpty) return;
        var heading = WindowText.CreditsContributors + " · " + WindowText.CreditsContributorsSummary(board.People, board.Codes);
        ContributorsHeading.Content = Heading(heading);
        foreach (var entry in board.Podium) Podium.Children.Add(PodiumTile(entry));
        foreach (var entry in board.Rest) RankList.Children.Add(RankTile(entry));
        RankList.Visibility = board.Rest.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        PlaceColumns();
    }

    // The ranked list takes 4 columns at the design width and up to 6 on a wider page; a column change only re-flows the tiles.
    void PlaceColumns()
    {
        var columns = ContributorBoard.Columns(ActualWidth > 0 ? ActualWidth : ShellFrame.DesignWidth);
        RankList.Columns = columns;
        RankList.Width = columns * (ContributorBoard.TileWidth + ContributorBoard.TileGap);
    }

    // A section title: red spaced capitals between two fading rules.
    static FrameworkElement Heading(string text)
    {
        var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 10, 0) };
        SpacedText.Fill(label, text.ToUpper(Strings.Current.Culture), 11.5, HeadingInk, "UiFont", FontWeights.Bold, 2.53);
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
        row.Children.Add(new Rectangle { Width = 60, Height = 1, Fill = LeftRule, VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(label);
        row.Children.Add(new Rectangle { Width = 60, Height = 1, Fill = RightRule, VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    // One podium place: the rank in its colour at the top left, the badge, the name and the code count. #1 is wider and
    // taller, with the red tint, edge and glow.
    FrameworkElement PodiumTile(RankedContributor place)
    {
        var first = place.Rank == 1;
        var tile = new Grid
        {
            Width = first ? PodiumFirst : PodiumSide,
            Margin = new Thickness(PodiumGap / 2, 0, PodiumGap / 2, 0),
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        if (first)
        {
            tile.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = GlowBase,
                Effect = new DropShadowEffect { Color = Color.FromRgb(0xEF, 0x44, 0x44), BlurRadius = 24, ShadowDepth = 0, Opacity = 0.35 },
            });
            tile.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = FirstTint });
        }
        var body = new StackPanel();
        body.Children.Add(new PlayerBadge(place.Entry.Player, first ? 104 : 82) { HorizontalAlignment = HorizontalAlignment.Center });
        body.Children.Add(new TextBlock
        {
            Text = place.Entry.Player.Name,
            Style = (Style)FindResource("TitleText"),
            FontSize = first ? 22 : 18,
            FlowDirection = FlowDirection.LeftToRight,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 20, 0, 0),
        });
        body.Children.Add(CountText(place.Entry.Count, 12, HorizontalAlignment.Center, new Thickness(0, 2, 0, 0)));
        tile.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            BorderBrush = first ? FirstEdge : TileEdge,
            Background = first ? FirstFill : TileFill,
            Padding = first ? new Thickness(10, 26, 10, 22) : new Thickness(10, 18, 10, 16),
            Child = body,
        });
        tile.Children.Add(new TextBlock
        {
            Text = "#" + place.Rank.ToString(CultureInfo.InvariantCulture),
            Style = (Style)FindResource("TitleText"),
            FontSize = first ? 26 : 22,
            Foreground = place.Rank switch { 1 => FirstRank, 2 => SecondRank, _ => ThirdRank },
            FlowDirection = FlowDirection.LeftToRight,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(12, 10, 0, 0),
        });
        return tile;
    }

    // One ranked-list tile: the rank, a small badge, the name (trimmed) and the code count.
    FrameworkElement RankTile(RankedContributor place)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(9) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(9) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var rank = new TextBlock
        {
            Text = place.Rank.ToString(CultureInfo.InvariantCulture),
            FontSize = 13,
            Foreground = RowRank,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        rank.SetResourceReference(TextBlock.FontFamilyProperty, "TitleFont");
        grid.Children.Add(rank);
        var badge = new PlayerBadge(place.Entry.Player, 34) { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(badge, 2);
        grid.Children.Add(badge);
        var name = new TextBlock
        {
            Text = place.Entry.Player.Name,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        name.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(name);
        text.Children.Add(CountText(place.Entry.Count, 11, HorizontalAlignment.Left, new Thickness(0)));
        Grid.SetColumn(text, 4);
        grid.Children.Add(text);
        return new Border
        {
            Width = ContributorBoard.TileWidth,
            Margin = new Thickness(ContributorBoard.TileGap / 2),
            CornerRadius = new CornerRadius(8),
            Background = RowFill,
            BorderBrush = RowEdge,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 7, 10, 12),
            Child = grid,
        };
    }

    // "{n} kod": language text, so it flows right to left in Arabic (within its own line, the tile stays in place).
    static TextBlock CountText(int count, double size, HorizontalAlignment align, Thickness margin)
    {
        var text = new TextBlock
        {
            Text = WindowText.CreditsCodeCount(count),
            FontSize = size,
            FontWeight = FontWeights.Medium,
            Foreground = DimInk,
            HorizontalAlignment = align,
            Margin = margin,
        };
        text.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        text.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
        return text;
    }

    void BuildTranslators(IReadOnlyList<TranslatorGroup> groups)
    {
        TranslatorLines.Children.Clear();
        foreach (var group in groups)
        {
            // Language names and translator names are data: left to right in every language.
            var languages = new TextBlock
            {
                Text = string.Join(" · ", group.Languages),
                FontSize = 14,
                FontWeight = FontWeights.Medium,
                Foreground = LanguagesInk,
                FlowDirection = FlowDirection.LeftToRight,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Center,
                LineHeight = 26.6,
                Margin = new Thickness(0, 4, 0, 0),
            };
            languages.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
            var names = new TextBlock
            {
                Text = group.Names,
                FontSize = 18,
                Foreground = Brushes.White,
                FlowDirection = FlowDirection.LeftToRight,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            names.SetResourceReference(TextBlock.FontFamilyProperty, "TitleFont");
            TranslatorLines.Children.Add(languages);
            TranslatorLines.Children.Add(names);
        }
    }

    static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
