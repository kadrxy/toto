using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// WPF has no letter spacing, so spaced capitals are one TextBlock per character. Joined and ideographic scripts
/// (Arabic, CJK: <see cref="TextScript.NeedsWholeRun"/>) are one unspaced run instead, so Arabic letters stay joined.
/// </summary>
internal static class SpacedText
{
    /// <summary>Fills <paramref name="host"/> with <paramref name="text"/> spaced by <paramref name="spacing"/> device-independent pixels.</summary>
    public static void Fill(StackPanel host, string text, double fontSize, Brush foreground, string fontResource, FontWeight weight, double spacing)
    {
        host.Children.Clear();
        host.Orientation = Orientation.Horizontal;
        if (TextScript.NeedsWholeRun(text))
        {
            var run = new TextBlock { Text = text, FontSize = fontSize, FontWeight = weight, Foreground = foreground };
            run.SetResourceReference(TextBlock.FontFamilyProperty, fontResource);
            // The run flows like the language's other text (right to left in Arabic); the panel around it does not move.
            run.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
            host.Children.Add(run);
            return;
        }
        for (var i = 0; i < text.Length; i++)
        {
            var block = new TextBlock
            {
                Text = text[i].ToString(),
                FontSize = fontSize,
                FontWeight = weight,
                Foreground = foreground,
                Margin = new Thickness(0, 0, i == text.Length - 1 ? 0 : spacing, 0),
            };
            block.SetResourceReference(TextBlock.FontFamilyProperty, fontResource);
            host.Children.Add(block);
        }
    }

    /// <summary>A brush from "#RRGGBB" or "#AARRGGBB".</summary>
    public static Brush Hex(string color)
    {
        var value = uint.Parse(color.TrimStart('#'), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
        var alpha = color.Length > 7 ? (byte)(value >> 24) : (byte)255;
        var brush = new SolidColorBrush(Color.FromArgb(alpha, (byte)(value >> 16), (byte)(value >> 8), (byte)value));
        brush.Freeze();
        return brush;
    }
}
