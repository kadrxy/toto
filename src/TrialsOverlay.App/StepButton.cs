using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace TrialsOverlay.App;

/// <summary>A square button of the theme's secondary look that repeats while it is held.</summary>
public sealed class StepButton : RepeatButton
{
    readonly Border face;
    readonly Border ring;
    bool atEnd;

    /// <summary>No step is left this way: it looks disabled but keeps the keyboard.</summary>
    public bool AtEnd
    {
        set
        {
            if (atEnd == value) return;
            atEnd = value;
            Paint();
        }
    }

    /// <summary>The button was let go.</summary>
    public event Action? Released;

    public StepButton(Geometry figure)
    {
        // Every step draws the page: slower than the keyboard's own repeat.
        Interval = 90;
        Width = Height = 32;
        FocusVisualStyle = null;
        SetResourceReference(CursorProperty, "PointerCursor");
        Template = new ControlTemplate(typeof(RepeatButton)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };
        // The theme's buttons are a step less round than its cards.
        var round = FindResource("GlassRadius") is CornerRadius card ? card.TopLeft * 0.7 : 8;
        face = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(round), Child = ProgressParts.Icon(figure, 15, InkScale.Active.At(0xFF)) };
        ring = new Border
        {
            BorderBrush = Brushes.White, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(round + 3), Margin = new Thickness(-3),
            IsHitTestVisible = false, Visibility = Visibility.Collapsed,
        };
        Content = new Grid { Children = { face, ring } };
        MouseEnter += (_, _) => Paint();
        MouseLeave += (_, _) => Paint();
        GotKeyboardFocus += (_, _) =>
            ring.Visibility = InputManager.Current.MostRecentInputDevice is KeyboardDevice ? Visibility.Visible : Visibility.Collapsed;
        LostKeyboardFocus += (_, _) => ring.Visibility = Visibility.Collapsed;
        Paint();
    }

    protected override void OnIsPressedChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnIsPressedChanged(e);
        Paint();
        if (!IsPressed) Released?.Invoke();
    }

    void Paint()
    {
        face.Opacity = atEnd ? 0.45 : 1;
        var hover = !atEnd && IsMouseOver;
        face.Background = Fill("SecondaryBack" + (!atEnd && IsPressed ? "Pressed" : hover ? "Hover" : "Idle"));
        face.BorderBrush = Fill("SecondaryBorder" + (hover ? "Hover" : "Idle"));
    }

    Brush? Fill(string key) => TryFindResource(key + "Color") is Color color ? new SolidColorBrush(color).Frozen() : null;
}
