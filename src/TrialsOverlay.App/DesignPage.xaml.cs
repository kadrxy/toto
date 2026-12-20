using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The Tasarım page: three live miniature cards that pick the Canlı durum design.</summary>
public partial class DesignPage : UserControl
{
    // Hosts a picker miniature: a picture only. Hidden from the accessibility tree (the card button carries the
    // name) and unreachable by any keyboard navigation, so its inner buttons can never be invoked.
    sealed class PictureHost : Decorator
    {
        public PictureHost()
        {
            Focusable = false;
            IsHitTestVisible = false;
            KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.None);
            KeyboardNavigation.SetControlTabNavigation(this, KeyboardNavigationMode.None);
            KeyboardNavigation.SetDirectionalNavigation(this, KeyboardNavigationMode.None);
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new HiddenPeer(this);

        sealed class HiddenPeer : FrameworkElementAutomationPeer
        {
            public HiddenPeer(FrameworkElement owner) : base(owner) { }
            protected override List<AutomationPeer>? GetChildrenCore() => null;
            protected override bool IsControlElementCore() => false;
            protected override bool IsContentElementCore() => false;
        }
    }

    // One entry per picker card.
    sealed class DesignCard
    {
        public required DesignId Design { get; init; }
        public required PickCard Card { get; init; }
        public required TextBlock Label { get; init; }
        public required LiveView Live { get; init; }
    }

    // One entry per island-design card: the card, its name and the live miniature pill.
    sealed class IslandCardEntry
    {
        public required IslandDesign Design { get; init; }
        public required PickCard Card { get; init; }
        public required TextBlock Label { get; init; }
        public required IslandPill Pill { get; init; }
    }

    static readonly Color CardBack = Color.FromArgb(0xE6, 0x17, 0x18, 0x1D);

    readonly List<DesignCard> _cards = new();
    readonly List<IslandCardEntry> _islandCards = new();
    DesignId _design = Designs.Default;
    IslandDesign _islandDesign = IslandDesign.Classic;
    string? _error;
    string? _islandError;

    public DesignPage()
    {
        InitializeComponent();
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

    /// <summary>Clears both save-error lines.</summary>
    internal void ClearErrors()
    {
        ShowError(null);
        ShowIslandError(null);
    }

    /// <summary>The window-design cards (the render harness clicks them).</summary>
    public IReadOnlyList<Button> DesignCardButtons => _cards.Select(c => c.Card.Button).ToList();

    // Two cards can share a visible name (Turkish: window design Dosya, island design Dosya): the island's carry the group too.
    static string IslandCardName(string name) => WindowText.DesignCardName(WindowText.IslandSetting + ", " + name);

    /// <summary>The island-design cards, in the order Klasik, Şerit, Dosya, Kapsül (the render harness clicks them).</summary>
    public IReadOnlyList<Button> IslandCardButtons => _islandCards.Select(c => c.Card.Button).ToList();

    /// <summary>The live miniature pills of the island-design cards, in the same order.</summary>
    public IReadOnlyList<IslandPill> IslandMiniatures => _islandCards.Select(c => c.Pill).ToList();

    /// <summary>The island design whose card shows the red check.</summary>
    public IslandDesign PickedIslandDesign => _islandDesign;

    /// <summary>
    /// Re-texts the card names, their accessible names and the miniatures (header, stamp, badge...) in the active language.
    /// </summary>
    public void ApplyLanguage()
    {
        ShowError(_error);
        ShowIslandError(_islandError);
        SettingsView.SetLabel(IslandLabel, WindowText.IslandSetting);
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
        foreach (var card in _cards)
        {
            var name = WindowText.DesignName(card.Design);
            card.Label.Text = name;
            AutomationProperties.SetName(card.Card.Button, WindowText.DesignCardName(name));
            card.Live.ApplyLanguage();
        }
    }

    /// <summary>
    /// Builds the cards. <paramref name="pick"/> applies and saves a choice and returns an error text or null; an error
    /// is shown under the cards while the selection still moves.
    /// </summary>
    public void Bind(DesignId current, Func<DesignId, string?> pick)
    {
        _design = Designs.All.Contains(current) ? current : Designs.Default;
        _cards.Clear();
        Cards.Children.Clear();
        Cards.ColumnDefinitions.Clear();
        ShowError(null);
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
                var error = pick(design);
                ShowError(error);
            };
            _cards.Add(card);
            Grid.SetColumn(card.Card.Button, i * 2);
            Cards.Children.Add(card.Card.Button);
        }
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
        for (var i = 0; i < designs.Length; i++)
        {
            if (i > 0) IslandCards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            IslandCards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }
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

    // The island's own colours on a dark scene; the pill is a picture only (no morph, no keys), scaled down uniformly to the card.
    IslandCardEntry BuildIslandCard(IslandDesign design)
    {
        var pill = new IslandPill { Design = design, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        pill.ApplyLanguage();
        pill.Show(PreviewData.IslandSample(), false);
        var scene = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x1C, 0x1F, 0x24)),
            CornerRadius = new CornerRadius(6),
            Height = IslandSceneHeight,
            Child = new Viewbox { Child = pill, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(8, 6, 8, 6) },
        };
        var picture = new PictureHost { Child = scene };
        var name = WindowText.IslandDesignName(design);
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
        var card = new PickCard(column, new Thickness(9, 9, 9, 0), 10, CardBack, CardBack, CardBack, 0.8);
        AutomationProperties.SetName(card.Button, IslandCardName(name));
        return new IslandCardEntry { Design = design, Card = card, Label = label, Pill = pill };
    }

    const double IslandSceneHeight = 72;

    void UpdateIslandCards(bool animate)
    {
        foreach (var card in _islandCards)
        {
            var picked = card.Design == _islandDesign;
            card.Card.SetPicked(picked, animate);
            card.Label.FontWeight = picked ? FontWeights.SemiBold : FontWeights.Medium;
            card.Label.Foreground = picked ? Brushes.White : new SolidColorBrush(Color.FromArgb(0xC7, 0xFF, 0xFF, 0xFF));
        }
    }

    DesignCard BuildCard(DesignId design)
    {
        var data = PreviewData.Miniature();
        var live = new LiveView { ListensToKeys = false, Focusable = false, IsHitTestVisible = false };
        live.Bind(data.Store);
        live.SetDesign(design);
        live.Render(data.Content, data.State, data.Network, data.Now);
        var picture = new PictureHost
        {
            Child = new Viewbox { Child = live, Width = 296, Height = 296 * 684.0 / 1120.0 },
            HorizontalAlignment = HorizontalAlignment.Center,
        };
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
        column.Children.Add(picture);
        column.Children.Add(new Border { Height = 50, Child = label });

        var card = new PickCard(column, new Thickness(9, 9, 9, 0), 10, CardBack, CardBack, CardBack, 0.8);
        AutomationProperties.SetName(card.Button, WindowText.DesignCardName(name));
        return new DesignCard { Design = design, Card = card, Label = label, Live = live };
    }

    void UpdateCards(bool animate)
    {
        foreach (var card in _cards)
        {
            var picked = card.Design == _design;
            card.Card.SetPicked(picked, animate);
            card.Label.FontWeight = picked ? FontWeights.SemiBold : FontWeights.Medium;
            card.Label.Foreground = picked ? Brushes.White : new SolidColorBrush(Color.FromArgb(0xC7, 0xFF, 0xFF, 0xFF));
        }
    }
}
