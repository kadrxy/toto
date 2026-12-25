using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// One Beguile the Children monitor: the murder machine (<see cref="MurderMachine"/>) with a cream plaque numbered 1-4
/// above its CRT. A set monitor is lit near-white and shows the game's symbol; an empty one keeps the machine's
/// blue-grey glass with the dim hint; the active one is lit (empty) and its plate glows red. On paper it is an ink box
/// with the symbol in ink, tilted by hand, the active box in red ink with a red caret. In the Glass look it is the Glass
/// machine with a pill for a plaque, the symbol in the game's art on an inset screen. It draws nothing before the first
/// <see cref="SetLook"/>.
/// </summary>
internal sealed class BeguileMonitor : Border
{
    static readonly Brush LitGlass = MakeLitGlass();
    static readonly Brush LitHighlight = MakeLitHighlight();
    static readonly Effect ScreenBloom = new DropShadowEffect { Color = Color.FromRgb(0xEA, 0xF6, 0xFF), Opacity = 0.7, BlurRadius = 30, ShadowDepth = 0 }.Frozen();
    static readonly Effect SymbolHalo = new DropShadowEffect { Color = Colors.White, Opacity = 0.8, BlurRadius = 6, ShadowDepth = 0 }.Frozen();
    // The paper boxes' slight hand-drawn tilt in degrees, by monitor number 1-4.
    static readonly double[] PaperTilts = { -0.8, 0.9, -0.4, 0.6 };

    /// <summary>The space between two monitors in a row: 24 px between the dark or Glass plates, 32 px between the paper boxes.</summary>
    public static double Gap(CodeLook look) => LookTokens.Pick<double>(look, 24, 32, 24);

    readonly int number;
    readonly double paperTilt;
    readonly bool compact;
    readonly Border screen;
    readonly Rectangle scanLines;
    readonly Rectangle highlight;
    readonly Image symbol;
    readonly Rectangle ink;
    readonly TextBlock hint;
    readonly Rectangle caret;
    readonly StackPanel column = new();
    Border? creamSign; // built, and its art asked for, when Dark or Paper is first drawn
    Border? pill;
    Brush? darkPlate;
    CodeLook? look;
    string? key;
    bool showHint;
    bool active;

