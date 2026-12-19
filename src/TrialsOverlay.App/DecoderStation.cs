using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// One Decoder station: a name sign (a named one), a TV with the station's symbol and a flip counter of three digit
/// cards. With <c>choices</c> the TV shows the symbols it can take and the picked one is lit. Dark: the steel TV and
/// counter on the list plate, the active one in the murder machine's red glow. Paper: ink outlines, the symbol as ink.
/// </summary>
public sealed class DecoderStation : Border, ILookable, ILanguageAware
{
    static readonly Brush SteelBrush = MakeSteel();
    static readonly Brush ScreenGlass = MakeScreen();
    static readonly Brush ScreenLines = MakeLines();
    static readonly Brush Rim = SpacedText.Hex("#070809");
    static readonly Brush CardGlass = MakeCard();
    static readonly Brush CardText = SpacedText.Hex("#F4F4F2");
    static readonly Brush Split = SpacedText.Hex("#030303");
    static readonly Brush SignRule = SpacedText.Hex("#B23A33");
    static readonly Brush Lit = MakeLit();
    static readonly Effect SymbolGlow = new DropShadowEffect { Color = Colors.White, BlurRadius = 5, Opacity = 0.45, ShadowDepth = 0 }.Frozen();

    public event EventHandler<int>? SlotClicked;
    public event EventHandler<string>? ChoiceClicked;
    public event EventHandler? StationClicked;

    readonly string? place;
    readonly bool interactive;
    readonly Brush? darkPlate = ArtBrush.Fill(ArtNames.ListBackgroundDouble);
    CodeLook look;
    bool built;
    string? symbol;
    IReadOnlyList<int?> digits = Array.Empty<int?>();
    bool active;
    int? caret;
    bool idle;
    IReadOnlyList<string>? choices;

    /// <param name="place">The place name on the sign (English, as written), or null for a station without a sign.</param>
    /// <param name="interactive">Whether the slots, the choices and the station answer clicks.</param>
    public DecoderStation(string? place, bool interactive)
    {
        this.place = place;
        this.interactive = interactive;
        Width = place is null ? 186 : 184;
        if (interactive)
        {
            CodeRole.Set(this, CodeRole.Box);
            SetResourceReference(CursorProperty, "PointerCursor");
            MouseLeftButtonUp += (_, _) => StationClicked?.Invoke(this, EventArgs.Empty);
        }
        Render();
    }

    /// <summary>
    /// Shows a station: its symbol (null: unknown), the three digits (null: empty), whether it is the active one, the slot
    /// that has the caret, whether it is idle (not yet reachable) and the symbols to pick from (null: none).
    /// </summary>
    public void Show(string? symbol, IReadOnlyList<int?> digits, bool active, int? caret, bool idle, IReadOnlyList<string>? choices = null)
    {
        if (built && symbol == this.symbol && active == this.active && caret == this.caret && idle == this.idle
            && digits.SequenceEqual(this.digits) && (choices is null ? this.choices is null : this.choices is not null && choices.SequenceEqual(this.choices)))
            return;
        this.symbol = symbol;
        this.digits = digits.ToArray();
        this.active = active;
        this.caret = caret;
        this.idle = idle;
        this.choices = choices?.ToArray();
        Render();
    }

    public void SetLook(CodeLook newLook)
    {
        look = newLook;
        Render();
    }

    /// <summary>Re-texts the accessible names (symbol and place names) in the active language.</summary>
    public void ApplyLanguage() => Render();

    // The whole station is rebuilt from the stored state: it is small, and a look or language change leaves nothing behind.
    void Render()
    {
        built = true;
        var paper = look == CodeLook.Paper;
        Padding = paper ? new Thickness(8, 8, 8, 10) : new Thickness(10, 10, 10, 12);
        BorderThickness = new Thickness(paper ? 2 : 0);
        BorderBrush = paper ? (active ? PaperInk.Red : PaperInk.Line) : null;
        CornerRadius = new CornerRadius(paper ? 4 : 0);
        Background = paper ? (active ? PaperInk.RedWash : Brushes.Transparent) : darkPlate ?? Brushes.Transparent;
        Effect = paper ? null : active ? MurderMachine.GlowEffect : MurderMachine.ShadowEffect;

        var column = new StackPanel();
        if (place is not null) column.Children.Add(BuildSign(paper));
        column.Children.Add(BuildTv(paper, place is null ? 0 : 8));
        column.Children.Add(BuildCounter(paper));
        Child = column;

        var name = (place is not null ? WindowText.Place(place) : symbol is not null ? WindowText.DecoderSymbol(symbol) : WindowText.MurderUnknown)
            + ": " + string.Concat(Enumerable.Range(0, 3).Select(i => Digit(i) is { } d ? d.ToString(CultureInfo.InvariantCulture) : WindowText.MurderUnknown));
        AutomationProperties.SetName(this, name);
    }

