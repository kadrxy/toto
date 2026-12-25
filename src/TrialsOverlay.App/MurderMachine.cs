using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// One KILLER / WEAPON / ROOM machine: a cream sign above a CRT screen with one digit; on paper an ink box; in the Glass look a
/// glass plate with a flat sign over an inset screen. It draws nothing before the first <see cref="SetLook"/>.
/// </summary>
internal sealed class MurderMachine : Border
{
    // The sign ink, shared with the Win the Truth round plaques (TruthDisplay).
    internal static readonly Brush SignText = new SolidColorBrush(Color.FromRgb(0x3D, 0x34, 0x28)).Frozen();

    // Shared with the Beguile monitors (BeguileMonitor), which are this machine with a number plaque.
    internal static readonly Effect ShadowEffect = new DropShadowEffect { Color = Colors.Black, Opacity = 0.7, BlurRadius = 18, ShadowDepth = 12, Direction = 270 }.Frozen();
    internal static readonly Effect GlowEffect = new DropShadowEffect { Color = Color.FromRgb(0xEF, 0x44, 0x44), Opacity = 0.75, BlurRadius = 16, ShadowDepth = 0 }.Frozen();

    internal static readonly Effect DigitShadow = new DropShadowEffect { Color = Colors.Black, Opacity = 0.4, BlurRadius = 8, ShadowDepth = 2, Direction = 270 }.Frozen();

    readonly TextBlock digit;
    readonly Rectangle caret;
    readonly StackPanel column = new();
    readonly string sign;
    readonly Border screen;
    readonly Rectangle scanLines;
    readonly double paperTilt;
    Border? creamSign; // built, and its art asked for, when Dark or Paper is first drawn
    Border? flatSign;
    Brush? darkPlate;
    CodeLook? look;
    int? value;
    bool showHint;
    bool active;

    /// <param name="paperTilt">The slight hand-drawn tilt of the box in the paper look, in degrees.</param>
    public MurderMachine(string sign, double paperTilt = 0)
    {
        this.paperTilt = paperTilt;
        this.sign = sign;
        Width = 150;

        digit = new TextBlock
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        caret = new Rectangle
        {
            Width = 4, RadiusX = 2, RadiusY = 2, Opacity = 0.9,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };

        (screen, scanLines) = BuildScreen();
        column.Children.Add(screen);
        Child = column;
    }

    /// <summary>Draws the machine as the stage 1 dark screen, as an ink box on paper or as the Glass plate. The shown state stays.</summary>
    public void SetLook(CodeLook newLook)
    {
        look = newLook;
        Apply();
    }

    /// <summary>Shows a digit, or the caret on an empty active machine, or the hint on an empty one.</summary>
    public void SetState(int? newValue, bool newShowHint, bool newActive)
    {
        value = newValue;
        showHint = newShowHint;
        active = newActive;
        Apply();
    }

