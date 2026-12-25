using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The Genel page: the language grid (5 x 2), the two cursor cards, the Yüzen ada switch, the account row, the interface size row,
/// the font row, the Kapatınca arka planda çalışsın switch and the Windows açılınca başlasın switch.
/// </summary>
public partial class GeneralPage : UserControl
{
    // One card of a row: the choice it stands for, the card and its label.
    sealed record Card<T>(T Choice, PickCard Pick, TextBlock Text);

    // The page is as compact as it needs to be for the island card and the account row to show under the cursor cards in the
    // 1184 x 720 window.
    const double LanguageHeight = 50;
    const double TileHeight = 52;
    const double ScaleHeight = 44;

    readonly List<Card<string>> _languages = new();
    readonly List<Card<CursorChoice>> _cursors = new();
    readonly List<Card<UiScale>> _scales = new();
    readonly List<Card<FontChoice>> _fonts = new();
    string? _scaleError, _fontError, _backgroundError, _startupError;
    string? _languageError, _cursorError, _islandError, _account;
    bool _profileBusy;
    // Which refusal the profile error shows (null: none), so a language switch re-texts it.
    ProfileProblem? _profileProblem;

    public event Action? SignOutRequested;

    /// <summary>Raised by Kaydet (or Enter in the field) with the field's text as typed; <see cref="OnlineFlow.ReadProfileInput"/> reads it.</summary>
    public event Action<string>? ProfileSaveRequested;

    /// <summary>Raised by Temizle: the saved profile link is to be removed.</summary>
    public event Action? ProfileClearRequested;

    public GeneralPage()
    {
        InitializeComponent();
        IslandSwitch.FlowDirection = FlowDirection.LeftToRight;
        IslandSwitchHost.Child = IslandSwitch;
        BackgroundSwitch.FlowDirection = FlowDirection.LeftToRight;
        BackgroundSwitchHost.Child = BackgroundSwitch;
        StartupSwitch.FlowDirection = FlowDirection.LeftToRight;
        StartupSwitchHost.Child = StartupSwitch;
        // Modern: the island's switch and the account's buttons end where the other switch cards' switches do (their 16 px padding);
        // Outlast keeps its 14.
        if (!PageGlyphs.DrawsArt)
        {
            IslandCardRow.Margin = new Thickness(16, 8, 16, 8);
            AccountHead.Margin = new Thickness(16, 0, 16, 0);
            ProfileRow.Margin = new Thickness(ProfileRow.Margin.Left, ProfileRow.Margin.Top, 16, ProfileRow.Margin.Bottom);
        }
        ApplyLanguage();
    }

    /// <summary>The Yüzen ada switch (on: the floating island may show over the game).</summary>
    public ToggleSwitch IslandSwitch { get; } = new();

    /// <summary>The card that holds the Yüzen ada label, its hint and the switch.</summary>
    public Border IslandCard => IslandCardBorder;

    /// <summary>The Kapatınca arka planda çalışsın switch (on: closing the window keeps the app running behind its tray icon).</summary>
    public ToggleSwitch BackgroundSwitch { get; } = new();

    /// <summary>The card that holds the background label and its switch.</summary>
    public Border BackgroundCard => BackgroundCardBorder;

    /// <summary>The Windows açılınca başlasın switch (on: signing in to Windows starts the app hidden in the tray).</summary>
    public ToggleSwitch StartupSwitch { get; } = new();

    /// <summary>The card that holds the startup label and its switch.</summary>
    public Border StartupCard => StartupCardBorder;

    /// <summary>Shows the three save errors (raw reasons, re-texted on a language change) under their sections; null hides one.</summary>
    internal void ShowErrors(string? language, string? cursor, string? island)
    {
        _languageError = language;
        _cursorError = cursor;
        _islandError = island;
        ShowError(LanguageError, language);
        ShowError(CursorError, cursor);
        ShowError(IslandError, island);
    }

    /// <summary>The interface size the row shows as picked (the render harness reads it), null before <see cref="BindScale"/>.</summary>
    public UiScale? PickedScale => _scales.FirstOrDefault(card => card.Pick.Picked)?.Choice;

    /// <summary>The interface size cards, Otomatik first and then 50 to 150 percent (the render harness clicks them).</summary>
    public IReadOnlyList<Button> ScaleCardButtons => _scales.Select(card => card.Pick.Button).ToList();

    /// <summary>The font cards in <see cref="FontChoices.All"/>'s order (the render harness clicks them).</summary>
    public IReadOnlyList<Button> FontCardButtons => _fonts.Select(card => card.Pick.Button).ToList();

    /// <summary>
    /// Shows the pick errors (raw reasons, re-texted on a language change) of the interface size row and the font row; null hides
    /// one.
    /// </summary>
    internal void ShowPickErrors(string? scale, string? font)
    {
        _scaleError = scale;
        _fontError = font;
        ShowError(ScaleError, scale);
        ShowError(FontError, font);
    }