    /// <param name="number">The plaque's number, 1-4; it also picks the paper box's tilt.</param>
    /// <param name="compact">The entry's paper box: 88 px high instead of 104, so the symbol keys fit under it.</param>
    public BeguileMonitor(int number, bool compact)
    {
        this.number = number;
        paperTilt = PaperTilts[(number - 1) % PaperTilts.Length];
        this.compact = compact;

        symbol = new Image { Width = 62, Height = 62, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(symbol, BitmapScalingMode.HighQuality);
        ink = new Rectangle { Fill = PaperInk.Ink, Opacity = 0.94, IsHitTestVisible = false };
        hint = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        caret = new Rectangle
        {
            Width = 3, RadiusX = 1.5, RadiusY = 1.5, Fill = PaperInk.Red,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        scanLines = new Rectangle { Fill = MurderMachine.ScanLines(), IsHitTestVisible = false };
        highlight = new Rectangle { Fill = LitHighlight, IsHitTestVisible = false };

        var glass = new Grid();
        foreach (var part in new UIElement[] { scanLines, highlight, symbol, ink, hint, caret }) glass.Children.Add(part);
        screen = new Border { BorderThickness = new Thickness(3), Child = glass };

        column.Children.Add(screen);
        Child = column;
        ApplyLanguage();
    }

    /// <summary>Draws the monitor as the dark machine, as an ink box on paper or as the Glass plate. The shown state stays.</summary>
    public void SetLook(CodeLook newLook)
    {
        look = newLook;
        Apply();
    }

    /// <summary>
    /// Shows a symbol key (null: none). An empty monitor shows the hint when <paramref name="newShowHint"/> is set;
    /// the active one is lit (dark) or boxed in red with a caret (paper).
    /// </summary>
    public void SetState(string? newKey, bool newShowHint, bool newActive)
    {
        key = newKey;
        showHint = newShowHint;
        active = newActive;
        Apply();
        ApplyLanguage();
    }

    /// <summary>The accessible name and tooltip <c>{n}: {symbol name}</c> (an empty monitor: <c>{n}: —</c>) in the active language.</summary>
    public void ApplyLanguage()
    {
        var name = number.ToString(System.Globalization.CultureInfo.InvariantCulture) + ": "
            + (key is { } shown ? WindowText.BeguileSymbol(shown) : WindowText.Unknown);
        AutomationProperties.SetName(this, name);
        ToolTip = name;
    }

    // Everything the look decides is set here for every look, so switching back and forth leaves nothing behind.
    void Apply()
    {
        if (look is null) return;
        var paper = look == CodeLook.Paper;
        var glass = look == CodeLook.Glass;
        var set = key is not null;
        var lit = look == CodeLook.Dark && (set || active);
        var plaque = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        MurderMachine.ShowSign(column, glass ? pill ??= Pill(plaque) : creamSign ??= MurderMachine.BuildSign(plaque, 21));

        // The Glass screen shows the game's art too.
        symbol.Source = set && !paper ? Art.Image(ArtNames.BeguileSymbol(key!)) : null;
        symbol.Visibility = set && !paper ? Visibility.Visible : Visibility.Collapsed;
        ink.OpacityMask = set && paper ? SymbolInk.Mask(key!) : null;
        // No art, no mask: an unmasked ink square would be worse than an empty box.
        ink.Visibility = ink.OpacityMask is not null ? Visibility.Visible : Visibility.Collapsed;
        caret.Visibility = paper && active && !set ? Visibility.Visible : Visibility.Collapsed;
        hint.Text = !set && !active && showHint ? WindowText.MurderUnknown : "";
        highlight.Visibility = lit ? Visibility.Visible : Visibility.Collapsed;

        symbol.Effect = look == CodeLook.Dark ? SymbolHalo : null;
        hint.ClearValue(Typography.NumeralAlignmentProperty);
        MurderMachine.DrawPlate(glass, active, this, screen, scanLines, hint);
        if (glass)
        {
            Width = 150;
            hint.Foreground = GlassInk.IdleHint;
        }
        else if (paper)
        {
            Width = 128;
            Padding = new Thickness(0);
            Background = Brushes.Transparent;
            Effect = null;
            screen.Width = 112;
            screen.Height = compact ? 88 : 104;
            screen.Margin = new Thickness(0, compact ? 8 : 10, 0, 0);
            screen.CornerRadius = new CornerRadius(4, 7, 5, 6);
            screen.BorderBrush = active ? PaperInk.Red : PaperInk.Ink;
            screen.Background = Brushes.Transparent;
            screen.Effect = null;
            screen.RenderTransformOrigin = new Point(0.5, 0.5);
            screen.RenderTransform = new RotateTransform(paperTilt);
            scanLines.Visibility = Visibility.Collapsed;
            ink.Width = ink.Height = compact ? 64 : 80;
            hint.SetResourceReference(TextBlock.FontFamilyProperty, "TitleFont");
            hint.FontSize = compact ? 62 : 78;
            hint.FontWeight = FontWeights.Normal;
            hint.Foreground = PaperInk.Ink;
            hint.Opacity = 0.4;
            hint.Effect = null;
            caret.Height = compact ? 52 : 64;
        }
        else
        {
            Width = 150;
            Padding = new Thickness(10, 10, 10, 12);
            Background = darkPlate ??= ArtBrush.Fill(ArtNames.ListBackgroundDouble, ArtWidths.Plate);
            Effect = active ? MurderMachine.GlowEffect : MurderMachine.ShadowEffect;
            screen.Width = 114;
            screen.Height = 88;
            screen.Margin = new Thickness(0, 10, 0, 0);
            screen.CornerRadius = new CornerRadius(14);
            screen.BorderBrush = MurderMachine.ScreenRim;
            screen.Background = lit ? LitGlass : MurderMachine.Glass;
            screen.Effect = lit ? ScreenBloom : null;
            screen.RenderTransform = Transform.Identity;
            scanLines.Visibility = Visibility.Visible;
            hint.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
            hint.FontSize = 60;
            hint.FontWeight = FontWeights.Bold;
            hint.Foreground = Brushes.White;
            hint.Opacity = 0.82;
            hint.Effect = MurderMachine.DigitShadow;
        }
    }

    // The Glass plaque: a pill the monitor's content wide, with the number.
    static Border Pill(string number)
    {
        var text = new TextBlock
        {
            Text = number, FontSize = 21, FontWeight = FontWeights.SemiBold, Foreground = GlassInk.Ink,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        text.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        Typography.SetNumeralAlignment(text, FontNumeralAlignment.Tabular);
        return new Border
        {
            Height = 36, CornerRadius = new CornerRadius(18), Background = GlassInk.KeyFace, BorderBrush = GlassInk.KeyBorder,
            BorderThickness = new Thickness(1), Child = text,
        };
    }

    // The lit screen: near-white in the middle, cooling to grey-blue at the rim.
    static Brush MakeLitGlass()
    {
        var glass = new RadialGradientBrush
        {
            Center = new Point(0.5, 0.44), GradientOrigin = new Point(0.5, 0.44), RadiusX = 0.75, RadiusY = 0.75,
        };
        glass.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0xFF, 0xFF), 0));
        glass.GradientStops.Add(new GradientStop(Color.FromRgb(0xEE, 0xF4, 0xF6), 0.40));
        glass.GradientStops.Add(new GradientStop(Color.FromRgb(0xC9, 0xD7, 0xDD), 0.78));
        glass.GradientStops.Add(new GradientStop(Color.FromRgb(0xA4, 0xB6, 0xBF), 1));
        glass.Freeze();
        return glass;
    }

