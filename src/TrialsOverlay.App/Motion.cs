using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace TrialsOverlay.App;

/// <summary>The kind of feedback a button gives: the three site kinds also recolour, the two live kinds only glow and scale.</summary>
public enum Feedback { None, Primary, Secondary, Danger, LiveDark, LivePaper }

public enum MotionState { Idle, Hover, Pressed, Focused, Disabled }

/// <summary>
/// Hover glow and press feedback for buttons. Only the template part named Feedback is animated, never the Button
/// itself (layouts already put a RenderTransform and an Effect on buttons). In Idle the part has no Effect and no
/// transform. Every animation starts from the value on screen, so it can be interrupted at any moment, and all of them
/// are skipped when the system has client area animation off.
/// </summary>
public static class Motion
{
    public static readonly DependencyProperty FeedbackProperty = DependencyProperty.RegisterAttached(
        "Feedback", typeof(Feedback), typeof(Motion), new PropertyMetadata(Feedback.None, OnFeedbackChanged));

    static readonly DependencyProperty TrackerProperty = DependencyProperty.RegisterAttached(
        "Tracker", typeof(Tracker), typeof(Motion));

    const double PressedScale = 0.97;
    const double GlowBlur = 12;
    internal static readonly Duration PressDown = new(TimeSpan.FromMilliseconds(100));
    internal static readonly Duration PressUp = new(TimeSpan.FromMilliseconds(150));
    internal static readonly Duration Fade = new(TimeSpan.FromMilliseconds(150));
    static readonly Duration Slide = new(TimeSpan.FromMilliseconds(200));

    public static Feedback GetFeedback(DependencyObject element) => (Feedback)element.GetValue(FeedbackProperty);

    public static void SetFeedback(DependencyObject element, Feedback value) => element.SetValue(FeedbackProperty, value);

    public static bool Animates => SystemParameters.ClientAreaAnimation;

    /// <summary>Shows a state at once, with no animation (the render harness). Focused is the idle look with the focus ring.</summary>
    public static void Show(Button button, MotionState state)
    {
        if (GetFeedback(button) == Feedback.None) return;
        Tracker.Of(button).Apply(state, state == MotionState.Focused, false);
    }

    /// <summary>Moves an indicator to x and width over 200 ms; the first placement, or no animation, is instant.</summary>
    public static void SlideTo(FrameworkElement indicator, double x, double width)
    {
        if (indicator.RenderTransform is not TranslateTransform move || !Animates)
        {
            Place(indicator, x, width);
            return;
        }
        // The animations start from the current X and Width, so both must already be numbers: a first call has no
        // TranslateTransform yet and goes through Place above, which sets them.
        move.BeginAnimation(TranslateTransform.XProperty, Ease(new DoubleAnimation(x, Slide)));
        indicator.BeginAnimation(FrameworkElement.WidthProperty, Ease(new DoubleAnimation(width, Slide)));
    }

    /// <summary>Sets the indicator's position and width at once and stops a running slide.</summary>
    public static void Place(FrameworkElement indicator, double x, double width)
    {
        if (indicator.RenderTransform is not TranslateTransform move)
        {
            move = new TranslateTransform();
            indicator.RenderTransform = move;
        }
        move.BeginAnimation(TranslateTransform.XProperty, null);
        indicator.BeginAnimation(FrameworkElement.WidthProperty, null);
        move.X = x;
        indicator.Width = width;
    }

