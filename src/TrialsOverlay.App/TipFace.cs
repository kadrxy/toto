using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// What a tooltip looks like in the app (the owner's wish, 2026-12-29: Windows' own white box stood on both dark themes): the root of the
/// <see cref="ToolTip"/> template in the two theme dictionaries, whose implicit style every tooltip of the app takes. The theme gives the
/// plate; this part writes the text, its first line as the name and the lines after a break as the softer hint under it, in the font and
/// at the size the shell is drawn in: a tooltip is a window of its own and takes neither from the element it belongs to.
/// </summary>
public sealed class TipFace : Border
{
    /// <summary>The widest a line gets before it wraps, at 100 %.</summary>
    public const double TextWidth = 300;

    /// <summary>The space between a tooltip and its element, and the width from which an element is a line of text rather than a button.</summary>
    const double Gap = 8, Line = 260;

    public static readonly DependencyProperty TargetProperty = DependencyProperty.Register(
        nameof(Target), typeof(UIElement), typeof(TipFace), new PropertyMetadata(null, (face, _) => ((TipFace)face).Follow()));

    public static readonly DependencyProperty SaysProperty = DependencyProperty.Register(
        nameof(Says), typeof(object), typeof(TipFace), new PropertyMetadata(null, (face, _) => ((TipFace)face).Write()));

    /// <summary>Under its element: centred under a button, from the left edge of a line of text; above it where the screen ends.</summary>
    public static CustomPopupPlacementCallback Under { get; } = (tip, element, _) =>
    {
        var x = element.Width > Line ? 0 : (element.Width - tip.Width) / 2;
        return new[]
        {
            new CustomPopupPlacement(new Point(x, element.Height + Gap), PopupPrimaryAxis.Horizontal),
            new CustomPopupPlacement(new Point(x, -tip.Height - Gap), PopupPrimaryAxis.Horizontal),
        };
    };

    /// <summary>The element the tooltip belongs to.</summary>
    public UIElement? Target
    {
        get => (UIElement?)GetValue(TargetProperty);
        set => SetValue(TargetProperty, value);
    }

    /// <summary>The tooltip's content, a text.</summary>
    public object? Says
    {
        get => GetValue(SaysProperty);
        set => SetValue(SaysProperty, value);
    }

    /// <summary>Windows waits a second before the first tooltip; the rail's icons have no other word. Once, at the app's start.</summary>
    public static void ShowSooner() =>
        ToolTipService.InitialShowDelayProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(400));

    void Follow()
    {
        if (Target is FrameworkElement element && element.TryFindResource("UiFont") is FontFamily font) TextElement.SetFontFamily(this, font);
        else ClearValue(TextElement.FontFamilyProperty);
        var scale = ScaleOf(Target);
        LayoutTransform = scale == 1 ? Transform.Identity : new ScaleTransform(scale, scale);
    }

    // The size the shell round the element is drawn at; an icon's own scaling is not asked for.
    static double ScaleOf(DependencyObject? element)
    {
        ShellView? shell = null;
        Visual? root = null;
        for (var at = element; at is Visual visual; at = VisualTreeHelper.GetParent(at))
        {
            root = visual;
            shell ??= at as ShellView;
        }
        if (shell is null || root is null || ReferenceEquals(shell, root) || shell.TransformToAncestor(root) is not Transform { Value: var drawn }) return 1;
        var scale = Math.Abs(drawn.M11);
        return double.IsFinite(scale) && Math.Abs(scale - 1) > 0.01 ? Math.Clamp(scale, 0.75, 4) : 1;
    }

    void Write()
    {
        var text = Says?.ToString() ?? "";
        var end = text.IndexOf('\n');
        var flow = TextScript.HasArabicLetter(text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var name = Of(end < 0 ? text : text[..end], "Text", 12.5, flow);
        if (end < 0)
        {
            Child = name;
            return;
        }
        name.FontWeight = FontWeights.SemiBold;
        var hint = Of(text[(end + 1)..], "Muted", 12, flow);
        hint.Margin = new Thickness(0, 3, 0, 0);
        Child = new StackPanel { Children = { name, hint } };
    }

    static TextBlock Of(string text, string ink, double size, FlowDirection flow)
    {
        var block = new TextBlock { Text = text, FontSize = size, MaxWidth = TextWidth, TextWrapping = TextWrapping.Wrap, FlowDirection = flow };
        block.SetResourceReference(TextBlock.ForegroundProperty, ink);
        return block;
    }
}