    int? Digit(int index) => index < digits.Count ? digits[index] : null;

    Border BuildSign(bool paper)
    {
        var text = new TextBlock
        {
            Text = WindowText.Place(place!), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis,
        };
        CodeRole.Set(text, CodeRole.Ink);
        var rule = new Border
        {
            Margin = new Thickness(2), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(2),
            BorderBrush = paper ? PaperInk.Red : SignRule, Opacity = 0.9, IsHitTestVisible = false,
        };
        var inner = new Grid();
        inner.Children.Add(rule);
        inner.Children.Add(text);
        var sign = MurderMachine.SignPlate(inner);
        sign.Height = 32;
        if (paper)
        {
            text.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFont");
            text.FontSize = 15;
            text.FontWeight = FontWeights.Bold;
            text.Foreground = PaperInk.Ink;
            sign.Background = Brushes.Transparent;
            sign.BorderBrush = PaperInk.Line;
            ((Grid)sign.Child).Children[0].Visibility = Visibility.Collapsed;
        }
        else
        {
            text.SetResourceReference(TextBlock.FontFamilyProperty, "SignFont");
            text.FontSize = 17;
            text.FontWeight = FontWeights.SemiBold;
            text.Foreground = MurderMachine.SignText;
        }
        return sign;
    }

    Border BuildTv(bool paper, double top)
    {
        var screen = new Grid { ClipToBounds = true };
        if (choices is { Count: > 0 } options) FillChoices(screen, options, paper);
        else FillSymbol(screen, paper);
        var glass = new Border
        {
            CornerRadius = new CornerRadius(paper ? 3 : 5), BorderThickness = new Thickness(paper ? 0 : 1), BorderBrush = Brushes.Black,
            Background = paper ? null : ScreenGlass, Child = screen,
        };
        if (!paper)
        {
            var lines = new Rectangle { Fill = ScreenLines, IsHitTestVisible = false };
            Grid.SetColumnSpan(lines, Math.Max(1, screen.ColumnDefinitions.Count));
            screen.Children.Add(lines);
        }
        return new Border
        {
            Width = 148, Height = 68, Padding = new Thickness(4), Margin = new Thickness(0, top, 0, 0),
            CornerRadius = new CornerRadius(paper ? 6 : 9), BorderThickness = new Thickness(paper ? 1.5 : 1),
            BorderBrush = paper ? PaperInk.Line : Rim, Background = paper ? null : SteelBrush, Child = glass,
        };
    }

    // The station's one symbol, or the question mark when it is not known.
    void FillSymbol(Grid screen, bool paper)
    {
        var shown = symbol is null ? null : Symbol(symbol, 48, paper, idle ? 0.38 : 1, !idle);
        if (shown is null)
        {
            var q = Question(36, paper, "UiFont");
            q.FontWeight = FontWeights.Bold;
            screen.Children.Add(q);
        }
        else screen.Children.Add(shown);
    }

    // The symbols the station can show in equal cells; the picked one is lit, the rest sit back.
    void FillChoices(Grid screen, IReadOnlyList<string> options, bool paper)
    {
        for (var i = 0; i < options.Count; i++)
        {
            var key = options[i];
            screen.ColumnDefinitions.Add(new ColumnDefinition());
            var picked = key == symbol;
            var cell = new Grid
            {
                Background = picked && !paper ? Lit : Brushes.Transparent,
                Children = { Symbol(key, 34, paper, picked ? 1 : 0.3, picked) },
            };
            FrameworkElement shown = cell;
            if (i > 0 && !paper) cell.Margin = new Thickness(1, 0, 0, 0);
            var name = WindowText.DecoderSymbol(key);
            if (interactive)
            {
                var button = CodeRole.NewKey(paper ? Feedback.LivePaper : Feedback.LiveDark);
                CodeRole.Set(button, CodeRole.Key);
                AutomationProperties.SetName(button, name);
                button.ToolTip = name;
                button.Content = cell;
                button.Click += (_, _) => ChoiceClicked?.Invoke(this, key);
                shown = button;
            }
            // On the tilted paper the neighbouring keys' bounds touch with no gap, so the keys sit 2 px apart there.
            if (i > 0 && paper) shown.Margin = new Thickness(2, 0, 0, 0);
            Grid.SetColumn(shown, i);
            screen.Children.Add(shown);
        }
    }