    /// <summary>Shows the background switch's save error under its card (the raw reason, re-texted on a language change); null hides it.</summary>
    internal void ShowBackgroundError(string? reason)
    {
        _backgroundError = reason;
        ShowError(BackgroundError, reason);
    }

    /// <summary>Shows the startup switch's error under its card (the raw reason, re-texted on a language change); null hides it.</summary>
    internal void ShowStartupError(string? reason)
    {
        _startupError = reason;
        ShowError(StartupError, reason);
    }

    // A save error line: the reason in the active language, or hidden for null.
    static void ShowError(TextBlock line, string? reason)
    {
        line.Text = reason is null ? "" : WindowText.SaveFailed(reason);
        line.Visibility = reason is null ? Visibility.Collapsed : Visibility.Visible;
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
        ProfileHint.Text = WindowText.ProfileLabel;
        AutomationProperties.SetName(ProfileBox, WindowText.ProfileLabel);
        ProfileSaveButton.Content = WindowText.Save;
        AutomationProperties.SetName(ProfileSaveButton, WindowText.Save);
        ProfileClearButton.Content = WindowText.Clear;
        AutomationProperties.SetName(ProfileClearButton, WindowText.Clear);
        if (_profileProblem is { } problem) ProfileError.Text = ProfileProblemText(problem);
    }

    void OnSignOut(object sender, RoutedEventArgs e) => SignOutRequested?.Invoke();

    /// <summary>Puts the saved profile link in the field (null or empty: the field is empty) and hides the error.</summary>
    public void ShowProfile(string? link)
    {
        ProfileBox.Text = link ?? "";
        ShowProfileError(null);
    }

    /// <summary>Shows the problem as one red line under the field, in the language shown now (a language switch re-texts it); null hides it.</summary>
    public void ShowProfileError(ProfileProblem? problem)
    {
        _profileProblem = problem;
        ProfileError.Text = problem is { } shown ? ProfileProblemText(shown) : "";
        ProfileError.Visibility = problem is null ? Visibility.Collapsed : Visibility.Visible;
    }

    static string ProfileProblemText(ProfileProblem problem) => problem == ProfileProblem.Invalid ? WindowText.ProfileInvalid : WindowText.AccessOffline;

    /// <summary>While a save runs the field and both buttons are off, and a second Kaydet is ignored.</summary>
    public void SetProfileBusy(bool busy)
    {
        _profileBusy = busy;
        // Read-only, not disabled: the field keeps the keyboard focus, so a refused Enter is corrected by typing on.
        ProfileBox.IsReadOnly = busy;
        ProfileSaveButton.IsEnabled = !busy;
        ProfileClearButton.IsEnabled = !busy;
    }

