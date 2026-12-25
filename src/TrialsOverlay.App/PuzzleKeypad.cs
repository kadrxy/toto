using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>How a keypad's keys look in the dark look. Wave 2 adds faces.</summary>
public enum KeypadFace { AmberTag }

/// <summary>How a keypad's keys are placed: the vault's 3 x 4 pad with a wide 0, or one row. Wave 2 adds the box layout.</summary>
public enum KeypadLayout { Vault, Row }

/// <summary>
/// A digit keypad (0-9 and an erase key) for the code entries. Dark: an amber digit on a dark tag key on the
/// list plate (the vault pad of the Decoder). Paper: ink outlines and ink digits with no plate. Glass: glass keys and ink
/// digits on a glass plate. A dimmed digit stays pressable. The keys are not focusable. It draws nothing before the first
/// <see cref="SetLook"/>.
/// </summary>
public sealed class PuzzleKeypad : Border, ILookable, ILanguageAware
{
    const double KeyWidth = 40, KeyHeight = 32, Gap = 6, Pad = 9;
    /// <summary>The keypad's amber; also the piece candidates' amber (their card and the Broadcast panel's rings).</summary>
    internal static readonly Brush Amber = SpacedText.Hex("#FFB547");
    static readonly Brush TagShade = new SolidColorBrush(Color.FromArgb(0xC7, 0, 0, 0)).Frozen();
    static readonly Effect DigitGlow = new DropShadowEffect { Color = Color.FromRgb(0xFF, 0xA0, 0x28), BlurRadius = 6, Opacity = 0.6, ShadowDepth = 0 }.Frozen();
    static readonly Effect GlyphGlow = new DropShadowEffect { Color = Color.FromRgb(0xFF, 0xA0, 0x28), BlurRadius = 4, Opacity = 0.55, ShadowDepth = 0 }.Frozen();
    static readonly Geometry EraseShape = Geometry.Parse("M7 1.5 H20 V14.5 H7 L1.5 8 Z M10.5 5 L16 11 M16 5 L10.5 11");

    public event EventHandler<int>? DigitPressed;
    public event EventHandler? ErasePressed;

    sealed record Key(int? Digit, Button Button, Border Tag, Border Outline, TextBlock Text, Path Glyph);

    readonly KeypadFace face;
    readonly List<Key> keys = new();
    readonly Canvas canvas = new();
    Brush? darkPlate; // this and the keys' tag art are asked for when Dark is first drawn
    Border? glassEdge;
    IReadOnlySet<int> dimmed = new HashSet<int>();
    CodeLook? look;

    public PuzzleKeypad(KeypadFace face, KeypadLayout layout)
    {
        this.face = face;
        if (layout == KeypadLayout.Vault)
        {
            // Rows 1-2-3, 4-5-6, 7-8-9, then the wide 0 and the erase key.
            for (var d = 1; d <= 9; d++) Place(canvas, AddKey(d), (d - 1) % 3, (d - 1) / 3, 1);
            Place(canvas, AddKey(0), 0, 3, 2);
            Place(canvas, AddKey(null), 2, 3, 1);
            canvas.Width = 3 * KeyWidth + 2 * Gap;
            canvas.Height = 4 * KeyHeight + 3 * Gap;
        }
        else
        {
            for (var d = 1; d <= 9; d++) Place(canvas, AddKey(d), d - 1, 0, 1);
            Place(canvas, AddKey(0), 9, 0, 1);
            Place(canvas, AddKey(null), 10, 0, 1);
            canvas.Width = 11 * KeyWidth + 10 * Gap;
            canvas.Height = KeyHeight;
        }
        Child = canvas;
        ApplyLanguage();
    }

    /// <summary>The digits drawn faint (used up). They stay pressable.</summary>
    public void Dim(IReadOnlySet<int> digits)
    {
        dimmed = digits;
        Apply();
    }

    public void SetLook(CodeLook newLook)
    {
        look = newLook;
        Apply();
    }

    /// <summary>The erase key's accessible name and tooltip in the active language.</summary>
    public void ApplyLanguage()
    {
        var erase = keys.First(k => k.Digit is null).Button;
        var name = WindowText.KeypadErase;
        AutomationProperties.SetName(erase, name);
        erase.ToolTip = name;
    }

    Key AddKey(int? digit)
    {
        var button = CodeRole.NewKey(Feedback.LiveDark);
        CodeRole.Set(button, CodeRole.Key);
        var tag = new Border { IsHitTestVisible = false };
        var shade = new Border { Background = TagShade, IsHitTestVisible = false };
        var outline = new Border { BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(3), IsHitTestVisible = false };
        var text = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        var glyph = new Path
        {
            Data = EraseShape, Width = 22, Height = 16, StrokeThickness = 1.8, Stretch = Stretch.None,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
        };
        // The shade is a child of the tag's grid: it darkens the art only, never the digit above it.
        var art = new Grid { IsHitTestVisible = false };
        art.Children.Add(tag);
        art.Children.Add(shade);
        var content = new Grid();
        content.Children.Add(art);
        content.Children.Add(outline);
        content.Children.Add(text);
        content.Children.Add(glyph);
        button.Content = content;
        if (digit is { } d)
        {
            text.Text = d.ToString(CultureInfo.InvariantCulture);
            text.SetResourceReference(TextBlock.FontFamilyProperty, "SignFont");
            glyph.Visibility = Visibility.Collapsed;
            AutomationProperties.SetName(button, text.Text);
            button.Click += (_, _) => DigitPressed?.Invoke(this, d);
        }
        else
        {
            text.Visibility = Visibility.Collapsed;
            button.Click += (_, _) => ErasePressed?.Invoke(this, EventArgs.Empty);
        }
        var key = new Key(digit, button, tag, outline, text, glyph);
        keys.Add(key);
        return key;
    }