    FrameworkElement? Symbol(string key, double size, bool paper, double opacity, bool glow)
    {
        var art = ArtNames.DecoderSymbol(key);
        FrameworkElement element;
        if (paper)
        {
            var mask = SymbolInk.MaskArt(art);
            if (mask is null) return null;
            element = new Rectangle { Width = size, Height = size, Fill = PaperInk.Ink, OpacityMask = mask };
        }
        else
        {
            if (Art.Image(art) is not { } source) return null;
            var image = new Image { Width = size, Height = size, Source = source, Stretch = Stretch.Uniform, Effect = glow ? SymbolGlow : null };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            element = image;
        }
        element.Opacity = opacity;
        element.IsHitTestVisible = false;
        CodeRole.Set(element, CodeRole.Ink);
        return element;
    }

    TextBlock Question(double size, bool paper, string darkFont)
    {
        var q = new TextBlock
        {
            Text = WindowText.MurderUnknown, FontSize = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false, Foreground = paper ? PaperInk.Faint : Brushes.White, Opacity = paper ? 1 : 0.32,
        };
        q.SetResourceReference(TextBlock.FontFamilyProperty, paper ? "MonoFont" : darkFont);
        if (paper) q.FontWeight = FontWeights.Bold;
        CodeRole.Set(q, CodeRole.Ink);
        return q;
    }

    Border BuildCounter(bool paper)
    {
        var cards = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        for (var i = 0; i < 3; i++)
        {
            var card = BuildCard(i, paper);
            card.Margin = new Thickness(i == 0 ? 0 : 5, 0, 0, 0);
            cards.Children.Add(card);
        }
        var strip = new Grid();
        if (!paper)
        {
            strip.Children.Add(Screw(HorizontalAlignment.Left));
            strip.Children.Add(Screw(HorizontalAlignment.Right));
        }
        strip.Children.Add(cards);
        return new Border
        {
            Width = 148, Height = 56, Margin = new Thickness(0, 8, 0, 0), CornerRadius = new CornerRadius(paper ? 4 : 6),
            BorderThickness = new Thickness(paper ? 1.5 : 1), BorderBrush = paper ? PaperInk.Line : Rim,
            Background = paper ? null : SteelBrush, Child = strip,
        };
    }

    static Ellipse Screw(HorizontalAlignment side) => new()
    {
        Width = 6, Height = 6, HorizontalAlignment = side, VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(side == HorizontalAlignment.Left ? 4 : 0, 0, side == HorizontalAlignment.Right ? 4 : 0, 0),
        Fill = new RadialGradientBrush(Color.FromRgb(0xB4, 0xB8, 0xBE), Color.FromRgb(0x4A, 0x4D, 0x52))
        {
            GradientOrigin = new Point(0.35, 0.35), Center = new Point(0.35, 0.35), RadiusX = 0.7, RadiusY = 0.7,
        },
        IsHitTestVisible = false,
    };

