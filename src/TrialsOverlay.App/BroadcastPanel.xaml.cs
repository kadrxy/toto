using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The broadcast panel's 30 keys (letters A-O, numbers 01-05 / 11-15 / 21-25) in the dark look (designs 5 and 6) or the
/// paper look (design 7): the one drawing of the panel, shared by the entry (<see cref="BroadcastInput"/>, whose keys
/// press) and the stored code (<see cref="BroadcastDisplay"/>, read-only: no key takes a click, the mouse passes through,
/// no hand cursor, nothing takes focus). <see cref="Mark"/> tells which keys are selected (the pressed red) and dimmed.
/// </summary>
public partial class BroadcastPanel : UserControl
{
    static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(0x16, 0x17, 0x1B));
    static readonly Brush InkSelected = new SolidColorBrush(Color.FromRgb(0xC6, 0x28, 0x28));

    /// <summary>The pressed red of the dark look (a selected key's ring; the entry's slot cursor too).</summary>
    internal static readonly Brush Red = new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));

    sealed record KeyView(Border Cell, TextBlock Label, Ellipse Button, UIElement DarkFace, Border PaperBox, TextBlock PaperLabel,
        Rectangle PaperHint, UIElement PaperFace);

    // The piece candidates' hints (spec 2026-12-18-piece-candidates): a dashed ring around a key that tells the candidates
    // apart, a solid ring around a key the one candidate has. The tag of such a key takes a darker amber on its light paper.
    static readonly DoubleCollection HintDashes = new DoubleCollection { 2.2, 1.6 }.Frozen();
    static readonly DoubleCollection PaperHintDashes = new DoubleCollection { 3, 2 }.Frozen();
    static readonly DoubleCollection PaperHintSolid = new DoubleCollection().Frozen();
    static readonly Brush TagAmber = SpacedText.Hex("#A35F00");

    readonly Dictionary<char, KeyView> letterKeys = new();
    readonly Dictionary<int, KeyView> numberKeys = new();
    readonly Brush? darkDividerFill;
    Func<bool, int, bool> selected = (_, _) => false;
    Func<bool, int, bool> dimmed = (_, _) => false;
    Func<bool, int, KeyHint>? hinted;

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
        ApplyLook();
    }

    /// <summary>The look the panel is drawn in.</summary>
    public CodeLook Look { get; private set; }

    /// <summary>
    /// <see cref="CodeLook.Dark"/> is the stage 1 drawing; <see cref="CodeLook.Paper"/> draws the keys as boxed typewriter
    /// letters and numbers. The keys, rows, sizes and hit areas are the same in both. Changing the look keeps the marks.
    /// </summary>
    public void SetLook(CodeLook look)
    {
        Look = look;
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

    bool Paper => Look == CodeLook.Paper;

    void ApplyLook()
    {
        if (Paper)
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
            PanelFrame.Background = ArtBrush.Fill(ArtNames.ListBackgroundDouble);
            PanelFrame.Effect = new DropShadowEffect { Color = Colors.Black, Opacity = 0.65, BlurRadius = 18, ShadowDepth = 12, Direction = 270 };
            PanelFrame.BorderBrush = null;
            PanelFrame.BorderThickness = new Thickness(0);
            PanelFrame.CornerRadius = new CornerRadius(0);
            Divider.Fill = darkDividerFill;
        }
        foreach (var view in letterKeys.Values.Concat(numberKeys.Values))
            view.Cell.Child = Paper ? view.PaperFace : view.DarkFace;
        Refresh();
    }

    void Refresh()
    {
        foreach (var (letter, view) in letterKeys) MarkKey(view, selected(true, letter), dimmed(true, letter), hinted?.Invoke(true, letter) ?? KeyHint.None);
        foreach (var (number, view) in numberKeys) MarkKey(view, selected(false, number), dimmed(false, number), hinted?.Invoke(false, number) ?? KeyHint.None);
    }

    // A key without press is drawn exactly the same, but takes no click and keeps the window's own cursor.
    static KeyView AddKey(Panel parent, string label, Action? pressed)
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
        var darkFace = new StackPanel { Children = { tagBox, ball } };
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
        var paperFace = new Grid { Children = { paperBox, paperHint } };
        var cell = new Border
        {
            Width = 44, Margin = new Thickness(7, 4, 7, 4), Background = Brushes.Transparent,
            Child = darkFace,
        };
        System.Windows.Automation.AutomationProperties.SetName(cell, label);
        if (pressed is not null)
        {
            cell.SetResourceReference(FrameworkElement.CursorProperty, "PointerCursor");
            cell.MouseLeftButtonDown += (_, _) => pressed();
        }
        parent.Children.Add(cell);
        return new KeyView(cell, tag, ball, darkFace, paperBox, typed, paperHint, paperFace);
    }

    static void MarkKey(KeyView view, bool selected, bool dimmed, KeyHint hint)
    {
        var ring = selected ? KeyHint.None : hint is KeyHint.Distinguishing or KeyHint.Filled ? hint : KeyHint.None;
        view.PaperLabel.Foreground = selected ? PaperInk.Red : PaperInk.Ink;
        view.PaperBox.BorderBrush = selected ? PaperInk.Red : PaperInk.Ink;
        view.PaperBox.BorderThickness = new Thickness(selected ? 3 : 2);
        view.PaperBox.Background = selected ? PaperInk.RedWash : Brushes.Transparent;
        view.Label.Foreground = selected ? InkSelected : Ink;
        view.Button.Stroke = selected ? Red : Brushes.Transparent;
        view.Button.Effect = selected ? new DropShadowEffect { Color = Color.FromRgb(0xEF, 0x44, 0x44), Opacity = 0.45, BlurRadius = 14, ShadowDepth = 0 } : null;
        view.Cell.Opacity = dimmed ? 0.4 : 1;
        if (ring == KeyHint.None)
        {
            view.PaperHint.Visibility = Visibility.Collapsed;
            if (view.Button.ReadLocalValue(Shape.StrokeDashArrayProperty) != DependencyProperty.UnsetValue) view.Button.ClearValue(Shape.StrokeDashArrayProperty);
            return;
        }
        var dashed = ring == KeyHint.Distinguishing;
        view.Button.Stroke = PuzzleKeypad.Amber;
        if (dashed) view.Button.StrokeDashArray = HintDashes;
        else view.Button.ClearValue(Shape.StrokeDashArrayProperty);
        view.PaperHint.Visibility = Visibility.Visible;
        view.PaperHint.StrokeDashArray = dashed ? PaperHintDashes : PaperHintSolid;
        if (!dashed)
        {
            view.Label.Foreground = TagAmber;
            view.PaperLabel.Foreground = PaperInk.Amber;
        }
    }
}
