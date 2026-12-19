using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The Genel page: the language grid (5 x 2), the two cursor cards, the Yüzen ada switch and the account row.</summary>
public partial class GeneralPage : UserControl
{
    static readonly Color CardBack = Color.FromArgb(0xE8, 0x16, 0x17, 0x1C);
    static readonly Color CardHover = Color.FromArgb(0xF0, 0x20, 0x21, 0x28);
    static readonly Color CardPicked = Color.FromArgb(0xE8, 0x24, 0x1A, 0x1F);

    sealed record LanguageCard(string Id, PickCard Card, TextBlock Text);

    sealed record CursorCard(CursorChoice Choice, PickCard Card, TextBlock Text);

    // The page is as compact as it needs to be for the island card and the account row to show under the cursor cards in the
    // 1120 x 720 window.
    const double LanguageHeight = 50;
    const double TileHeight = 106;

    readonly List<LanguageCard> _languages = new();
    readonly List<CursorCard> _cursors = new();
    string? _languageError, _cursorError, _islandError, _account;
    bool _binding;

    public event Action? SignOutRequested;

    public GeneralPage()
    {
        InitializeComponent();
        IslandSwitch.FlowDirection = FlowDirection.LeftToRight;
        IslandSwitchHost.Child = IslandSwitch;
        ApplyLanguage();
    }

    /// <summary>The Yüzen ada switch (on: the floating island may show over the game).</summary>
    public ToggleSwitch IslandSwitch { get; } = new();

    /// <summary>The card that holds the Yüzen ada label, its hint and the switch.</summary>
    public Border IslandCard => IslandCardBorder;

