using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace TrialsOverlay.App;

/// <summary>One thing a piece says over the game (Düzen's İçerik): an eye and its name; switched off the eye is crossed out and both are faint.</summary>
public sealed class ChoiceChip : ToggleButton
{
    const double Faint = 0.5;

    static readonly Brush Plain = SpacedText.Hex("#33000000");
    static readonly Brush Hover = SpacedText.Hex("#1FFFFFFF");
    static readonly Brush On = SpacedText.Hex("#29FFFFFF");
    static readonly Brush OnHover = SpacedText.Hex("#38FFFFFF");
    static readonly Brush Edge = SpacedText.Hex("#24FFFFFF");
    static readonly Brush OnEdge = SpacedText.Hex("#54FFFFFF");

    readonly TextBlock text = ProgressParts.Text("", 12.5, FontWeights.SemiBold);
    readonly FrameworkElement said = ProgressParts.Icon(HudFigures.Said(true), 14, InkScale.Active.At(0xFF));
    readonly FrameworkElement left = ProgressParts.Icon(HudFigures.Said(false), 14, InkScale.Active.At(0xFF));
    readonly StackPanel inside;
    readonly Border face;
    readonly Border ring = new()
    {
        BorderBrush = Brushes.White, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(17), Margin = new Thickness(-3),
        IsHitTestVisible = false, Visibility = Visibility.Collapsed,
    };
    bool filling;

    /// <summary>The player pressed it.</summary>
    public event Action? Picked;

    public ChoiceChip()
    {
        FocusVisualStyle = null;
        SetResourceReference(CursorProperty, "PointerCursor");
        Template = new ControlTemplate(typeof(ChoiceChip)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };
        text.Margin = new Thickness(6, 0, 0, 0);
        inside = new StackPanel { Orientation = Orientation.Horizontal, Children = { new Grid { Children = { said, left } }, text } };
        face = new Border { Height = 28, CornerRadius = new CornerRadius(14), Padding = new Thickness(9, 0, 11, 0), BorderThickness = new Thickness(1), Child = inside };
        Content = new Grid { Children = { face, ring } };
        Checked += (_, _) => Switched();
        Unchecked += (_, _) => Switched();
        MouseEnter += (_, _) => Paint();
        MouseLeave += (_, _) => Paint();
        GotKeyboardFocus += (_, _) =>
            ring.Visibility = InputManager.Current.MostRecentInputDevice is KeyboardDevice ? Visibility.Visible : Visibility.Collapsed;
        LostKeyboardFocus += (_, _) => ring.Visibility = Visibility.Collapsed;
        Paint();
    }

    /// <summary>Whether the part is said; setting it raises nothing.</summary>
    public bool Said
    {
        get => IsChecked == true;
        set
        {
            filling = true;
            IsChecked = value;
            filling = false;
        }
    }

    public void SetLabel(string label)
    {
        text.Text = label;
        AutomationProperties.SetName(this, label);
    }

    void Switched()
    {
        Paint();
        if (!filling) Picked?.Invoke();
    }

    void Paint()
    {
        var on = IsChecked == true;
        face.Background = on ? IsMouseOver ? OnHover : On : IsMouseOver ? Hover : Plain;
        face.BorderBrush = on ? OnEdge : Edge;
        inside.Opacity = on ? 1 : Faint;
        said.Visibility = on ? Visibility.Visible : Visibility.Hidden;
        left.Visibility = on ? Visibility.Hidden : Visibility.Visible;
    }
}
