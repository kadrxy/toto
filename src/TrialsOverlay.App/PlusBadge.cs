using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The gold TOTO+ badge beside the name of somebody who supports the app.</summary>
public static class PlusBadge
{
    static readonly Brush Gold = Ramp();
    static readonly Brush Ink = SpacedText.Hex("#1F1503");

    // The longest name a line draws whole; a longer one ends in dots.
    const double NameWidth = 200;

    static LinearGradientBrush Ramp()
    {
        var brush = new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#FFE08A"), (Color)ColorConverter.ConvertFromString("#F2A52B"), 90);
        brush.Freeze();
        return brush;
    }

    /// <summary>The badge, <paramref name="height"/> high.</summary>
    public static Border Make(double height)
    {
        var badge = new Border
        {
            Height = height, CornerRadius = new CornerRadius(height / 2), Background = Gold, Padding = new Thickness(height * 0.4, 0, height * 0.4, 0),
            VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight,
            Child = new TextBlock
            {
                Text = WindowText.Plus, FontFamily = Art.UiFont, FontSize = height * 0.6, FontWeight = FontWeights.ExtraBold, Foreground = Ink,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        AutomationProperties.SetAutomationId(badge, "plus-badge");
        return badge;
    }

    /// <summary>A player's name with the badge after it; the badge alone for a player whose name is not known.</summary>
    public static StackPanel Person(string? name, double size)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        if (name is not null)
        {
            var text = Name(name, size);
            text.SetResourceReference(TextBlock.ForegroundProperty, "Text");
            text.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
            text.Margin = new Thickness(0, 0, 8, 0);
            row.Children.Add(text);
        }
        row.Children.Add(Make(size + 3));
        return row;
    }

    // A player's text: it reads in its own direction and is never a word of ours.
    static TextBlock Name(string name, double size) => new()
    {
        Text = name, FontFamily = Art.UiFont, FontSize = size, FontWeight = FontWeights.Bold, Foreground = Brushes.White, MaxWidth = NameWidth,
        TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
    };
}
