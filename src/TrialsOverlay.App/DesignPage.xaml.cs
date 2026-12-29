using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The Tasarım page: the theme row (two cards with a vector picture of each theme, <see cref="ThemePreview"/>), in the Modern theme the
/// Ambiyans ışığı switch card (<see cref="BindAmbient"/>), in the Outlast theme the three cards that pick the Canlı durum design, each
/// with a picture of the live view in that design (drawn the first time the page shows, <see cref="EnsureCards"/>), the island-design
/// row and the level panel's (<see cref="BindLevel"/>), drawn from the player's own level (<see cref="BindGoal"/>); all but the theme row
/// scroll when the page runs out of room.
/// </summary>
public partial class DesignPage : UserControl
{
    // One entry per picker card.
    sealed class DesignCard
    {
        public required DesignId Design { get; init; }
        public required PickCard Card { get; init; }
        public required TextBlock Label { get; init; }
        public required PictureHost Host { get; init; }
        public required Image Picture { get; init; }
    }

    // One entry per theme card: the theme, the card and its name.
    sealed class ThemeCard
    {
        public required AppTheme Theme { get; init; }
        public required PickCard Card { get; init; }
        public required TextBlock Label { get; init; }
    }

    // One entry per island-design card: the card, its name and the live miniature pill.
    sealed class IslandCardEntry
    {
        public required IslandDesign Design { get; init; }
        public required PickCard Card { get; init; }
        public required TextBlock Label { get; init; }
        public required IslandPill Pill { get; init; }
    }

    // One entry per look of the level panel, the same way.
    sealed class LevelCardEntry
    {
        public required LevelDesign Design { get; init; }
        public required PickCard Card { get; init; }
        public required TextBlock Label { get; init; }
        public required LevelPanel Panel { get; init; }
    }

    // A design card's miniature: the 1120 x 684 page at this width; its name's strip under it.
    const double MiniatureWidth = 256;
    const double MiniatureHeight = MiniatureWidth * ShellFrame.PageHeight / ShellFrame.PageWidth;
    // Its picture's px: twice its size, so it is sharp up to 200 %.
    const int PictureWidth = 2 * (int)MiniatureWidth;
    const double DesignLabelHeight = 40;

    // A theme card: its picture (ThemePreview) and its name side by side.
    const double ThemeCardWidth = 240;
    // Modern's card is wider, so the longest theme name (Современный) is whole at the same size.
    const double ThemeCardWideWidth = 264;
    const double ThemeCardHeight = 72;
    const double ThemeCardGap = 16;
    static readonly AppTheme[] Themes = { AppTheme.Modern, AppTheme.Outlast };

    readonly List<ThemeCard> _themeCards = new();
    readonly List<DesignCard> _cards = new();
    // The cards' pictures show an earlier language or font: drawn again the next time the page shows.
    bool _stale;
    readonly List<IslandCardEntry> _islandCards = new();
    readonly List<LevelCardEntry> _levelCards = new();
    // The theme the page's shell was built in (the one installed when the page was made): only an Outlast shell shows the designs.
    readonly AppTheme _shellTheme = AppThemes.Active;
    AppTheme _theme;
    Func<AppTheme, string?> _themePick = _ => null;
    DesignId _design = Designs.Default;
    Func<DesignId, string?> _pick = _ => null;
    IslandDesign _islandDesign = IslandDesign.Classic;
    string? _themeError;
    string? _error;
    LevelDesign _levelDesign = LevelDesign.Plate;
    string? _islandError;
    string? _levelError;
    string? _ambientError;
    // İlerleme's state: the player's own level in the miniatures; null in a shell without data.
    ProgressStore? _progress;
    // What the level miniatures show; null: their texts are of an earlier language or font.
    LevelView? _levelsDrawn;

