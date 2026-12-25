using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TrialsOverlay.App;

/// <summary>
/// One card of a picker: a button holding the content on a rounded panel. A picked card gets the accent outline (with the
/// look's glow) and the <see cref="PickBadge"/>; hover and keyboard focus light the outline; a press shrinks the card a
/// little. Colours fade in 150 ms (instantly when the system has animations off); the dimming of a card that is not lit changes at
/// once: a card can be large, and the app draws in software. The colours, radius, outline and shade are the theme's
/// (<see cref="PickLook"/>, <c>CardShade</c>).
/// </summary>
internal sealed class PickCard
{
    readonly PickLook _look;
    readonly PageCard _box;
    readonly SolidColorBrush _boxBack;
    readonly SolidColorBrush _boxEdge;
    readonly Border _frame;
    readonly SolidColorBrush _outline = new(Colors.Transparent);
    readonly System.Windows.Shapes.Rectangle _ring;
    readonly FrameworkElement _badge;
    readonly ScaleTransform _scale = new(1, 1);
    readonly SoftShadow? _glow;
    bool _picked;

    public Button Button { get; }

    public PickCard(UIElement content, Thickness padding, PickLook look)
    {
        _look = look;
        _boxBack = new SolidColorBrush(look.Idle);
        _boxEdge = new SolidColorBrush(look.Edge);
        var ringHost = new Grid();
        ringHost.Children.Add(content);
        _box = new PageCard
        {
            Background = _boxBack,
            BorderBrush = _boxEdge,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(look.Radius),
            TopLine = look.TopLine,
            Padding = padding,
            Child = ringHost,
        };
        // A soft shadow under the card: the theme's CardShade (none in Modern), lighter here and with this card's corners.
        var shade = new SoftShadow
        {
            Style = (Style)Application.Current.FindResource("CardShade"),
            Color = Color.FromArgb(0x59, 0, 0, 0),
            CornerRadius = look.Radius,
        };
        _frame = new Border
        {
            BorderBrush = _outline,
            BorderThickness = new Thickness(look.FrameWidth),
            CornerRadius = new CornerRadius(look.Radius - look.FrameInset),
            Margin = new Thickness(look.FrameInset),
            IsHitTestVisible = false,
        };
        // The picked outline's glow, under the outline. Its strength is the look's alpha, in hundredths (0x38: 0.22); a clear glow is none.
        var glow = look.Glow;
        if (glow.A > 0)
            _glow = new SoftShadow
            {
                Color = SoftShadow.DropColor(Color.FromRgb(glow.R, glow.G, glow.B), Math.Round(glow.A / 255.0, 2)),
                Radius = 18,
                Rim = look.FrameWidth,
                CornerRadius = look.Radius - look.FrameInset,
                Margin = new Thickness(look.FrameInset),
                Visibility = Visibility.Collapsed,
            };
        // A thin white ring just outside the outline: the keyboard focus cue, shown only on the focused card that is also
        // picked, where the outline is already the accent.
        _ring = new System.Windows.Shapes.Rectangle
        {
            Stroke = Brushes.White,
            StrokeThickness = 1,
            Margin = new Thickness(look.RingInset),
            RadiusX = look.RingRadius,
            RadiusY = look.RingRadius,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        _badge = PickBadge.Create();

        var root = new Grid { RenderTransform = _scale, RenderTransformOrigin = new Point(0.5, 0.5) };
        root.Children.Add(shade);
        root.Children.Add(_box);
        if (_glow is not null) root.Children.Add(_glow);
        root.Children.Add(_frame);
        root.Children.Add(_ring);
        root.Children.Add(_badge);

        Button = new Button { Content = root };
        Button.SetResourceReference(FrameworkElement.StyleProperty, "CardButton");
        Button.SetResourceReference(FrameworkElement.CursorProperty, "PointerCursor");

        Button.MouseEnter += (_, _) => Update(true);
        Button.MouseLeave += (_, _) => { Press(false); Update(true); };
        Button.GotKeyboardFocus += (_, _) => Update(true);
        Button.LostKeyboardFocus += (_, _) => Update(true);
        Button.PreviewMouseLeftButtonDown += (_, _) => Press(true);
        Button.PreviewMouseLeftButtonUp += (_, _) => Press(false);
        Button.LostMouseCapture += (_, _) => Press(false);
        Update(false);
    }

    public bool Picked => _picked;

    public void SetPicked(bool picked, bool animate)
    {
        _picked = picked;
        Update(animate);
    }

    void Press(bool down)
    {
        var to = down ? 0.97 : 1.0;
        if (!Motion.Animates)
        {
            _scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            _scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            _scale.ScaleX = _scale.ScaleY = to;
            return;
        }
        var animation = new DoubleAnimation(to, down ? Motion.PressDown : Motion.PressUp) { EasingFunction = Motion.OutCurve };
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    void Update(bool animate)
    {
        var hover = Button.IsMouseOver;
        var focus = Button.IsKeyboardFocused;
        var lit = _picked || hover || focus;
        // An outline that lies on the card's edge would show the edge through its hover colour: there the edge takes the colour itself. The
        // picked and focus outlines are opaque and cover it.
        var onEdge = _look.FrameInset == 0;
        var outline = _picked ? _look.PickedEdge : focus ? _look.FocusEdge : hover && !onEdge ? _look.HoverEdge : Colors.Transparent;
        var edge = hover && !_picked && onEdge ? _look.HoverEdge : _look.Edge;
        var back = _picked ? _look.Picked : hover ? _look.Hover : _look.Idle;
        _box.Opacity = lit ? 1.0 : _look.IdleOpacity;
        _ring.Visibility = _picked && focus ? Visibility.Visible : Visibility.Collapsed;
        _badge.Visibility = _picked ? Visibility.Visible : Visibility.Collapsed;
        if (_glow is not null) _glow.Visibility = _picked ? Visibility.Visible : Visibility.Collapsed;
        // A card that is not on screen yet (not loaded) has nothing to animate.
        if (!animate || !Motion.Animates || !Button.IsLoaded)
        {
            _outline.BeginAnimation(SolidColorBrush.ColorProperty, null);
            _boxBack.BeginAnimation(SolidColorBrush.ColorProperty, null);
            _glow?.BeginAnimation(UIElement.OpacityProperty, null);
            _boxEdge.BeginAnimation(SolidColorBrush.ColorProperty, null);
            _outline.Color = outline;
            _boxBack.Color = back;
            _boxEdge.Color = edge;
            return;
        }
        // The glow comes with the outline it belongs to: from the strength the outline shows now.
        if (_picked) _glow?.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(_outline.Color.A / 255.0, 1, Motion.Fade) { EasingFunction = Motion.OutCurve });
        _outline.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(outline, Motion.Fade) { EasingFunction = Motion.OutCurve });
        _boxBack.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(back, Motion.Fade) { EasingFunction = Motion.OutCurve });
        _boxEdge.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(edge, Motion.Fade) { EasingFunction = Motion.OutCurve });
    }
}