    /// <summary>Shows the three save errors (raw reasons, re-texted on a language change) under their sections; null hides one.</summary>
    internal void ShowErrors(string? language, string? cursor, string? island)
    {
        _languageError = language;
        _cursorError = cursor;
        _islandError = island;
        LanguageError.Text = language is null ? "" : WindowText.SaveFailed(language);
        LanguageError.Visibility = language is null ? Visibility.Collapsed : Visibility.Visible;
        CursorError.Text = cursor is null ? "" : WindowText.SaveFailed(cursor);
        CursorError.Visibility = cursor is null ? Visibility.Collapsed : Visibility.Visible;
        IslandError.Text = island is null ? "" : WindowText.SaveFailed(island);
        IslandError.Visibility = island is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Shows the account row ("Hesap: name" and Çıkış yap) for a signed-in name; null hides it.</summary>
    public void SetAccount(string? name)
    {
        _account = name;
        ApplyAccount();
    }

    void ApplyAccount()
    {
        AccountRow.Visibility = _account is null ? Visibility.Collapsed : Visibility.Visible;
        if (_account is null) return;
        AccountText.Text = WindowText.AccountLine(_account);
        SignOutButton.Content = WindowText.SignOut;
        AutomationProperties.SetName(SignOutButton, WindowText.SignOut);
    }

    void OnSignOut(object sender, RoutedEventArgs e) => SignOutRequested?.Invoke();

    /// <summary>Re-texts the section labels and the cursor cards in the active language.</summary>
    public void ApplyLanguage()
    {
        ShowErrors(_languageError, _cursorError, _islandError);
        SettingsView.SetLabel(LanguageLabel, WindowText.SectionLanguage);
        SettingsView.SetLabel(CursorLabel, WindowText.SectionCursor);
        IslandLabel.Text = WindowText.IslandSetting;
        IslandHint.Text = WindowText.IslandHint;
        AutomationProperties.SetName(IslandSwitch, WindowText.IslandSetting);
        ApplyAccount();
        foreach (var card in _cursors)
        {
            var name = card.Choice == CursorChoice.Game ? WindowText.CursorGame : WindowText.CursorSystem;
            card.Text.Text = name;
            AutomationProperties.SetName(card.Card.Button, name);
        }
    }

    /// <summary>
    /// Builds the cards and sets the island switch. Each callback applies and saves a pick and returns a save error or null; the
    /// pick shows at once either way, and an error shows under its section until the next successful pick.
    /// </summary>
    public void Bind(string language, CursorChoice cursor, bool island, Func<string, string?> pickLanguage,
        Func<CursorChoice, string?> pickCursor, Func<bool, string?> pickIsland)
    {
        ShowErrors(null, null, null);
        BuildLanguages(Locales.Canonical(language) ?? Locales.English, pickLanguage);
        BuildCursors(cursor, pickCursor);
        BindIsland(island, pickIsland);
    }

    Action? _unbindIsland;

    // The switch follows the setting without calling the save; a toggle (click, Space, the accessible toggle) saves it.
    void BindIsland(bool island, Func<bool, string?> pick)
    {
        _unbindIsland?.Invoke();
        _binding = true;
        IslandSwitch.IsChecked = island;
        _binding = false;
        void Toggled(object sender, RoutedEventArgs e)
        {
            if (_binding) return;
            ShowErrors(_languageError, _cursorError, pick(IslandSwitch.IsChecked == true));
        }
        IslandSwitch.Checked += Toggled;
        IslandSwitch.Unchecked += Toggled;
        _unbindIsland = () =>
        {
            IslandSwitch.Checked -= Toggled;
            IslandSwitch.Unchecked -= Toggled;
        };
    }

    void BuildLanguages(string current, Func<string, string?> pick)
    {
        _languages.Clear();
        LanguageGrid.Children.Clear();
        LanguageGrid.ColumnDefinitions.Clear();
        LanguageGrid.RowDefinitions.Clear();
        for (var c = 0; c < 5; c++)
        {
            if (c > 0) LanguageGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            LanguageGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }
        LanguageGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(LanguageHeight) });
        LanguageGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
        LanguageGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(LanguageHeight) });

        for (var i = 0; i < Locales.All.Count; i++)
        {
            var id = Locales.All[i];
            var name = Locales.NativeName(id);
            var text = new TextBlock
            {
                Text = name,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                FlowDirection = Locales.Culture(id).TextInfo.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            };
            text.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
            var card = new PickCard(text, new Thickness(0), 8, CardBack, CardHover, CardPicked, 1);
            card.Button.Height = LanguageHeight;
            AutomationProperties.SetName(card.Button, name);
            var entry = new LanguageCard(id, card, text);
            card.Button.Click += (_, _) =>
            {
                if (card.Picked) return;
                SelectLanguage(id, true);
                var error = pick(id);
                ShowErrors(error, _cursorError, _islandError);
            };
            Grid.SetColumn(card.Button, i % 5 * 2);
            Grid.SetRow(card.Button, i / 5 * 2);
            LanguageGrid.Children.Add(card.Button);
            _languages.Add(entry);
        }
        SelectLanguage(current, false);
    }

    void SelectLanguage(string id, bool animate)
    {
        foreach (var entry in _languages)
        {
            var picked = entry.Id == id;
            entry.Card.SetPicked(picked, animate);
            entry.Text.Foreground = picked ? Brushes.White : new SolidColorBrush(Color.FromArgb(0xD6, 0xFF, 0xFF, 0xFF));
        }
    }

    void BuildCursors(CursorChoice current, Func<CursorChoice, string?> pick)
    {
        _cursors.Clear();
        CursorGrid.Children.Clear();
        CursorGrid.ColumnDefinitions.Clear();
        CursorGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        CursorGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        CursorGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var choices = new[] { CursorChoice.Game, CursorChoice.System };
        for (var i = 0; i < choices.Length; i++)
        {
            var choice = choices[i];
            var name = choice == CursorChoice.Game ? WindowText.CursorGame : WindowText.CursorSystem;
            var label = new TextBlock
            {
                Text = name,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            label.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
            // Language text ("مؤشر Windows"): it reads in the language's direction; centred, so it does not move.
            label.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
            var column = new StackPanel();
            column.Children.Add(BuildTile(choice));
            column.Children.Add(new Border { Height = 40, Child = label });
            var card = new PickCard(column, new Thickness(7, 7, 7, 0), 10, CardBack, CardBack, CardBack, 1);
            AutomationProperties.SetName(card.Button, name);
            card.Button.Click += (_, _) =>
            {
                if (card.Picked) return;
                SelectCursor(choice, true);
                var error = pick(choice);
                ShowErrors(_languageError, error, _islandError);
            };
            Grid.SetColumn(card.Button, i * 2);
            CursorGrid.Children.Add(card.Button);
            _cursors.Add(new CursorCard(choice, card, label));
        }
        SelectCursor(current, false);
    }

    void SelectCursor(CursorChoice choice, bool animate)
    {
        foreach (var entry in _cursors)
        {
            var picked = entry.Choice == choice;
            entry.Card.SetPicked(picked, animate);
            entry.Text.Foreground = picked ? Brushes.White : new SolidColorBrush(Color.FromArgb(0xD6, 0xFF, 0xFF, 0xFF));
        }
    }

    // The 106 px tile: a dark radial with the game's grain, and the cursor drawn large in the middle.
    static UIElement BuildTile(CursorChoice choice)
    {
        var inner = new Grid();
        if (Art.Image(ArtNames.Grain) is { } grain)
            inner.Children.Add(new Image { Source = grain, Stretch = Stretch.UniformToFill, Opacity = 0.22, IsHitTestVisible = false });
        if (choice == CursorChoice.Game)
        {
            if (Art.Image(ArtNames.Cursor) is { } cursor)
                inner.Children.Add(new Image
                {
                    Source = cursor,
                    Width = 88,
                    Height = 88,
                    Stretch = Stretch.Uniform,
                    Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 8, ShadowDepth = 6, Direction = 270, Opacity = 0.7 },
                });
        }
        else
        {
            // The Windows arrow, drawn as the 13 x 21 vector it was designed on and shown at 35 x 56.
            var arrow = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M1,1 L1,17.2 L4.8,13.6 L7.6,19.8 L10.3,18.6 L7.5,12.6 L12.6,12.6 Z"),
                Fill = Brushes.White,
                Stroke = Brushes.Black,
                StrokeThickness = 0.9,
                StrokeLineJoin = PenLineJoin.Miter,
            };
            var canvas = new Canvas { Width = 13, Height = 21 };
            canvas.Children.Add(arrow);
            inner.Children.Add(new Viewbox
            {
                Width = 35,
                Height = 56,
                Child = canvas,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 8, ShadowDepth = 6, Direction = 270, Opacity = 0.7 },
            });
        }
        var tile = new Border
        {
            Height = TileHeight,
            CornerRadius = new CornerRadius(6),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x0D, 0xFF, 0xFF, 0xFF)),
            BorderThickness = new Thickness(1),
            Background = new RadialGradientBrush
            {
                Center = new Point(0.5, 0.45),
                GradientOrigin = new Point(0.5, 0.45),
                RadiusX = 0.6,
                RadiusY = 0.75,
                GradientStops =
                {
                    new GradientStop(Color.FromRgb(0x2B, 0x2D, 0x34), 0),
                    new GradientStop(Color.FromRgb(0x12, 0x13, 0x17), 0.75),
                    new GradientStop(Color.FromRgb(0x12, 0x13, 0x17), 1),
                },
            },
            Child = inner,
        };
        // The grain must not square off the rounded corners.
        tile.SizeChanged += (_, e) => inner.Clip = new RectangleGeometry(new Rect(0, 0, Math.Max(0, e.NewSize.Width - 2), Math.Max(0, e.NewSize.Height - 2)), 5, 5);
        return tile;
    }
}