    public DesignPage()
    {
        InitializeComponent();
        _theme = _shellTheme;
        OutlastRow.Visibility = _shellTheme == AppTheme.Outlast ? Visibility.Visible : Visibility.Collapsed;
        // The ambient switch only on a Modern shell (the light is Modern's); left to right, as Genel's switches.
        AmbientCardBorder.Visibility = _shellTheme == AppTheme.Modern ? Visibility.Visible : Visibility.Collapsed;
        AmbientSwitch.FlowDirection = FlowDirection.LeftToRight;
        AmbientSwitchHost.Child = AmbientSwitch;
        ApplyAmbientText();
        IsVisibleChanged += (_, _) => FollowGoal();
    }

    /// <summary>The player's own level comes from <paramref name="progress"/>; the page follows it while it is shown.</summary>
    public void BindGoal(ProgressStore progress)
    {
        ReleaseGoal();
        _progress = progress;
        progress.Changed += FollowGoal;
        DrawLevels();
    }

    /// <summary>Stops following the store (the shell is being replaced).</summary>
    public void ReleaseGoal()
    {
        if (_progress is not null) _progress.Changed -= FollowGoal;
    }

    void FollowGoal()
    {
        if (IsVisible) DrawLevels();
    }

    /// <summary>The looks in use, picked on Düzen: their cards show the picked state, without a pick.</summary>
    public void ShowLooks(IslandDesign island, LevelDesign level)
    {
        if (_islandDesign != island)
        {
            _islandDesign = island;
            UpdateIslandCards(false);
        }
        if (_levelDesign == level) return;
        _levelDesign = level;
        UpdateLevelCards(false);
    }

    void DrawLevels()
    {
        if (_levelCards.Count == 0) return;
        var view = HudSamples.Level(_progress?.State, false);
        if (view == _levelsDrawn) return;
        _levelsDrawn = view;
        foreach (var card in _levelCards) card.Panel.Show(view, card.Design);
    }

    /// <summary>The Ambiyans ışığı switch (on: the ambient light shows behind the Modern shell).</summary>
    public ToggleSwitch AmbientSwitch { get; } = new();

    /// <summary>The card that holds the ambient label and its switch, shown on a Modern shell only.</summary>
    public Border AmbientCard => AmbientCardBorder;

    /// <summary>
    /// Sets the ambient switch to <paramref name="on"/> without calling <paramref name="pick"/> and hides its error line; a toggle (click,
    /// Space, the accessible toggle) calls <paramref name="pick"/>, which shows or takes away the light and saves it and returns a save
    /// error or null, shown under the card. A later bind replaces the pick.
    /// </summary>
    public void BindAmbient(bool on, Func<bool, string?> pick)
    {
        ShowAmbientError(null);
        AmbientSwitch.Bind(on, now => ShowAmbientError(pick(now)));
    }

    /// <summary>Shows the ambient switch's save error under its card (the raw reason, re-texted on a language change); null hides it.</summary>
    internal void ShowAmbientError(string? reason)
    {
        _ambientError = reason;
        AmbientError.Text = reason is null ? "" : WindowText.SaveFailed(reason);
        AmbientError.Visibility = reason is null ? Visibility.Collapsed : Visibility.Visible;
    }

    // The ambient card's label and the switch's accessible name in the active language.
    void ApplyAmbientText()
    {
        AmbientLabel.Text = WindowText.AmbientSetting;
        AutomationProperties.SetName(AmbientSwitch, WindowText.AmbientSetting);
    }

    /// <summary>The theme cards, Modern then Outlast (the render harness clicks them); empty until <see cref="BindTheme"/>.</summary>
    public IReadOnlyList<Button> ThemeCardButtons => _themeCards.Select(c => c.Card.Button).ToList();

    /// <summary>The theme whose card shows the red check.</summary>
    public AppTheme PickedTheme => _theme;

    /// <summary>The themes whose card shows the picked state (the card's own flag, not <see cref="PickedTheme"/>).</summary>
    public IReadOnlyList<AppTheme> PickedThemeCards => _themeCards.Where(c => c.Card.Picked).Select(c => c.Theme).ToList();