    FrameworkElement BuildCard(int index, bool paper)
    {
        var face = new Grid { ClipToBounds = true };
        // A card under the caret that holds a digit keeps the digit (the player must see what was typed); the caret is then a
        // short bar under it. An empty card under the caret shows the tall centred bar.
        if (Digit(index) is { } d)
        {
            var text = new TextBlock
            {
                Text = d.ToString(CultureInfo.InvariantCulture), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false, Foreground = paper ? PaperInk.Ink : CardText, FontSize = paper ? 30 : 34, FontWeight = paper ? FontWeights.Bold : FontWeights.SemiBold,
            };
            text.SetResourceReference(TextBlock.FontFamilyProperty, paper ? "MonoFont" : "SignFont");
            CodeRole.Set(text, CodeRole.Ink);
            face.Children.Add(text);
            if (caret == index)
                face.Children.Add(new Rectangle
                {
                    Width = 18, Height = 3, RadiusX = 1.5, RadiusY = 1.5, Fill = paper ? PaperInk.Red : Brushes.White, Opacity = 0.92,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 3),
                    IsHitTestVisible = false,
                });
        }
        else if (caret == index)
        {
            face.Children.Add(new Rectangle
            {
                Width = 3, Height = paper ? 26 : 28, RadiusX = 1.5, RadiusY = 1.5, Fill = paper ? PaperInk.Red : Brushes.White, Opacity = 0.92,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
            });
        }
        else face.Children.Add(Question(paper ? 24 : 26, paper, "SignFont"));
        if (!paper) face.Children.Add(new Rectangle { Height = 2, Fill = Split, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false });
        var card = new Border
        {
            Width = 38, Height = 44, CornerRadius = new CornerRadius(paper ? 3 : 4), Child = face,
            Background = paper ? null : CardGlass, BorderThickness = new Thickness(paper ? 1.5 : 0), BorderBrush = PaperInk.Line,
        };
        if (!interactive) return card;
        var button = CodeRole.NewKey(paper ? Feedback.LivePaper : Feedback.LiveDark);
        CodeRole.Set(button, CodeRole.Slot);
        button.Content = card;
        button.Click += (_, _) => SlotClicked?.Invoke(this, index);
        return button;
    }

    static Brush MakeSteel()
    {
        var steel = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        steel.GradientStops.Add(new GradientStop(Color.FromRgb(0x55, 0x59, 0x5F), 0));
        steel.GradientStops.Add(new GradientStop(Color.FromRgb(0x34, 0x37, 0x3B), 0.55));
        steel.GradientStops.Add(new GradientStop(Color.FromRgb(0x26, 0x28, 0x2B), 1));
        steel.Freeze();
        return steel;
    }

    static Brush MakeScreen()
    {
        var glass = new RadialGradientBrush { Center = new Point(0.5, 0.45), GradientOrigin = new Point(0.5, 0.45), RadiusX = 0.7, RadiusY = 0.7 };
        glass.GradientStops.Add(new GradientStop(Color.FromRgb(0x2A, 0x2E, 0x33), 0));
        glass.GradientStops.Add(new GradientStop(Color.FromRgb(0x14, 0x16, 0x19), 0.6));
        glass.GradientStops.Add(new GradientStop(Color.FromRgb(0x07, 0x08, 0x09), 1));
        glass.Freeze();
        return glass;
    }

    // One dark line every 3 px over the TV screen.
    static Brush MakeLines()
    {
        var line = new GeometryDrawing(new SolidColorBrush(Color.FromArgb(0x38, 0, 0, 0)), null, new RectangleGeometry(new Rect(0, 2, 1, 1)));
        var lines = new DrawingBrush(line)
        {
            Viewbox = new Rect(0, 0, 1, 3), ViewboxUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(0, 0, 1, 3), ViewportUnits = BrushMappingMode.Absolute,
            TileMode = TileMode.Tile,
        };
        lines.Freeze();
        return lines;
    }

    // A flip card: dark glass with a hard seam through the middle.
    static Brush MakeCard()
    {
        var card = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        card.GradientStops.Add(new GradientStop(Color.FromRgb(0x26, 0x27, 0x2A), 0));
        card.GradientStops.Add(new GradientStop(Color.FromRgb(0x16, 0x17, 0x19), 0.49));
        card.GradientStops.Add(new GradientStop(Color.FromRgb(0x0A, 0x0A, 0x0B), 0.51));
        card.GradientStops.Add(new GradientStop(Color.FromRgb(0x17, 0x18, 0x1A), 1));
        card.Freeze();
        return card;
    }

    // The picked choice's soft white light.
    static Brush MakeLit()
    {
        var lit = new RadialGradientBrush { Center = new Point(0.5, 0.5), GradientOrigin = new Point(0.5, 0.5), RadiusX = 0.72, RadiusY = 0.72 };
        lit.GradientStops.Add(new GradientStop(Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF), 0));
        lit.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1));
        lit.Freeze();
        return lit;
    }
}
