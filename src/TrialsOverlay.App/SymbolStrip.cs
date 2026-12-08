using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// A row of small Beguile symbol icons (the saved code on one line). Dark looks draw the bundled <c>cluesmall_*</c> art;
/// the paper look draws it as ink through <see cref="SymbolInk"/>. Every icon has an accessible name and a tooltip.
/// </summary>
internal static class SymbolStrip
{
    /// <summary>Builds the row: icons <paramref name="size"/> px square with <paramref name="gap"/> px between them.</summary>
    public static StackPanel Build(IReadOnlyList<string> keys, double size, double gap, bool paper)
    {
        // The code is data: it reads left to right in every language.
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center };
        for (var i = 0; i < keys.Count; i++)
        {
            var name = WindowText.BeguileSymbol(keys[i]);
            var margin = new Thickness(i == 0 ? 0 : gap, 0, 0, 0);
            FrameworkElement icon;
            var mask = paper ? SymbolInk.Mask(keys[i]) : null;
            if (mask is not null)
                icon = new Rectangle { Width = size, Height = size, Fill = PaperInk.Ink, Opacity = 0.94, OpacityMask = mask };
            else
            {
                var image = new Image { Width = size, Height = size, Stretch = Stretch.Uniform, Source = Art.Image(ArtNames.BeguileSymbol(keys[i])) };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                icon = image;
            }
            icon.Margin = margin;
            icon.ToolTip = name;
            AutomationProperties.SetName(icon, name);
            row.Children.Add(icon);
        }
        return row;
    }
}