    static void OnFeedbackChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is Button button && (Feedback)e.NewValue != Feedback.None) Tracker.Of(button);
    }

    // The one easing every animation here shares (cubic, ease out), frozen so it can be reused.
    internal static readonly CubicEase OutCurve = MakeCurve();

    static CubicEase MakeCurve()
    {
        var curve = new CubicEase { EasingMode = EasingMode.EaseOut };
        curve.Freeze();
        return curve;
    }

    static T Ease<T>(T animation) where T : AnimationTimeline
    {
        if (animation is DoubleAnimation d) d.EasingFunction = OutCurve;
        if (animation is ColorAnimation c) c.EasingFunction = OutCurve;
        return animation;
    }

    // One per button: follows the mouse, keyboard and enabled state and moves the Feedback part to match.
    sealed class Tracker
    {
        readonly Button button;
        MotionState state = MotionState.Idle;
        bool ring;
        int version;
        SolidColorBrush? back, border, text;

        Tracker(Button button)
        {
            this.button = button;
            button.MouseEnter += (_, _) => Follow();
            button.MouseLeave += (_, _) => Follow();
            button.IsEnabledChanged += (_, _) => Follow();
            button.LostMouseCapture += (_, _) => Follow();
            button.Loaded += (_, _) => Apply(Current(), ring, false);
            // Button handles these itself (and marks them handled), then sets IsPressed: look at it afterwards.
            foreach (var routed in new[] { UIElement.MouseLeftButtonDownEvent, UIElement.MouseLeftButtonUpEvent, UIElement.MouseMoveEvent,
                         UIElement.KeyDownEvent, UIElement.KeyUpEvent })
                button.AddHandler(routed, new RoutedEventHandler((_, _) => Follow()), true);
            button.GotKeyboardFocus += (_, _) =>
            {
                if (InputManager.Current.MostRecentInputDevice is KeyboardDevice) ShowRing(true);
            };
            button.LostKeyboardFocus += (_, _) => ShowRing(false);
        }

        public static Tracker Of(Button button)
        {
            if (button.GetValue(TrackerProperty) is Tracker tracker) return tracker;
            tracker = new Tracker(button);
            button.SetValue(TrackerProperty, tracker);
            return tracker;
        }

        MotionState Current() =>
            !button.IsEnabled ? MotionState.Disabled : button.IsPressed ? MotionState.Pressed : button.IsMouseOver ? MotionState.Hover : MotionState.Idle;

        void Follow()
        {
            var now = Current();
            // Out of the disabled look at once: the event comes before the template lets its trigger go, so a fade would start from the
            // disabled colours.
            if (now != state) Apply(now, ring, Animates && state != MotionState.Disabled);
        }

        void ShowRing(bool on)
        {
            ring = on;
            if (button.Template?.FindName("FocusRing", button) is UIElement part) part.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        }

        public void Apply(MotionState next, bool showRing, bool animate)
        {
            button.ApplyTemplate();
            var previous = state;
            state = next == MotionState.Focused ? MotionState.Idle : next;
            ShowRing(showRing);
            if (button.Template?.FindName("Feedback", button) is not Border part) return;
            version++;
            int mine = version;
            var kind = GetFeedback(button);
            bool pressed = state == MotionState.Pressed;
            double scale = pressed ? PressedScale : 1;
            var glow = state == MotionState.Hover ? Glow(kind) : null;

            Recolour(part, kind, animate);
            if (!animate)
            {
                part.RenderTransformOrigin = new Point(0.5, 0.5);
                part.RenderTransform = pressed ? new ScaleTransform(scale, scale) : null;
                part.Effect = glow is { } g ? Shadow(g, g.A / 255.0) : null;
                return;
            }

            bool idle = scale == 1 && glow is null;
            var move = Scale(part, scale, previous == MotionState.Pressed ? PressUp : PressDown, idle, mine);
            var halo = part.Effect as DropShadowEffect;
            if (halo is null && glow is not null) part.Effect = halo = Shadow(glow.Value, 0);
            if (halo is not null)
            {
                if (glow is { } c) halo.Color = Color.FromRgb(c.R, c.G, c.B);
                var fade = Ease(new DoubleAnimation(glow is { } t ? t.A / 255.0 : 0, Fade));
                fade.Completed += (_, _) => Settle(part, mine);
                halo.BeginAnimation(DropShadowEffect.OpacityProperty, fade);
            }
            else if (move is null) Settle(part, mine);
        }

        // Scales the part; null when there is nothing to animate (no transform yet and none wanted).
        DoubleAnimation? Scale(Border part, double target, Duration time, bool idle, int mine)
        {
            if (part.RenderTransform is not ScaleTransform scale)
            {
                if (target == 1) return null;
                part.RenderTransformOrigin = new Point(0.5, 0.5);
                part.RenderTransform = scale = new ScaleTransform(1, 1);
            }
            var x = Ease(new DoubleAnimation(target, time));
            if (idle) x.Completed += (_, _) => Settle(part, mine);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, x);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, Ease(new DoubleAnimation(target, time)));
            return x;
        }

        // Back to Idle for good: no Effect and no transform are left on the part.
        void Settle(Border part, int mine)
        {
            if (mine != version || state is MotionState.Hover or MotionState.Pressed) return;
            if (part.Effect is DropShadowEffect { Opacity: > 0 }) return;
            if (part.RenderTransform is ScaleTransform scale && scale.ScaleX != 1) return;
            part.Effect = null;
            part.RenderTransform = null;
        }

        // The site kinds follow their colour table; the live kinds keep the look the layout gave them.
        void Recolour(Border part, Feedback kind, bool animate)
        {
            if (kind is not (Feedback.Primary or Feedback.Secondary or Feedback.Danger)) return;
            // Disabled is the template's look (the style's colours, or the theme's disabled setters): this part's own brushes go,
            // since a local value would win over the template's trigger.
            if (state == MotionState.Disabled)
            {
                part.ClearValue(Border.BackgroundProperty);
                part.ClearValue(Border.BorderBrushProperty);
                part.ClearValue(System.Windows.Documents.TextElement.ForegroundProperty);
                back = border = text = null;
                return;
            }
            string name = kind.ToString();
            bool hover = state == MotionState.Hover, pressed = state == MotionState.Pressed;
            var targetBack = Colour(name + (pressed ? "BackPressed" : hover ? "BackHover" : "BackIdle"));
            var targetBorder = Colour(name + (hover ? "BorderHover" : "BorderIdle"));
            var targetText = Colour(name + (hover ? "TextHover" : "TextIdle"));
            Fill(part, Border.BackgroundProperty, ref back, targetBack, animate);
            Fill(part, Border.BorderBrushProperty, ref border, targetBorder, animate);
            Fill(part, System.Windows.Documents.TextElement.ForegroundProperty, ref text, targetText, animate);
        }

        void Fill(Border part, DependencyProperty property, ref SolidColorBrush? own, Color? target, bool animate)
        {
            if (target is not { } color) return;
            // The template binds the style's shared brush: the part gets a brush of its own before it is changed.
            if (own is null || !ReferenceEquals(part.GetValue(property), own))
            {
                own = new SolidColorBrush(part.GetValue(property) is SolidColorBrush shared ? shared.Color : color);
                part.SetValue(property, own);
            }
            if (animate) own.BeginAnimation(SolidColorBrush.ColorProperty, Ease(new ColorAnimation(color, Fade)));
            else
            {
                own.BeginAnimation(SolidColorBrush.ColorProperty, null);
                own.Color = color;
            }
        }

        Color? Colour(string key) => button.TryFindResource(key + "Color") is Color color ? color : null;

        // The site kinds' glow is the theme's (clear: none, and no effect at all); the live kinds keep their own.
        Color? Glow(Feedback kind) => kind switch
        {
            Feedback.Primary or Feedback.Danger or Feedback.Secondary => Colour(kind + "Glow") is { A: > 0 } glow ? glow : null,
            Feedback.LiveDark => Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF),
            Feedback.LivePaper => Color.FromArgb(0x59, 0xF2, 0xE3, 0xB3),
            _ => null,
        };

        static DropShadowEffect Shadow(Color color, double opacity) => new()
        {
            Color = Color.FromRgb(color.R, color.G, color.B),
            BlurRadius = GlowBlur,
            ShadowDepth = 0,
            Opacity = opacity,
        };
    }
}