    // A soft white bloom over the scan lines in the middle of a lit screen.
    static Brush MakeLitHighlight()
    {
        var bloom = new RadialGradientBrush
        {
            Center = new Point(0.5, 0.45), GradientOrigin = new Point(0.5, 0.45), RadiusX = 0.6, RadiusY = 0.55,
        };
        bloom.GradientStops.Add(new GradientStop(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF), 0));
        bloom.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0.7));
        bloom.Freeze();
        return bloom;
    }
}

/// <summary>
/// The Beguile symbols as ink for the paper look: an opacity mask made from the game's symbol art, its light fill kept
/// and its dark outline dropped (alpha times luminance), so a filled ink shape keeps the symbol's inner lines (the
/// eye's pupil, the bunny's face). Built in memory once per art image; nothing is written.
/// </summary>
internal static class SymbolInk
{
    // A failed decode is cached as null too, so a bad image is not decoded again on every redraw.
    // Each mask lives as long as its art image does: a theme switch lets both go.
    static readonly ConditionalWeakTable<ImageSource, StrongBox<Brush?>> Cache = new();

    /// <summary>The mask for a Beguile symbol key, or null when its art is missing or cannot be read.</summary>
    public static Brush? Mask(string key) => MaskArt(ArtNames.BeguileSymbol(key));

    /// <summary>The mask for an art image by name, or null when the art is missing or cannot be read.</summary>
    public static Brush? MaskArt(string artName)
    {
        if (Art.Image(artName) is not BitmapSource source) return null;
        if (Cache.TryGetValue(source, out var cached)) return cached.Value;
        Brush? mask = null;
        try
        {
            var bgra = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            int width = bgra.PixelWidth, height = bgra.PixelHeight, stride = width * 4;
            var pixels = new byte[stride * height];
            bgra.CopyPixels(pixels, stride, 0);
            for (var i = 0; i < pixels.Length; i += 4)
            {
                var luminance = (0.0722 * pixels[i] + 0.7152 * pixels[i + 1] + 0.2126 * pixels[i + 2]) / 255.0;
                pixels[i + 3] = (byte)Math.Round(pixels[i + 3] * luminance);
                pixels[i] = pixels[i + 1] = pixels[i + 2] = 0;
            }
            var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
            image.Freeze();
            var brush = new ImageBrush(image) { Stretch = Stretch.Uniform };
            brush.Freeze();
            mask = brush;
        }
        catch (Exception)
        {
            mask = null;
        }
        Cache.Add(source, new StrongBox<Brush?>(mask));
        return mask;
    }
}