    static void Place(Canvas canvas, Key key, int column, int row, int span)
    {
        key.Button.Width = span * KeyWidth + (span - 1) * Gap;
        key.Button.Height = KeyHeight;
        Canvas.SetLeft(key.Button, column * (KeyWidth + Gap));
        Canvas.SetTop(key.Button, row * (KeyHeight + Gap));
        canvas.Children.Add(key.Button);
    }

    // Everything the look decides is set here for every look, so switching back and forth leaves nothing behind.
    void Apply()
    {
        if (look is not { } shown) return;
        var paper = shown == CodeLook.Paper;
        var glass = shown == CodeLook.Glass;
        // The dark face is the amber tag key; the keypad has one face so far.
        var amber = face == KeypadFace.AmberTag;
        Padding = new Thickness(Pad);
        CornerRadius = new CornerRadius(glass ? GlassInk.PlateRadius : 0);
        Background = glass ? GlassInk.Plate : paper ? null : darkPlate ??= ArtBrush.Fill(ArtNames.ListBackgroundDouble, ArtWidths.Plate);
        Effect = paper || glass ? null : MurderMachine.ShadowEffect;
        ShowGlassEdge(glass);
        foreach (var key in keys)
        {
            Motion.SetFeedback(key.Button, LookTokens.Feedback(shown));
            var faint = key.Digit is { } d && dimmed.Contains(d);
            ((UIElement)key.Tag.Parent).Visibility = paper || glass ? Visibility.Collapsed : Visibility.Visible;
            if (!paper && !glass) key.Tag.Background ??= ArtBrush.Fill(ArtNames.TagBase);
            // The outline is Paper's ink box and the Glass key face.
            key.Outline.Background = glass ? GlassInk.KeyFace : null;
            key.Outline.BorderThickness = new Thickness(glass ? 1 : 1.5);
            key.Outline.CornerRadius = new CornerRadius(glass ? GlassInk.KeyRadius : 3);
            key.Outline.BorderBrush = glass ? GlassInk.KeyBorder : PaperInk.Line;
            key.Outline.Visibility = paper || glass ? Visibility.Visible : Visibility.Collapsed;
            key.Text.ClearValue(Typography.NumeralAlignmentProperty);
            if (glass)
            {
                GlassInk.Digits(key.Text);
                key.Text.Foreground = faint ? GlassInk.Faint : GlassInk.Ink;
                key.Text.Opacity = 1;
                key.Text.Effect = null;
                key.Glyph.Stroke = GlassInk.Ink;
                key.Glyph.Effect = null;
            }
            else if (paper)
            {
                key.Text.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFont");
                key.Text.FontWeight = FontWeights.Bold;
                key.Text.Foreground = faint ? PaperInk.Faint : PaperInk.Ink;
                key.Text.Opacity = 1;
                key.Text.Effect = null;
                key.Glyph.Stroke = PaperInk.Ink;
                key.Glyph.Effect = null;
            }
            else
            {
                key.Text.SetResourceReference(TextBlock.FontFamilyProperty, "SignFont");
                key.Text.FontWeight = FontWeights.SemiBold;
                key.Text.Foreground = amber ? Amber : Brushes.White;
                key.Text.Opacity = faint ? 0.32 : 1;
                key.Text.Effect = faint ? null : DigitGlow;
                key.Glyph.Stroke = Amber;
                key.Glyph.Effect = GlyphGlow;
            }
            key.Text.FontSize = paper ? 18 : 20;
        }
    }

    // The Glass plate's 1 px edge, drawn on the canvas over the padding (the plate is filled to its rim under it): a border around
    // the padding would be rounded to whole device pixels and grow the 150 x 164 pad.
    void ShowGlassEdge(bool glass)
    {
        if (glass && glassEdge is null)
        {
            glassEdge = new Border
            {
                Width = canvas.Width + 2 * Pad, Height = canvas.Height + 2 * Pad, BorderThickness = new Thickness(1),
                BorderBrush = GlassInk.PlateLine, CornerRadius = new CornerRadius(GlassInk.PlateRadius), IsHitTestVisible = false,
            };
            Canvas.SetLeft(glassEdge, -Pad);
            Canvas.SetTop(glassEdge, -Pad);
            canvas.Children.Insert(0, glassEdge);
        }
        if (glassEdge is not null) glassEdge.Visibility = glass ? Visibility.Visible : Visibility.Collapsed;
    }
}