    void OnProfileTextChanged(object sender, TextChangedEventArgs e) =>
        ProfileHint.Visibility = ProfileBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    void OnProfileKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Enter) return;
        e.Handled = true;
        OnProfileSave(sender, e);
    }

    void OnProfileSave(object sender, RoutedEventArgs e)
    {
        if (_profileBusy) return;
        ProfileSaveRequested?.Invoke(ProfileBox.Text);
    }

    void OnProfileClear(object sender, RoutedEventArgs e)
    {
        if (_profileBusy) return;
        ProfileClearRequested?.Invoke();
    }

    /// <summary>Re-texts the section labels, the error lines and the cursor and interface size cards in the active language.</summary>
    public void ApplyLanguage()
    {
        ShowErrors(_languageError, _cursorError, _islandError);
        SettingsView.SetLabel(LanguageLabel, WindowText.SectionLanguage);
        SettingsView.SetLabel(CursorLabel, WindowText.SectionCursor);
        SettingsView.SetLabel(ScaleLabel, WindowText.ScaleSetting);
        SettingsView.SetLabel(FontLabel, WindowText.FontSetting);
        ShowPickErrors(_scaleError, _fontError);
        foreach (var card in _scales)
        {
            var name = UiScales.Label(card.Choice, Strings.Current.Language);
            card.Text.Text = name;
            AutomationProperties.SetName(card.Pick.Button, name);
        }
        IslandLabel.Text = WindowText.IslandSetting;
        IslandHint.Text = WindowText.IslandHint;
        AutomationProperties.SetName(IslandSwitch, WindowText.IslandSetting);
        BackgroundLabel.Text = WindowText.BackgroundSetting;
        AutomationProperties.SetName(BackgroundSwitch, WindowText.BackgroundSetting);
        ShowBackgroundError(_backgroundError);
        StartupLabel.Text = WindowText.StartupSetting;
        AutomationProperties.SetName(StartupSwitch, WindowText.StartupSetting);
        ShowStartupError(_startupError);
        ApplyAccount();
        foreach (var card in _cursors)
        {
            var name = card.Choice == CursorChoice.Game ? WindowText.CursorGame : WindowText.CursorSystem;
            card.Text.Text = name;
            AutomationProperties.SetName(card.Pick.Button, name);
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
        BuildRow(LanguageGrid, _languages, Locales.All, 5, LanguageHeight, LanguageText, id =>
        {
            var error = pickLanguage(id);
            ShowErrors(error, _cursorError, _islandError);
        });
        Select(_languages, Locales.Canonical(language) ?? Locales.English, false);
        BuildCursors(cursor, pickCursor);
        BindIsland(island, pickIsland);
    }

    /// <summary>
    /// Builds the interface size cards (Otomatik and the five percents in one row) with <paramref name="current"/> picked.
    /// A click on another card selects it and calls <paramref name="pick"/>, which applies and saves it and returns a save error or null.
    /// </summary>
    public void BindScale(UiScale current, Func<UiScale, string?> pick)
    {
        ShowPickErrors(null, _fontError);
        var choices = new[] { UiScale.Auto }.Concat(UiScales.Percents).ToList();
        BuildRow(ScaleGrid, _scales, choices, choices.Count, ScaleHeight, ScaleText, choice =>
        {
            // The pick first: a save that works clears every error line, which the scale line must not bring back.
            var error = pick(choice);
            ShowPickErrors(error, _fontError);
        });
        Select(_scales, current, false);
    }

    /// <summary>Moves the selection to <paramref name="scale"/> without calling the pick (a shortcut changed it), and shows its save error or hides it.</summary>
    public void ShowScale(UiScale scale, string? error)
    {
        Select(_scales, scale, true);
        ShowPickErrors(error, _fontError);
    }

    /// <summary>
    /// Builds the font cards (the five faces of <see cref="FontChoices.All"/> in one row, each name written in its own face) with
    /// <paramref name="current"/> picked. A click on another card selects it and calls <paramref name="pick"/>, which applies and saves
    /// it and returns a save error or null.
    /// </summary>
    public void BindFont(FontChoice current, Func<FontChoice, string?> pick)
    {
        ShowPickErrors(_scaleError, null);
        BuildRow(FontGrid, _fonts, FontChoices.All, FontChoices.All.Count, ScaleHeight, FontText, choice =>
        {
            var error = pick(choice);
            ShowPickErrors(_scaleError, error);
        });
        Select(_fonts, current, false);
    }

    // A card's label: 15 px SemiBold, centred (the row picks its font and direction).
    static TextBlock Label(string text) => new()
    {
        Text = text,
        FontSize = 15,
        FontWeight = FontWeights.SemiBold,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    // A language's own name, in its own direction.
    static TextBlock LanguageText(string id)
    {
        var text = Label(Locales.NativeName(id));
        text.FlowDirection = Locales.Culture(id).TextInfo.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        text.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        return text;
    }

    static TextBlock ScaleText(UiScale choice)
    {
        var text = Label(UiScales.Label(choice, Strings.Current.Language));
        text.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        // Language text (Otomatik): it reads in the language's direction; centred, so it does not move.
        text.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
        return text;
    }

    // A face's name in the face itself, at its width-match factor; a name is data, so it reads left to right in every language.
    static TextBlock FontText(FontChoice choice)
    {
        var text = Label(FontChoices.Family(choice));
        text.FontFamily = Art.ChoiceFont(choice);
        text.FlowDirection = FlowDirection.LeftToRight;
        return text;
    }

    // Fills <grid> with one text card per choice, <columns> to a line with 12 px gaps, each <height> high, its label made by <label>.
    // A click on a card that is not picked selects it and calls <clicked>.
    static void BuildRow<T>(Grid grid, List<Card<T>> cards, IReadOnlyList<T> choices, int columns, double height, Func<T, TextBlock> label,
        Action<T> clicked)
    {
        cards.Clear();
        grid.Children.Clear();
        grid.ColumnDefinitions.Clear();
        grid.RowDefinitions.Clear();
        for (var c = 0; c < columns; c++)
        {
            if (c > 0) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }
        for (var r = 0; r < (choices.Count + columns - 1) / columns; r++)
        {
            if (r > 0) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(height) });
        }
        for (var i = 0; i < choices.Count; i++)
        {
            var choice = choices[i];
            var text = label(choice);
            var card = new PickCard(text, new Thickness(0), PickLook.Of("ChoiceLook"));
            card.Button.Height = height;
            AutomationProperties.SetName(card.Button, text.Text);
            card.Button.Click += (_, _) =>
            {
                if (card.Picked) return;
                Select(cards, choice, true);
                clicked(choice);
            };
            Grid.SetColumn(card.Button, i % columns * 2);
            Grid.SetRow(card.Button, i / columns * 2);
            grid.Children.Add(card.Button);
            cards.Add(new Card<T>(choice, card, text));
        }
    }

    // Picks the card of <choice> (its label in full ink) and unpicks the others.
    static void Select<T>(List<Card<T>> cards, T choice, bool animate)
    {
        foreach (var card in cards)
        {
            var picked = EqualityComparer<T>.Default.Equals(card.Choice, choice);
            card.Pick.SetPicked(picked, animate);
            card.Text.Foreground = InkScale.Active.At(picked ? (byte)0xFF : (byte)0xD6);
        }
    }

    // The switch follows the setting without calling the save; a toggle (click, Space, the accessible toggle) saves it. The other two errors
    // are read after the pick: a pick that saved has hidden them (ShellSetup), and they must not come back.
    void BindIsland(bool island, Func<bool, string?> pick)
    {
        IslandSwitch.Bind(island, on =>
        {
            var error = pick(on);
            ShowErrors(_languageError, _cursorError, error);
        });
    }

    /// <summary>
    /// Sets the background switch to <paramref name="on"/> without calling <paramref name="pick"/> and hides its error line; a toggle (click,
    /// Space, the accessible toggle) calls <paramref name="pick"/>, which applies and saves it and returns a save error or null, shown under
    /// the card. A later bind replaces the pick.
    /// </summary>
    public void BindBackground(bool on, Func<bool, string?> pick)
    {
        ShowBackgroundError(null);
        BackgroundSwitch.Bind(on, now => ShowBackgroundError(pick(now)));
    }

    /// <summary>
    /// Sets the startup switch to <paramref name="on"/> without calling <paramref name="pick"/> and hides its error line; a toggle calls
    /// <paramref name="pick"/>, which saves it and writes or removes the Run value and returns an error or null, shown under the card. A later
    /// bind replaces the pick.
    /// </summary>
    public void BindStartup(bool on, Func<bool, string?> pick)
    {
        ShowStartupError(null);
        StartupSwitch.Bind(on, now => ShowStartupError(pick(now)));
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
            var label = Label(name);
            label.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
            // Language text ("مؤشر Windows"): it reads in the language's direction; centred, so it does not move.
            label.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
            var column = new StackPanel();
            column.Children.Add(BuildTile(choice));
            column.Children.Add(new Border { Height = 34, Child = label });
            var card = new PickCard(column, new Thickness(7, 7, 7, 0), PickLook.Of("CursorLook"));
            AutomationProperties.SetName(card.Button, name);
            card.Button.Click += (_, _) =>
            {
                if (card.Picked) return;
                Select(_cursors, choice, true);
                var error = pick(choice);
                ShowErrors(_languageError, error, _islandError);
            };
            Grid.SetColumn(card.Button, i * 2);
            CursorGrid.Children.Add(card.Button);
            _cursors.Add(new Card<CursorChoice>(choice, card, label));
        }
        Select(_cursors, current, false);
    }

    // A cursor choice's tile (the theme's CursorTile), TileHeight tall (low enough for the profile row to fit under the account row in the
    // 720 px window), and the cursor drawn large in the middle; where the theme draws page art, the game's grain under it and its shadow.
    static UIElement BuildTile(CursorChoice choice)
    {
        var art = PageGlyphs.DrawsArt;
        var inner = new Grid();
        if (art && Art.Image(ArtNames.Grain, ArtWidths.Tile) is { } grain)
            inner.Children.Add(new Image { Source = grain, Stretch = Stretch.UniformToFill, Opacity = 0.22, IsHitTestVisible = false });
        if (choice == CursorChoice.Game)
        {
            if (Art.Image(ArtNames.Cursor) is { } cursor)
                inner.Children.Add(new Image
                {
                    Source = cursor,
                    Width = 48,
                    Height = 48,
                    Stretch = Stretch.Uniform,
                    Effect = art ? CursorShadow() : null,
                });
        }
        else
        {
            // The Windows arrow, drawn as the 13 x 21 vector it was designed on and shown at 26 x 42.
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
                Width = 26,
                Height = 42,
                Child = canvas,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = art ? CursorShadow() : null,
            });
        }
        var tile = new Border
        {
            Height = TileHeight,
            Style = (Style)Application.Current.FindResource("CursorTile"),
            Child = inner,
        };
        // The grain must not square off the rounded corners (inside the 1 px border).
        var corner = tile.CornerRadius.TopLeft - 1;
        tile.SizeChanged += (_, e) => inner.Clip = new RectangleGeometry(new Rect(0, 0, Math.Max(0, e.NewSize.Width - 2), Math.Max(0, e.NewSize.Height - 2)), corner, corner);
        return tile;
    }

    static DropShadowEffect CursorShadow() => new() { Color = Colors.Black, BlurRadius = 8, ShadowDepth = 6, Direction = 270, Opacity = 0.7 };
}