    /// <summary>Shows <paramref name="theme"/> as the picked card again, without calling the pick (a switch to the other theme failed).</summary>
    public void ShowPickedTheme(AppTheme theme)
    {
        _theme = theme;
        UpdateThemeCards(false);
    }

    /// <summary>
    /// Builds the theme row (once) with <paramref name="current"/> picked. A click on the other card picks it at once and calls
    /// <paramref name="pick"/>, which keeps and saves the theme (the app replaces the shell after the click) and returns an error text or
    /// null; an error shows at the row's end.
    /// </summary>
    public void BindTheme(AppTheme current, Func<AppTheme, string?> pick)
    {
        _theme = current;
        _themePick = pick;
        ShowThemeError(null);
        if (_themeCards.Count == 0)
        {
            foreach (var theme in Themes)
            {
                var card = BuildThemeCard(theme);
                card.Card.Button.Click += (_, _) =>
                {
                    if (theme == _theme) return;
                    _theme = theme;
                    UpdateThemeCards(true);
                    ShowThemeError(_themePick(theme));
                };
                if (_themeCards.Count > 0) card.Card.Button.Margin = new Thickness(ThemeCardGap, 0, 0, 0);
                _themeCards.Add(card);
                ThemeCards.Children.Add(card.Card.Button);
            }
        }
        UpdateThemeCards(false);
    }

