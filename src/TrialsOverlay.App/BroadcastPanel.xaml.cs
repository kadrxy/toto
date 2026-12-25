using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The broadcast panel's 30 keys (letters A-O, numbers 01-05 / 11-15 / 21-25) in the dark look (designs 5 and 6), the
/// paper look (design 7) or the Glass look (Modern): the one drawing of the panel, shared by the entry (<see cref="BroadcastInput"/>, whose keys
/// press) and the stored code (<see cref="BroadcastDisplay"/>, read-only: no key takes a click, the mouse passes through,
/// no hand cursor, nothing takes focus). <see cref="Mark"/> tells which keys are selected (the pressed red) and dimmed.
/// The frame and the keys draw nothing before the first <see cref="SetLook"/>.
/// </summary>
public partial class BroadcastPanel : UserControl
{
    static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(0x16, 0x17, 0x1B));
    static readonly Brush InkSelected = new SolidColorBrush(Color.FromRgb(0xC6, 0x28, 0x28));

    /// <summary>The pressed red of the dark look (a selected key's ring; the entry's slot cursor too).</summary>
    internal static readonly Brush Red = new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));

    // One key: the clickable cell and the face of each look, built when that look is first drawn (a hidden face would still
    // hold its pictures).
    sealed class KeyView(Border cell, string text)
    {
        public Border Cell { get; } = cell;
        public string Text { get; } = text;
        public DarkKey? Dark { get; set; }
        public PaperKey? Paper { get; set; }
        public GlassKey? Glass { get; set; }
    }

    sealed record DarkKey(UIElement Face, TextBlock Label, Ellipse Button);
    sealed record PaperKey(UIElement Face, Border Box, TextBlock Label, Rectangle Hint);
    sealed record GlassKey(UIElement Face, Border Box, TextBlock Label, Rectangle Hint);

    // The piece candidates' hints (spec 2026-12-18-piece-candidates): a dashed ring around a key that tells the candidates
    // apart, a solid ring around a key the one candidate has. The tag of such a key takes a darker amber on its light paper.
    static readonly DoubleCollection HintDashes = new DoubleCollection { 2.2, 1.6 }.Frozen();
    static readonly DoubleCollection PaperHintDashes = new DoubleCollection { 3, 2 }.Frozen();
    static readonly DoubleCollection PaperHintSolid = new DoubleCollection().Frozen();
    static readonly Brush TagAmber = SpacedText.Hex("#A35F00");

    // A dimmed Glass key: each brush at 0.4 of its alpha (the key itself stays opaque: no group opacity in the Glass look).
    static readonly Dictionary<Brush, Brush> DimmedGlass = new[]
    {
        GlassInk.KeyFace, GlassInk.KeyBorder, GlassInk.Ink, GlassInk.Accent, GlassInk.OnAccent, GlassInk.Amber,
    }.ToDictionary(brush => brush, Dim);

    static Brush Dim(Brush brush)
    {
        var colour = ((SolidColorBrush)brush).Color;
        colour.A = (byte)Math.Round(colour.A * 0.4);
        return new SolidColorBrush(colour).Frozen();
    }

    readonly Dictionary<char, KeyView> letterKeys = new();
    readonly Dictionary<int, KeyView> numberKeys = new();
    readonly Brush? darkDividerFill;
    Func<bool, int, bool> selected = (_, _) => false;
    Func<bool, int, bool> dimmed = (_, _) => false;
    Func<bool, int, KeyHint>? hinted;
    bool drawn; // false until the first SetLook

    /// <param name="press">Called with (isLetter, value) when a key is clicked (a letter as its char code, a number as
    /// 1-25); null makes the panel read-only.</param>
    public BroadcastPanel(Action<bool, int>? press)
    {
        InitializeComponent();
        darkDividerFill = Divider.Fill;
        for (var row = 0; row < 3; row++)
        {
            for (var col = 0; col < 5; col++)
            {
                var letter = (char)('A' + row * 5 + col);
                letterKeys[letter] = AddKey(LetterGrid, letter.ToString(), press is null ? null : () => press(true, letter));
            }
        }
        for (var row = 0; row < 3; row++)
        {
            for (var col = 1; col <= 5; col++)
            {
                var number = row * 10 + col;
                numberKeys[number] = AddKey(NumberGrid, number.ToString("00", System.Globalization.CultureInfo.InvariantCulture),
                    press is null ? null : () => press(false, number));
            }
        }
        if (press is null)
        {
            IsHitTestVisible = false;
            Focusable = false;
        }
    }

    /// <summary>The look the panel is drawn in.</summary>
    public CodeLook Look { get; private set; }

    /// <summary>
    /// <see cref="CodeLook.Dark"/> is the stage 1 drawing; <see cref="CodeLook.Paper"/> draws the keys as boxed typewriter
    /// letters and numbers; <see cref="CodeLook.Glass"/> glass keys on a glass plate. The keys, rows, sizes and hit areas are
    /// the same in all. Changing the look keeps the marks.
    /// </summary>
    public void SetLook(CodeLook look)
    {
        Look = look;
        drawn = true;
        ApplyLook();
    }

    /// <summary>
    /// Marks every key: <paramref name="isSelected"/> draws it in the pressed red, <paramref name="isDimmed"/> fades it (a
    /// faded key still takes a click). <paramref name="hint"/>, the piece candidates' hint of a key, rings a key that is not
    /// selected in amber: <see cref="KeyHint.Distinguishing"/> dashed, <see cref="KeyHint.Filled"/> solid (the dark ball's
    /// ring; on paper a box around the key); null or any other hint draws no ring. All take (isLetter, value) and are asked
    /// again on every look change.
    /// </summary>
    public void Mark(Func<bool, int, bool> isSelected, Func<bool, int, bool> isDimmed, Func<bool, int, KeyHint>? hint = null)
    {
        selected = isSelected;
        dimmed = isDimmed;
        hinted = hint;
        Refresh();
    }

    void ApplyLook()
    {
        var glass = Look == CodeLook.Glass;
        // The divider is 1 px in the middle of Dark's 2 px slot. The frame keeps Dark's padding, so Glass keeps Dark's 660 x 230:
        // its keys lie 25,15 inside the 1 px edge.
        PanelEdge.Visibility = glass ? Visibility.Visible : Visibility.Collapsed;
        Divider.Width = glass ? 1 : 2;
        Divider.Margin = new Thickness(glass ? 13.5 : 13, 0, glass ? 13.5 : 13, 0);
        if (glass)
        {
            PanelFrame.Background = GlassInk.Plate;
            PanelFrame.Effect = null;
            PanelFrame.BorderBrush = null;
            PanelFrame.BorderThickness = new Thickness(0);
            PanelFrame.CornerRadius = new CornerRadius(GlassInk.PlateRadius);
            PanelEdge.BorderBrush = GlassInk.PlateLine;
            PanelEdge.CornerRadius = new CornerRadius(GlassInk.PlateRadius);
            Divider.Fill = GlassInk.Lines;
        }
        else if (Look == CodeLook.Paper)
        {
            PanelFrame.Background = Brushes.Transparent;
            PanelFrame.Effect = null;
            PanelFrame.BorderBrush = PaperInk.Soft;
            PanelFrame.BorderThickness = new Thickness(2);
            PanelFrame.CornerRadius = new CornerRadius(3);
            Divider.Fill = PaperInk.Faint;
        }
        else
        {
            PanelFrame.Background = ArtBrush.Fill(ArtNames.ListBackgroundDouble, ArtWidths.Plate);
            PanelFrame.Effect = new DropShadowEffect { Color = Colors.Black, Opacity = 0.65, BlurRadius = 18, ShadowDepth = 12, Direction = 270 };
            PanelFrame.BorderBrush = null;
            PanelFrame.BorderThickness = new Thickness(0);
            PanelFrame.CornerRadius = new CornerRadius(0);
            Divider.Fill = darkDividerFill;
        }
        foreach (var view in letterKeys.Values.Concat(numberKeys.Values))
            view.Cell.Child = Look switch
            {
                CodeLook.Paper => (view.Paper ??= PaperFace(view.Text)).Face,
                CodeLook.Glass => (view.Glass ??= GlassFace(view.Text)).Face,
                _ => (view.Dark ??= DarkFace(view.Text)).Face,
            };
        Refresh();
    }

    void Refresh()
    {
        if (!drawn) return;
        foreach (var (letter, view) in letterKeys) MarkKey(view, Look, selected(true, letter), dimmed(true, letter), hinted?.Invoke(true, letter) ?? KeyHint.None);
        foreach (var (number, view) in numberKeys) MarkKey(view, Look, selected(false, number), dimmed(false, number), hinted?.Invoke(false, number) ?? KeyHint.None);
    }

    // A key without press is drawn exactly the same, but takes no click and keeps the window's own cursor.
    static KeyView AddKey(Panel parent, string label, Action? pressed)
    {
        var cell = new Border
        {
            Width = 44, Margin = new Thickness(7, 4, 7, 4), Background = Brushes.Transparent,
        };
        System.Windows.Automation.AutomationProperties.SetName(cell, label);
        if (pressed is not null)
        {
            cell.SetResourceReference(FrameworkElement.CursorProperty, "PointerCursor");
            cell.MouseLeftButtonDown += (_, _) => pressed();
        }
        parent.Children.Add(cell);
        return new KeyView(cell, label);
    }

    static DarkKey DarkFace(string label)
    {
        var tag = new TextBlock
        {
            Text = label, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Ink,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        tag.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFont");
        var tagBox = new Border { Width = 40, Height = 20, Background = ArtBrush.Fill(ArtNames.TagBase), Child = tag };
        var ball = new Ellipse
        {
            Width = 34, Height = 34, Margin = new Thickness(0, 4, 0, 0), StrokeThickness = 2, Stroke = Brushes.Transparent,
            Fill = new RadialGradientBrush
            {
                GradientOrigin = new Point(0.35, 0.3), Center = new Point(0.35, 0.3), RadiusX = 0.8, RadiusY = 0.8,
                GradientStops =
                {
                    new GradientStop(Color.FromRgb(0x74, 0x76, 0x7E), 0),
                    new GradientStop(Color.FromRgb(0x34, 0x36, 0x3C), 0.55),
                    new GradientStop(Color.FromRgb(0x18, 0x19, 0x1D), 1),
                },
            },
        };
        return new DarkKey(new StackPanel { Children = { tagBox, ball } }, tag, ball);
    }

    static PaperKey PaperFace(string label)
    {
        // The paper key is one boxed typewriter character with the same footprint as the dark key (40 x 58).
        var typed = new TextBlock
        {
            Text = label, FontSize = label.Length > 1 ? 20 : 24, Foreground = PaperInk.Ink,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        typed.SetResourceReference(TextBlock.FontFamilyProperty, "TitleFont");
        var paperBox = new Border
        {
            Width = 40, Height = 58, BorderThickness = new Thickness(2), BorderBrush = PaperInk.Ink,
            CornerRadius = new CornerRadius(3), Background = Brushes.Transparent, Child = typed,
        };
        // The paper hint: an amber box just outside the key (hidden unless a hint asks for it, so it adds nothing).
        var paperHint = new Rectangle
        {
            Margin = new Thickness(-4), RadiusX = 5, RadiusY = 5, StrokeThickness = 2.5, Stroke = PaperInk.Amber,
            IsHitTestVisible = false, Visibility = Visibility.Collapsed,
        };
        return new PaperKey(new Grid { Children = { paperBox, paperHint } }, paperBox, typed, paperHint);
    }

    // The Glass key: a 40 x 58 glass face with its label, and the hint's amber ring just outside it.
    static GlassKey GlassFace(string label)
    {
        var text = new TextBlock
        {
            Text = label, FontSize = label.Length > 1 ? 18 : 22,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        GlassInk.Digits(text);
        var box = new Border
        {
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(GlassInk.KeyRadius), Child = text,
        };
        var ring = new Rectangle
        {
            Margin = new Thickness(-4), RadiusX = 10, RadiusY = 10, StrokeThickness = 2,
            IsHitTestVisible = false, Visibility = Visibility.Collapsed,
        };
        return new GlassKey(new Grid { Width = 40, Height = 58, Children = { box, ring } }, box, text, ring);
    }

    static void MarkKey(KeyView view, CodeLook look, bool selected, bool dimmed, KeyHint hint)
    {
        var ring = selected ? KeyHint.None : hint is KeyHint.Distinguishing or KeyHint.Filled ? hint : KeyHint.None;
        view.Cell.Opacity = dimmed && look != CodeLook.Glass ? 0.4 : 1;
        switch (look)
        {
            case CodeLook.Paper:
                MarkPaper(view.Paper!, selected, ring);
                break;
            case CodeLook.Glass:
                MarkGlass(view.Glass!, selected, dimmed, ring);
                break;
            default:
                MarkDark(view.Dark!, selected, ring);
                break;
        }
    }

    static void MarkDark(DarkKey key, bool selected, KeyHint ring)
    {
        key.Label.Foreground = selected ? InkSelected : ring == KeyHint.Filled ? TagAmber : Ink;
        key.Button.Stroke = selected ? Red : ring == KeyHint.None ? Brushes.Transparent : PuzzleKeypad.Amber;
        key.Button.Effect = selected ? new DropShadowEffect { Color = Color.FromRgb(0xEF, 0x44, 0x44), Opacity = 0.45, BlurRadius = 14, ShadowDepth = 0 } : null;
        if (ring == KeyHint.Distinguishing) key.Button.StrokeDashArray = HintDashes;
        else if (key.Button.ReadLocalValue(Shape.StrokeDashArrayProperty) != DependencyProperty.UnsetValue) key.Button.ClearValue(Shape.StrokeDashArrayProperty);
    }

    static void MarkPaper(PaperKey key, bool selected, KeyHint ring)
    {
        key.Label.Foreground = selected ? PaperInk.Red : ring == KeyHint.Filled ? PaperInk.Amber : PaperInk.Ink;
        key.Box.BorderBrush = selected ? PaperInk.Red : PaperInk.Ink;
        key.Box.BorderThickness = new Thickness(selected ? 3 : 2);
        key.Box.Background = selected ? PaperInk.RedWash : Brushes.Transparent;
        key.Hint.Visibility = ring == KeyHint.None ? Visibility.Collapsed : Visibility.Visible;
        if (ring != KeyHint.None) key.Hint.StrokeDashArray = ring == KeyHint.Distinguishing ? PaperHintDashes : PaperHintSolid;
    }

    static void MarkGlass(GlassKey key, bool selected, bool dimmed, KeyHint ring)
    {
        Brush At(Brush brush) => dimmed ? DimmedGlass[brush] : brush;
        key.Label.Foreground = At(selected ? GlassInk.OnAccent : ring == KeyHint.Filled ? GlassInk.Amber : GlassInk.Ink);
        key.Box.Background = At(selected ? GlassInk.Accent : GlassInk.KeyFace);
        key.Box.BorderBrush = At(selected ? GlassInk.Accent : GlassInk.KeyBorder);
        key.Hint.Visibility = ring == KeyHint.None ? Visibility.Collapsed : Visibility.Visible;
        key.Hint.Stroke = At(GlassInk.Amber);
        key.Hint.StrokeDashArray = ring == KeyHint.Distinguishing ? PaperHintDashes : PaperHintSolid;
    }
}
