using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace TrialsOverlay.App;

/// <summary>
/// An on/off switch: a 44 x 24 track and an 18 px knob. On is the app's red accent, off a faint white; the knob slides in
/// 150 ms (ease-out), at once when the system has animations off. It is a <see cref="ToggleButton"/>, so a click, Space and
/// the accessible toggle pattern all work; it takes keyboard focus and shows the app's white focus frame for the keyboard.
/// </summary>
public sealed class ToggleSwitch : ToggleButton
{
    const double TrackWidth = 44, TrackHeight = 24, KnobSize = 18, Inset = 3;
    static readonly Brush Off = SpacedText.Hex("#33FFFFFF");
    static readonly Brush FallbackOn = SpacedText.Hex("#EF4444");

    readonly Border track = new() { Width = TrackWidth, Height = TrackHeight, CornerRadius = new CornerRadius(TrackHeight / 2) };
    readonly Ellipse knob = new()
    {
        Width = KnobSize, Height = KnobSize, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(Inset, 0, 0, 0), IsHitTestVisible = false,
    };
    readonly TranslateTransform slide = new();
    Action<bool>? changed;
    readonly Border ring = new()
    {
        BorderBrush = Brushes.White, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(15), Margin = new Thickness(-3),
        IsHitTestVisible = false, Visibility = Visibility.Collapsed,
    };

    public ToggleSwitch()
    {
        Focusable = true;
        FocusVisualStyle = null;
        SetResourceReference(CursorProperty, "PointerCursor"); // the app's cursor (the game's hand or the system's)
        Width = TrackWidth;
        Height = TrackHeight;
        VerticalAlignment = VerticalAlignment.Center;
        // The template is only the content; the switch draws itself.
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        Template = new ControlTemplate(typeof(ToggleSwitch)) { VisualTree = presenter };
        knob.RenderTransform = slide;
        var face = new Grid();
        face.Children.Add(track);
        face.Children.Add(knob);
        face.Children.Add(ring);
        Content = face;
        Apply(false);
        Checked += (_, _) => Changed();
        Unchecked += (_, _) => Changed();
        Loaded += (_, _) => Apply(false);
        GotKeyboardFocus += (_, _) =>
        {
            if (InputManager.Current.MostRecentInputDevice is KeyboardDevice) ring.Visibility = Visibility.Visible;
        };
        LostKeyboardFocus += (_, _) => ring.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Puts the switch at <paramref name="on"/> without calling anything, then hands every later change (a click, Space, the accessible
    /// toggle) to <paramref name="pick"/>. A later bind replaces it.
    /// </summary>
    public void Bind(bool on, Action<bool> pick)
    {
        changed = null;
        IsChecked = on;
        changed = pick;
    }

    void Changed()
    {
        Apply(true);
        changed?.Invoke(IsChecked == true);
    }

    // The track colour, and the knob to its end; animated only for a user's change on a shown switch.
    void Apply(bool animate)
    {
        var on = IsChecked == true;
        track.Background = on ? TryFindResource("Red") as Brush ?? FallbackOn : Off;
        var to = on ? TrackWidth - KnobSize - 2 * Inset : 0;
        if (animate && Motion.Animates && IsLoaded)
        {
            slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(to, new Duration(TimeSpan.FromMilliseconds(150)))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            });
            return;
        }
        slide.BeginAnimation(TranslateTransform.XProperty, null);
        slide.X = to;
    }
}