    /// <summary>Shows a save error of the theme pick (raw reason, re-texted on a language change) at the theme row's end, or hides it for null.</summary>
    public void ShowThemeError(string? reason)
    {
        _themeError = reason;
        ThemeError.Text = reason is null ? "" : WindowText.SaveFailed(reason);
        ThemeError.ToolTip = ThemeError.Text.Length == 0 ? null : ThemeError.Text;
        ThemeError.Visibility = reason is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>
    /// Builds the three design cards and draws their pictures the first time it is called on an Outlast shell (Ayarlar shows Tasarım: the
    /// settings view and the shell call it), and draws the pictures again when the language or the font changed since. Any other call, and
    /// every call on a Modern shell, does nothing.
    /// </summary>
    public void EnsureCards()
    {
        if (_shellTheme != AppTheme.Outlast) return;
        if (_cards.Count == 0) BuildCards();
        else if (!_stale) return;
        DrawMiniatures();
    }

    void BuildCards()
    {
        for (var i = 0; i < Designs.All.Count; i++)
        {
            if (i > 0) Cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            Cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }
        for (var i = 0; i < Designs.All.Count; i++)
        {
            var design = Designs.All[i];
            var card = BuildCard(design);
            card.Card.Button.Click += (_, _) =>
            {
                if (design == _design) return;
                _design = design;
                UpdateCards(true);
                ShowError(_pick(design));
            };
            _cards.Add(card);
            Grid.SetColumn(card.Card.Button, i * 2);
            Cards.Children.Add(card.Card.Button);
        }
        UpdateCards(false);
    }

    /// <summary>Shows a save error (raw reason, re-texted on a language change) under the cards, or hides it for null.</summary>
    internal void ShowError(string? reason)
    {
        _error = reason;
        DesignError.Text = reason is null ? "" : WindowText.SaveFailed(reason);
        DesignError.ToolTip = DesignError.Text.Length == 0 ? null : DesignError.Text;
        DesignError.Visibility = reason is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Shows a save error of the island design pick (raw reason) under its row, or hides it for null.</summary>
    internal void ShowIslandError(string? reason)
    {
        _islandError = reason;
        IslandDesignError.Text = reason is null ? "" : WindowText.SaveFailed(reason);
        IslandDesignError.ToolTip = IslandDesignError.Text.Length == 0 ? null : IslandDesignError.Text;
        IslandDesignError.Visibility = reason is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Shows a save error of the level panel's look (raw reason) on its row's heading line, or hides it for null.</summary>
    internal void ShowLevelError(string? reason)
    {
        _levelError = reason;
        LevelDesignError.Text = reason is null ? "" : WindowText.SaveFailed(reason);
        LevelDesignError.ToolTip = LevelDesignError.Text.Length == 0 ? null : LevelDesignError.Text;
        LevelDesignError.Visibility = reason is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Clears the page's save-error lines (the theme row's, the ambient card's, the designs', the island row's and the level panel's).</summary>
    internal void ClearErrors()
    {
        ShowThemeError(null);
        ShowAmbientError(null);
        ShowError(null);
        ShowIslandError(null);
        ShowLevelError(null);
    }

    /// <summary>The window-design cards (the render harness clicks them).</summary>
    public IReadOnlyList<Button> DesignCardButtons => _cards.Select(c => c.Card.Button).ToList();

    /// <summary>The pictures in the window-design cards, in the same order; none before <see cref="EnsureCards"/>.</summary>
    public IReadOnlyList<ImageSource?> DesignPictures => _cards.Select(c => c.Picture.Source).ToList();

    /// <summary>Raised after the three pictures were drawn: what drew them is garbage now (<see cref="IdleCollector"/>).</summary>
    internal event Action? MiniaturesDrawn;

    // Two cards can share a visible name (Turkish: window design Dosya, island design Dosya): the island's carry the group too.
    static string IslandCardName(string name) => WindowText.DesignCardName(WindowText.IslandSetting + ", " + name);

    static string LevelCardName(string name) => WindowText.DesignCardName(WindowText.LayoutLevel + ", " + name);

    /// <summary>The cards of the level panel's looks, in <see cref="LevelDesign"/>'s order (the render harness clicks them).</summary>
    public IReadOnlyList<Button> LevelCardButtons => _levelCards.Select(c => c.Card.Button).ToList();

    /// <summary>The live miniatures of those cards, in the same order.</summary>
    public IReadOnlyList<LevelPanel> LevelMiniatures => _levelCards.Select(c => c.Panel).ToList();

    /// <summary>The look whose card shows the check.</summary>
    public LevelDesign PickedLevelDesign => _levelDesign;

    /// <summary>The island-design cards, in the order Klasik, Şerit, Dosya, Kapsül (the render harness clicks them).</summary>
    public IReadOnlyList<Button> IslandCardButtons => _islandCards.Select(c => c.Card.Button).ToList();

    /// <summary>The live miniature pills of the island-design cards, in the same order.</summary>
    public IReadOnlyList<IslandPill> IslandMiniatures => _islandCards.Select(c => c.Pill).ToList();

    /// <summary>The island design whose card shows the red check.</summary>
    public IslandDesign PickedIslandDesign => _islandDesign;

    /// <summary>
    /// Re-texts the card names, their accessible names, the ambient card and the miniatures (header, stamp, badge...) in the active language
    /// and font.
    /// </summary>
    public void ApplyLanguage()
    {
        ShowThemeError(_themeError);
        ApplyAmbientText();
        ShowAmbientError(_ambientError);
        foreach (var card in _themeCards)
        {
            var themeName = WindowText.ThemeName(card.Theme);
            card.Label.Text = themeName;
            AutomationProperties.SetName(card.Card.Button, themeName);
        }
        ShowError(_error);
        ShowIslandError(_islandError);
        ShowLevelError(_levelError);
        SettingsView.SetLabel(ThemeLabel, WindowText.ThemeSetting);
        SettingsView.SetLabel(OutlastLabel, WindowText.OutlastDesigns);
        SettingsView.SetLabel(IslandLabel, WindowText.IslandSetting);
        SettingsView.SetLabel(LevelLabel, WindowText.LayoutLevel);
        // The miniatures' texts were built in the old language: the sample is built again and drawn at once.
        var sample = PreviewData.IslandSample();
        foreach (var card in _islandCards)
        {
            var islandName = WindowText.IslandDesignName(card.Design);
            card.Label.Text = islandName;
            AutomationProperties.SetName(card.Card.Button, IslandCardName(islandName));
            card.Pill.ApplyLanguage();
            card.Pill.Show(sample, false);
        }
        foreach (var card in _levelCards)
        {
            var levelName = WindowText.LevelDesignName(card.Design);
            card.Label.Text = levelName;
            AutomationProperties.SetName(card.Card.Button, LevelCardName(levelName));
        }
        _levelsDrawn = null;
        DrawLevels();
        foreach (var card in _cards)
        {
            var name = WindowText.DesignName(card.Design);
            card.Label.Text = name;
            AutomationProperties.SetName(card.Card.Button, WindowText.DesignCardName(name));
        }
        // The pictures follow at once while this is the picked page, else when it next shows (the language and the font are picked on Genel).
        _stale = _cards.Count > 0;
        if (_stale && Visibility == Visibility.Visible) DrawMiniatures();
    }

    /// <summary>
    /// Keeps the design shown and the pick of its cards (the cards are built by <see cref="EnsureCards"/>, and pick up a later call).
    /// <paramref name="pick"/> applies and saves a choice and returns an error text or null; an error is shown on the designs' heading
    /// line while the selection still moves.
    /// </summary>
    public void Bind(DesignId current, Func<DesignId, string?> pick)
    {
        _design = Designs.All.Contains(current) ? current : Designs.Default;
        _pick = pick;
        ShowError(null);
        UpdateCards(false);
    }

    /// <summary>
    /// Builds the island row: one card per <see cref="IslandDesign"/> with a live miniature pill of the same sample.
    /// <paramref name="pick"/> applies and saves a choice and returns an error text or null; an error is shown under the row
    /// while the selection still moves.
    /// </summary>
    public void BindIsland(IslandDesign current, Func<IslandDesign, string?> pick)
    {
        _islandDesign = current;
        _islandCards.Clear();
        IslandCards.Children.Clear();
        IslandCards.ColumnDefinitions.Clear();
        ShowIslandError(null);
        SettingsView.SetLabel(IslandLabel, WindowText.IslandSetting);
        var designs = Enum.GetValues<IslandDesign>();
        Columns(IslandCards, designs.Length);
        for (var i = 0; i < designs.Length; i++)
        {
            var design = designs[i];
            var entry = BuildIslandCard(design);
            entry.Card.Button.Click += (_, _) =>
            {
                if (design == _islandDesign) return;
                _islandDesign = design;
                UpdateIslandCards(true);
                ShowIslandError(pick(design));
            };
            _islandCards.Add(entry);
            Grid.SetColumn(entry.Card.Button, i * 2);
            IslandCards.Children.Add(entry.Card.Button);
        }
        UpdateIslandCards(false);
    }

    /// <summary>
    /// Builds the level panel's row: one card per <see cref="LevelDesign"/> with a miniature of the same sample. <paramref name="pick"/>
    /// applies and saves a choice and returns an error text or null, shown on the heading's line while the selection still moves.
    /// </summary>
    public void BindLevel(LevelDesign current, Func<LevelDesign, string?> pick)
    {
        _levelDesign = current;
        _levelCards.Clear();
        LevelCards.Children.Clear();
        LevelCards.ColumnDefinitions.Clear();
        ShowLevelError(null);
        SettingsView.SetLabel(LevelLabel, WindowText.LayoutLevel);
        var designs = Enum.GetValues<LevelDesign>();
        var view = _levelsDrawn = HudSamples.Level(_progress?.State, false);
        Columns(LevelCards, designs.Length);
        for (var i = 0; i < designs.Length; i++)
        {
            var design = designs[i];
            var panel = new LevelPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            panel.Show(view, design);
            var name = WindowText.LevelDesignName(design);
            var (card, label) = SceneCard(panel, name, LevelCardName(name), LevelSceneHeight);
            card.Button.Click += (_, _) =>
            {
                if (design == _levelDesign) return;
                _levelDesign = design;
                UpdateLevelCards(true);
                ShowLevelError(pick(design));
            };
            _levelCards.Add(new LevelCardEntry { Design = design, Card = card, Label = label, Panel = panel });
            Grid.SetColumn(card.Button, i * 2);
            LevelCards.Children.Add(card.Button);
        }
        UpdateLevelCards(false);
    }

    // Equal columns with a gap between them.
    static void Columns(Grid row, int count)
    {
        for (var i = 0; i < count; i++)
        {
            if (i > 0) row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }
    }

    // The island's own colours on a dark scene; the pill is a picture only (no morph, no keys), scaled down uniformly to the card.
    IslandCardEntry BuildIslandCard(IslandDesign design)
    {
        var pill = new IslandPill { Design = design, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        pill.ApplyLanguage();
        pill.Show(PreviewData.IslandSample(), false);
        var name = WindowText.IslandDesignName(design);
        var (card, label) = SceneCard(pill, name, IslandCardName(name));
        return new IslandCardEntry { Design = design, Card = card, Label = label, Pill = pill };
    }

    // A picker card: the element scaled down to a dark scene, its name under it.
    (PickCard Card, TextBlock Label) SceneCard(UIElement element, string name, string fullName, double height = IslandSceneHeight)
    {
        var scene = new Border
        {
            Background = (Brush)FindResource("SceneBack"),
            CornerRadius = new CornerRadius(6),
            Height = height,
            Child = new Viewbox { Child = element, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(8, 6, 8, 6) },
        };
        var picture = new PictureHost { Child = scene };
        var label = new TextBlock
        {
            Style = (Style)FindResource("BodyText"),
            Text = name,
            FontSize = 14,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var column = new StackPanel();
        column.Children.Add(picture);
        column.Children.Add(new Border { Height = 32, Child = label });
        var card = new PickCard(column, new Thickness(9, 9, 9, 0), PickLook.Of("DesignLook"));
        AutomationProperties.SetName(card.Button, fullName);
        return (card, label);
    }

    const double IslandSceneHeight = 72;
    // The level panel is higher than the island, most of all the ring.
    const double LevelSceneHeight = 96;

    void UpdateIslandCards(bool animate)
    {
        foreach (var card in _islandCards)
        {
            var picked = card.Design == _islandDesign;
            card.Card.SetPicked(picked, animate);
            card.Label.FontWeight = picked ? FontWeights.SemiBold : FontWeights.Medium;
            card.Label.Foreground = InkScale.Active.At(picked ? (byte)0xFF : (byte)0xC7);
        }
    }

    void UpdateLevelCards(bool animate)
    {
        foreach (var card in _levelCards)
        {
            var picked = card.Design == _levelDesign;
            card.Card.SetPicked(picked, animate);
            card.Label.FontWeight = picked ? FontWeights.SemiBold : FontWeights.Medium;
            card.Label.Foreground = InkScale.Active.At(picked ? (byte)0xFF : (byte)0xC7);
        }
    }

    // The theme's picture and its name, the card's only text (also its accessible name).
    ThemeCard BuildThemeCard(AppTheme theme)
    {
        var name = WindowText.ThemeName(theme);
        var label = new TextBlock
        {
            Style = (Style)FindResource("BodyText"),
            Text = name,
            FontSize = 16,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(14, 0, 4, 0),
        };
        var content = new Grid();
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        content.Children.Add(ThemePreview.Create(theme));
        Grid.SetColumn(label, 1);
        content.Children.Add(label);
        var card = new PickCard(content, new Thickness(7), PickLook.Of("DesignLook"));
        card.Button.Width = PageGlyphs.DrawsArt ? ThemeCardWidth : ThemeCardWideWidth;
        card.Button.Height = ThemeCardHeight;
        AutomationProperties.SetName(card.Button, name);
        return new ThemeCard { Theme = theme, Card = card, Label = label };
    }

    void UpdateThemeCards(bool animate)
    {
        foreach (var card in _themeCards)
        {
            var picked = card.Theme == _theme;
            card.Card.SetPicked(picked, animate);
            card.Label.FontWeight = picked ? FontWeights.SemiBold : FontWeights.Medium;
            card.Label.Foreground = InkScale.Active.At(picked ? (byte)0xFF : (byte)0xC7);
        }
    }

    // Draws every card's picture in the language and the font of now. The three views share the small art they load, and let it go together.
    void DrawMiniatures()
    {
        _stale = false;
        var art = new Art.MiniatureArt();
        foreach (var card in _cards) Draw(card, art);
        MiniaturesDrawn?.Invoke();
    }

    // The card's picture: a live view in its design, laid out in the card's own place (so it has the shell's fonts, text flow and rounding),
    // drawn into a bitmap and let go. A live view kept in the card would hold its elements and its art as long as the shell lives.
    static void Draw(DesignCard card, Art.MiniatureArt art)
    {
        var live = Art.Miniature(art, () => BuildLive(card.Design));
        var box = new Viewbox { Child = live, Width = MiniatureWidth, Height = MiniatureHeight };
        card.Host.Child = box;
        try
        {
            var size = new Size(MiniatureWidth, MiniatureHeight);
            box.Measure(size);
            box.Arrange(new Rect(size));
            box.UpdateLayout();
            // The view is as large as the page; the bitmap's resolution scales it down to the picture.
            var height = (int)Math.Round(PictureWidth * ShellFrame.PageHeight / ShellFrame.PageWidth);
            var bitmap = new RenderTargetBitmap(PictureWidth, height, 96.0 * PictureWidth / ShellFrame.PageWidth,
                96.0 * height / ShellFrame.PageHeight, PixelFormats.Pbgra32);
            bitmap.Render(live);
            card.Picture.Source = Art.AsDrawn(bitmap);
        }
        finally
        {
            card.Host.Child = card.Picture;
            box.Child = null;
            live.Release();
        }
    }

    // The live view of the sample trial in an Outlast design (drawn only on an Outlast shell), whatever theme a shell built since installed.
    static LiveView BuildLive(DesignId design)
    {
        var data = PreviewData.Miniature();
        var live = new LiveView(AppTheme.Outlast) { ListensToKeys = false, Focusable = false, IsHitTestVisible = false };
        live.Bind(data.Notes);
        live.SetDesign(design);
        live.Render(data.Content, data.State, data.Network, data.Now);
        return live;
    }

    DesignCard BuildCard(DesignId design)
    {
        var picture = new Image { Width = MiniatureWidth, Height = MiniatureHeight, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        var host = new PictureHost { Child = picture, HorizontalAlignment = HorizontalAlignment.Center };
        var name = WindowText.DesignName(design);
        var label = new TextBlock
        {
            Style = (Style)FindResource("BodyText"),
            Text = name,
            FontSize = 16,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var column = new StackPanel();
        column.Children.Add(host);
        column.Children.Add(new Border { Height = DesignLabelHeight, Child = label });

        var card = new PickCard(column, new Thickness(9, 9, 9, 0), PickLook.Of("DesignLook"));
        AutomationProperties.SetName(card.Button, WindowText.DesignCardName(name));
        return new DesignCard { Design = design, Card = card, Label = label, Host = host, Picture = picture };
    }

    void UpdateCards(bool animate)
    {
        foreach (var card in _cards)
        {
            var picked = card.Design == _design;
            card.Card.SetPicked(picked, animate);
            card.Label.FontWeight = picked ? FontWeights.SemiBold : FontWeights.Medium;
            card.Label.Foreground = InkScale.Active.At(picked ? (byte)0xFF : (byte)0xC7);
        }
    }
}