    // Everything the look decides is set here for every look, so switching back and forth leaves nothing behind.
    void Apply()
    {
        if (look is null) return;
        var paper = look == CodeLook.Paper;
        var glass = look == CodeLook.Glass;
        ShowSign(column, glass ? flatSign ??= FlatSign(sign, 19) : creamSign ??= BuildSign(sign, 19));
        digit.ClearValue(Typography.NumeralAlignmentProperty);
        if (value is { } d)
        {
            digit.Text = d.ToString(System.Globalization.CultureInfo.InvariantCulture);
            digit.Opacity = 1;
            digit.FontWeight = paper ? FontWeights.Normal : FontWeights.ExtraBold;
            caret.Visibility = Visibility.Collapsed;
        }
        else if (active)
        {
            digit.Text = "";
            caret.Visibility = Visibility.Visible;
        }
        else
        {
            digit.Text = showHint ? WindowText.MurderUnknown : "";
            digit.Opacity = paper ? 0.4 : 0.82;
            digit.FontWeight = paper ? FontWeights.Normal : FontWeights.Bold;
            caret.Visibility = Visibility.Collapsed;
        }

        DrawPlate(glass, active, this, screen, scanLines, digit);
        caret.Opacity = glass ? 1 : 0.9;
        if (glass)
        {
            digit.Foreground = value is null ? GlassInk.IdleHint : GlassInk.Ink;
            caret.Height = 52;
            caret.Fill = GlassInk.Accent;
        }
        else if (paper)
        {
            Padding = new Thickness(0);
            Background = Brushes.Transparent;
            Effect = null;
            screen.Width = 112;
            screen.Height = 104;
            screen.CornerRadius = new CornerRadius(4, 7, 5, 6);
            screen.BorderBrush = active ? PaperInk.Red : PaperInk.Ink;
            screen.Background = Brushes.Transparent;
            screen.RenderTransformOrigin = new Point(0.5, 0.5);
            screen.RenderTransform = new RotateTransform(paperTilt);
            scanLines.Visibility = Visibility.Collapsed;
            digit.SetResourceReference(TextBlock.FontFamilyProperty, "TitleFont");
            digit.FontSize = 78;
            digit.Foreground = PaperInk.Ink;
            digit.Effect = null;
            caret.Height = 64;
            caret.Fill = PaperInk.Red;
        }
        else
        {
            Padding = new Thickness(10, 10, 10, 12);
            Background = darkPlate ??= ArtBrush.Fill(ArtNames.ListBackgroundDouble, ArtWidths.Plate);
            Effect = active ? GlowEffect : ShadowEffect;
            screen.Width = 114;
            screen.Height = 88;
            screen.CornerRadius = new CornerRadius(14);
            screen.BorderBrush = ScreenRim;
            screen.Background = Glass;
            screen.RenderTransform = Transform.Identity;
            scanLines.Visibility = Visibility.Visible;
            digit.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
            digit.FontSize = 60;
            digit.Foreground = Brushes.White;
            digit.Effect = DigitShadow;
            caret.Height = 52;
            caret.Fill = Brushes.White;
        }
    }

    /// <summary>Puts <paramref name="sign"/> above the screen in <paramref name="column"/>, in place of another look's sign.</summary>
    internal static void ShowSign(Panel column, UIElement sign)
    {
        if (column.Children.Count > 1)
        {
            if (ReferenceEquals(column.Children[0], sign)) return;
            column.Children.RemoveAt(0);
        }
        column.Children.Insert(0, sign);
    }

    /// <summary>
    /// The plate of a machine or a Beguile monitor. In every look its edge (1 px in Glass, the accent when active; none else) and the
    /// screen's (3 px outside Glass); in the Glass look also the plate, the inset screen and the screen's 60 px text, whose ink the
    /// caller sets.
    /// </summary>
    internal static void DrawPlate(bool glass, bool active, Border plate, Border screen, Rectangle scanLines, TextBlock text)
    {
        plate.BorderThickness = new Thickness(glass ? 1 : 0);
        plate.BorderBrush = glass ? active ? GlassInk.Accent : GlassInk.PlateEdge : null;
        plate.CornerRadius = new CornerRadius(glass ? GlassInk.PlateRadius : 0);
        screen.BorderThickness = new Thickness(glass ? 1 : 3);
        if (!glass) return;
        // 10 all round inside the 1 px edge: the picture keeps Dark's 156 (Dark's 12 under the screen would make 158).
        plate.Padding = new Thickness(10);
        plate.Background = GlassInk.Plate;
        plate.Effect = null;
        screen.Width = 114;
        screen.Height = 88;
        screen.Margin = new Thickness(0, 10, 0, 0);
        screen.CornerRadius = new CornerRadius(GlassInk.KeyRadius);
        screen.BorderBrush = GlassInk.ScreenEdge;
        screen.Background = GlassInk.Inset;
        screen.Effect = null;
        screen.RenderTransform = Transform.Identity;
        scanLines.Visibility = Visibility.Collapsed;
        GlassInk.Digits(text);
        text.FontSize = 60;
        text.Opacity = 1;
        text.Effect = null;
    }

    // The Glass sign: no plate, the letters in the faint ink, spaced as the cream sign spaces them.
    static Border FlatSign(string text, double fontSize)
    {
        var letters = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        foreach (var ch in text)
        {
            var t = new TextBlock { Text = ch.ToString(), FontSize = fontSize, FontWeight = FontWeights.SemiBold, Foreground = GlassInk.Faint, Margin = new Thickness(1.5, 0, 1.5, 0) };
            t.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
            letters.Children.Add(t);
        }
        return new Border { Height = 36, Child = letters };
    }

