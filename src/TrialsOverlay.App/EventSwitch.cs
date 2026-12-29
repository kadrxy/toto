using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The plan's switch for the event tokens: a pill with the token, the XP they give and a small track. Off, the way to the goal is counted
/// without them: the token and its XP are faint, the XP is struck out and the knob is at the track's start.
/// </summary>
internal sealed class EventSwitch : ToggleButton
{
    const double TrackWidth = 26, TrackHeight = 14, KnobSize = 10, Travel = TrackWidth - TrackHeight, Faint = 0.45;

    static readonly Brush Fill = SpacedText.Hex("#59000000");
    static readonly Brush HoverFill = SpacedText.Hex("#80000000");
    static readonly Brush Edge = SpacedText.Hex("#24FFFFFF");
    static readonly Brush OnEdge = SpacedText.Hex("#8CFFADAD");
    static readonly Brush On = SpacedText.Hex("#B84A5C");
    static readonly Brush Off = SpacedText.Hex("#40FFFFFF");
    static readonly Brush Ink = SpacedText.Hex("#FFC2C2");

    readonly TextBlock text = ProgressParts.Figures("", 13, FontWeights.SemiBold, Ink);
    readonly TokenIcon icon = new(TokenKind.Event, 18);
    readonly Border face, track;
    readonly Border ring = new()
    {
        BorderBrush = Brushes.White, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(17), Margin = new Thickness(-3),
        IsHitTestVisible = false, Visibility = Visibility.Collapsed,
    };
    readonly TranslateTransform slide = new();
    bool filling;

    /// <summary>The player switched it.</summary>
    public event Action<bool>? Picked;

    public EventSwitch()
    {
        FocusVisualStyle = null;
        FlowDirection = FlowDirection.LeftToRight;
        VerticalAlignment = VerticalAlignment.Center;
        SetResourceReference(CursorProperty, "PointerCursor");
        Template = new ControlTemplate(typeof(EventSwitch)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };
        text.Margin = new Thickness(6, 0, 9, 0);
        track = new Border
        {
            Width = TrackWidth, Height = TrackHeight, CornerRadius = new CornerRadius(TrackHeight / 2), VerticalAlignment = VerticalAlignment.Center,
            Child = new Ellipse
            {
                Width = KnobSize, Height = KnobSize, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness((TrackHeight - KnobSize) / 2, 0, 0, 0), RenderTransform = slide,
            },
        };
        face = new Border
        {
            Height = 28, CornerRadius = new CornerRadius(14), Padding = new Thickness(7, 0, 8, 0), BorderThickness = new Thickness(1),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { icon, text, track } },
        };
        Content = new Grid { Children = { face, ring } };
        Paint(false);
        Checked += (_, _) => Switched(true);
        Unchecked += (_, _) => Switched(false);
        MouseEnter += (_, _) => face.Background = HoverFill;
        MouseLeave += (_, _) => face.Background = Fill;
        GotKeyboardFocus += (_, _) =>
            ring.Visibility = InputManager.Current.MostRecentInputDevice is KeyboardDevice ? Visibility.Visible : Visibility.Collapsed;
        LostKeyboardFocus += (_, _) => ring.Visibility = Visibility.Collapsed;
    }

    /// <summary>Whether the tokens are counted and the XP they give, in the active language.</summary>
    public void Show(bool on, int xp)
    {
        filling = true;
        if (IsChecked != on) IsChecked = on;
        filling = false;
        text.Text = $"+{ProgressParts.Number(xp)} {WindowText.ProgressXp}";
        ToolTip = WindowText.PlanUseEvents;
        AutomationProperties.SetName(this, WindowText.PlanUseEvents);
        AutomationProperties.SetHelpText(this, text.Text);
    }

    void Switched(bool on)
    {
        Paint(!filling);
        if (!filling) Picked?.Invoke(on);
    }

    void Paint(bool animate)
    {
        var on = IsChecked == true;
        face.Background = IsMouseOver ? HoverFill : Fill;
        face.BorderBrush = on ? OnEdge : Edge;
        track.Background = on ? On : Off;
        icon.Opacity = on ? 1 : Faint;
        text.Opacity = on ? 1 : 0.6;
        text.TextDecorations = on ? null : TextDecorations.Strikethrough;
        slide.BeginAnimation(TranslateTransform.XProperty, null);
        var to = on ? Travel : 0;
        slide.X = to;
        if (animate && Motion.Animates && IsLoaded)
            slide.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(Travel - to, to, new Duration(TimeSpan.FromMilliseconds(150))) { EasingFunction = Motion.OutCurve, FillBehavior = FillBehavior.Stop });
    }
}
