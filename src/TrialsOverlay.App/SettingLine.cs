using System.Windows;
using System.Windows.Controls;

namespace TrialsOverlay.App;

/// <summary>One line of a piece's settings (Düzen): its label, under it what an icon row has picked, and the control at the line's end.</summary>
public sealed class SettingLine : Grid
{
    const double LabelWidth = 108;

    readonly TextBlock label = Wrapped(13, FontWeights.SemiBold);
    readonly TextBlock note = Wrapped(11.5, FontWeights.Medium);

    public SettingLine(FrameworkElement control)
    {
        MinHeight = 34;
        Margin = new Thickness(0, 8, 0, 0);
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(LabelWidth) });
        ColumnDefinitions.Add(new ColumnDefinition());
        note.Opacity = 0.62;
        note.Visibility = Visibility.Collapsed;
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), Children = { label, note } };
        control.VerticalAlignment = VerticalAlignment.Center;
        SetColumn(control, 1);
        Children.Add(texts);
        Children.Add(control);
    }

    public string Label => label.Text;

    public string Note => note.Text;

    public void Say(string text, string? picked = null)
    {
        label.Text = text;
        note.Text = picked ?? "";
        note.Visibility = picked is null ? Visibility.Collapsed : Visibility.Visible;
    }

    static TextBlock Wrapped(double size, FontWeight weight)
    {
        var block = ProgressParts.Text("", size, weight);
        block.TextTrimming = TextTrimming.None;
        block.TextWrapping = TextWrapping.Wrap;
        return block;
    }
}
