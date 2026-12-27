using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TrialsOverlay.App;

/// <summary>
/// A row of equal options of which one is picked (Ayarlar > Düzen: the island's size, the panel's size, per row and direction): the look
/// of the settings page's segmented control (a track, a fill under the picked option, both styled by the theme), built in code for any
/// number of options.
/// The options run left to right in every language (sizes and counts are an ordered scale, like the miniature's data). Tab enters the row
/// once; Left and Right pick the previous and the next option (<see cref="HandleKey"/>: the row's own, not WPF's directional focus, which
/// only moves focus), cycling at the ends.
/// </summary>
public sealed class SegmentRow : UserControl
{
    static int rows;

    readonly Grid host = new();
    readonly Border fill;
    readonly List<RadioButton> options = new();
    int selected;
    bool setting;

    public SegmentRow(int count)
    {
        count = Math.Max(1, count);
        FlowDirection = FlowDirection.LeftToRight;
        var group = "SegmentRow" + ++rows;
        for (var i = 0; i < count; i++) host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fill = new Border
        {
            Width = 0,
            HorizontalAlignment = HorizontalAlignment.Left,
            IsHitTestVisible = false,
            Visibility = Visibility.Hidden,
        };
        fill.SetResourceReference(StyleProperty, "SegRowFill");
        Grid.SetColumnSpan(fill, count);
        host.Children.Add(fill);
        for (var i = 0; i < count; i++)
        {
            var index = i;
            var option = new RadioButton { GroupName = group, FontSize = 13 };
            option.SetResourceReference(StyleProperty, "SegTab");
            Grid.SetColumn(option, i);
            option.Checked += (_, _) => OnChecked(index);
            options.Add(option);
            host.Children.Add(option);
        }
        KeyboardNavigation.SetTabNavigation(host, KeyboardNavigationMode.Once);
        KeyboardNavigation.SetDirectionalNavigation(host, KeyboardNavigationMode.Cycle);
        host.SizeChanged += (_, _) => PlaceFill(false);
        options[0].IsChecked = true;
        var track = new PageCard { Child = host };
        track.SetResourceReference(StyleProperty, "SegRowBar");
        Content = track;
    }

    /// <summary>The options, left to right.</summary>
    public IReadOnlyList<RadioButton> Options => options;

    /// <summary>The picked option's index. Setting it clamps, puts the fill under the option at once and raises nothing.</summary>
    public int Selected
    {
        get => selected;
        set
        {
            selected = Math.Clamp(value, 0, options.Count - 1);
            setting = true;
            try
            {
                options[selected].IsChecked = true;
            }
            finally
            {
                setting = false;
            }
            PlaceFill(false);
        }
    }

    /// <summary>A user's pick (an option checked by a click or an arrow key, not by <see cref="Selected"/>): its index; the fill slides.</summary>
    public event Action<int>? Picked;

    /// <summary>The text and the accessible name of each option (as many as there are options; a short list leaves the rest as they were).</summary>
    public void SetLabels(IReadOnlyList<string> labels)
    {
        for (var i = 0; i < options.Count && i < labels.Count; i++)
        {
            options[i].Content = labels[i];
            AutomationProperties.SetName(options[i], labels[i]);
        }
    }

    /// <summary>
    /// Left picks the option before the picked one and Right the one after it (the options run left to right in every language),
    /// wrapping at the ends: the option is checked (so <see cref="Picked"/> is raised and the fill slides) and takes the focus. Any other
    /// key is not the row's: false.
    /// </summary>
    public bool HandleKey(Key key)
    {
        var step = key switch { Key.Right => 1, Key.Left => -1, _ => 0 };
        if (step == 0) return false;
        var next = (selected + step + options.Count) % options.Count;
        options[next].IsChecked = true;
        options[next].Focus();
        return true;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (HandleKey(e.Key)) e.Handled = true;
        else base.OnPreviewKeyDown(e);
    }

    void OnChecked(int index)
    {
        if (setting) return;
        selected = index;
        PlaceFill(true);
        Picked?.Invoke(index);
    }

    // The fill under the picked option; a user's pick slides it, a re-layout or a set puts it there at once.
    void PlaceFill(bool slide)
    {
        var option = options[selected];
        if (option.ActualWidth <= 0 || !option.IsDescendantOf(host)) return;
        var x = option.TransformToAncestor(host).Transform(new Point(0, 0)).X;
        fill.Visibility = Visibility.Visible;
        if (slide) Motion.SlideTo(fill, x, option.ActualWidth);
        else Motion.Place(fill, x, option.ActualWidth);
    }
}
