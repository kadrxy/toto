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

    static readonly Color CardBack = Color.FromArgb(0xE6, 0x17, 0x18, 0x1D);

    readonly List<DesignCard> _cards = new();
    DesignId _design = Designs.Default;
    string? _error;

    public DesignPage()
    {
        InitializeComponent();
    }

    /// <summary>Shows a save error (raw reason, re-texted on a language change) under the cards, or hides it for null.</summary>
    internal void ShowError(string? reason)
    {
        _error = reason;
        DesignError.Text = reason is null ? "" : WindowText.SaveFailed(reason);
        DesignError.Visibility = reason is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>
    /// Re-texts the card names, their accessible names and the miniatures (header, stamp, badge...) in the active language.
    /// </summary>
    public void ApplyLanguage()
    {
        ShowError(_error);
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
