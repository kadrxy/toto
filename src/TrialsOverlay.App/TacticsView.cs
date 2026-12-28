using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// İlerleme's Tactics tab, 1000 x 604: the table of what gives score and XP, the way to A+, the player's own trials by the time to the
/// goal and three limits of the game.
/// </summary>
public sealed partial class TacticsView : UserControl
{
    const double Gap = 14;
    const double LeftWidth = 412;
    const double RightWidth = 1000 - LeftWidth - Gap;
    /// <summary>The inside of a right-hand card: its width without the padding and the edge.</summary>
    const double CardInner = RightWidth - 38;
    const int GrowMs = 300;

    ProgressStore? store;
    bool grows;

    public void Bind(ProgressStore next) => store = next;

    public void Clear() => Content = null;

    /// <summary>Draws the store's state; <paramref name="animate"/> lets the bars grow.</summary>
    public void Refresh(bool animate)
    {
        if (store is null) return;
        grows = animate && Motion.Animates;
        var page = new Grid { Width = 1000, Height = 604 };
        foreach (var width in new[] { LeftWidth, Gap, RightWidth }) page.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width) });
        foreach (var height in new[] { new GridLength(166), new GridLength(Gap), new GridLength(1, GridUnitType.Star), new GridLength(Gap), new GridLength(104) })
            page.RowDefinitions.Add(new RowDefinition { Height = height });
        var table = Put(page, ProgressParts.Card(Table(), new Thickness(18, 12, 18, 8)), 0, 0);
        Grid.SetRowSpan(table, 5);
        Put(page, ProgressParts.Card(APlus(), new Thickness(18, 14, 18, 14)), 2, 0);
        Put(page, ProgressParts.Card(ForYou(store.State), new Thickness(18, 14, 18, 10)), 2, 2);
        Put(page, Tiles(), 2, 4);
        Content = page;
    }

    static T Put<T>(Grid grid, T child, int column = 0, int row = 0) where T : UIElement
    {
        Grid.SetColumn(child, column);
        Grid.SetRow(child, row);
        grid.Children.Add(child);
        return child;
    }

    static Grid Columns(params GridLength[] widths)
    {
        var grid = new Grid();
        foreach (var width in widths) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        return grid;
    }

    static GridLength Px(double width) => new(width);
    static GridLength Star(double share = 1) => new(share, GridUnitType.Star);

    static Brush Muted => InkScale.Active.At(0xB8);
    static Brush Dim => InkScale.Active.At(0x8C);

    /// <summary>Shrinks a row that is too wide for its place in some language; never enlarges it.</summary>
    static Viewbox Fit(FrameworkElement child, HorizontalAlignment side = HorizontalAlignment.Left) => new()
    {
        Child = child, StretchDirection = StretchDirection.DownOnly, Stretch = Stretch.Uniform, HorizontalAlignment = side,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>Lets a bar grow from the left once.</summary>
    void Grow(UIElement bar, int delayMs = 0)
    {
        if (!grows) return;
        var scale = new ScaleTransform(0, 1);
        bar.RenderTransform = scale;
        bar.RenderTransformOrigin = new Point(0, 0.5);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(GrowMs))
        {
            BeginTime = TimeSpan.FromMilliseconds(delayMs),
            EasingFunction = Motion.OutCurve,
        });
    }
}