    /// <summary>The cream sign: <paramref name="text"/> in spaced sign-font letters on the tag art, 36 px high.</summary>
    internal static Border BuildSign(string text, double fontSize)
    {
        var letters = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        foreach (var ch in text)
        {
            var t = new TextBlock { Text = ch.ToString(), FontSize = fontSize, FontWeight = FontWeights.SemiBold, Foreground = SignText, Margin = new Thickness(1.5, 0, 1.5, 0) };
            t.SetResourceReference(TextBlock.FontFamilyProperty, "SignFont");
            letters.Children.Add(t);
        }
        var sign = SignPlate(letters);
        sign.Height = 36;
        return sign;
    }

    /// <summary>The cream sign's plate around <paramref name="content"/>: the tag art over a cream gradient, a 2 px dark rim.</summary>
    internal static Border SignPlate(UIElement content)
    {
        var grid = new Grid();
        grid.Children.Add(SignPaper());
        grid.Children.Add(content);
        return new Border
        {
            CornerRadius = new CornerRadius(3),
            BorderThickness = new Thickness(2),
            BorderBrush = SignRim,
            Background = SignCream,
            Child = grid,
        };
    }

    /// <summary>The cream sign's gradient and its 2 px dark rim (36 % black).</summary>
    internal static readonly Brush SignCream = new LinearGradientBrush(Color.FromRgb(0xF7, 0xF0, 0xDE), Color.FromRgb(0xDC, 0xCF, 0xAE), 90).Frozen();
    internal static readonly Brush SignRim = new SolidColorBrush(Color.FromArgb(0x5C, 0, 0, 0)).Frozen();

    /// <summary>The tag art laid over the sign's cream at half strength.</summary>
    internal static Rectangle SignPaper() => new() { Fill = ArtBrush.Fill(ArtNames.TagBase), Opacity = 0.5, IsHitTestVisible = false };

    /// <summary>The CRT's faint horizontal scan lines (one dark line every 3 px), a new brush per call.</summary>
    internal static Brush ScanLines()
    {
        var line = new GeometryDrawing(new SolidColorBrush(Color.FromArgb(0x1A, 0, 0, 0)), null, new RectangleGeometry(new Rect(0, 2, 1, 1)));
        return new DrawingBrush(line)
        {
            Viewbox = new Rect(0, 0, 1, 3), ViewboxUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(0, 0, 1, 3), ViewportUnits = BrushMappingMode.Absolute,
            TileMode = TileMode.Tile,
        };
    }

    (Border Screen, Rectangle Lines) BuildScreen()
    {
        var lines = new Rectangle { Fill = ScanLines(), IsHitTestVisible = false };

        var grid = new Grid();
        grid.Children.Add(lines);
        grid.Children.Add(digit);
        grid.Children.Add(caret);
        var border = new Border
        {
            Margin = new Thickness(0, 10, 0, 0),
            BorderThickness = new Thickness(3),
            Child = grid,
        };
        return (border, lines);
    }

    internal static readonly Brush ScreenRim = new SolidColorBrush(Color.FromRgb(0x0B, 0x0C, 0x0F)).Frozen();

    /// <summary>The unlit blue-grey CRT glass.</summary>
    internal static readonly Brush Glass = MakeGlass();

    static Brush MakeGlass()
    {
        var glass = new RadialGradientBrush
        {
            Center = new Point(0.5, 0.42), GradientOrigin = new Point(0.5, 0.42), RadiusX = 0.75, RadiusY = 0.75,
        };
        glass.GradientStops.Add(new GradientStop(Color.FromRgb(0xC3, 0xD6, 0xDE), 0));
        glass.GradientStops.Add(new GradientStop(Color.FromRgb(0x93, 0xAD, 0xB9), 0.68));
        glass.GradientStops.Add(new GradientStop(Color.FromRgb(0x6D, 0x85, 0x92), 1));
        glass.Freeze();
        return glass;
    }
}
