using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace TrialsOverlay.App;

/// <summary>
/// One card of a picker: a button holding the content on a rounded panel. A picked card gets a 2 px red outline, a glow and
/// the <see cref="PickBadge"/>; hover and keyboard focus light the outline; a press shrinks the card a little. Colour and
/// opacity changes fade in 150 ms (instantly when the system has animations off).
/// </summary>
internal sealed class PickCard
{
    static readonly Color Red = Color.FromRgb(0xEF, 0x44, 0x44);
    static readonly Color Dim = Color.FromArgb(0x73, 0xFF, 0xFF, 0xFF);
    static readonly Color White = Colors.White;

    readonly Border _box;
    readonly SolidColorBrush _boxBack;
    readonly Border _frame;
    readonly SolidColorBrush _outline = new(Colors.Transparent);
    readonly System.Windows.Shapes.Rectangle _ring;
    readonly FrameworkElement _badge;
    readonly ScaleTransform _scale = new(1, 1);
    readonly Color _idleBack, _hoverBack, _pickedBack;
    readonly double _unlitOpacity;
    readonly DropShadowEffect _glow = new() { Color = Red, BlurRadius = 18, ShadowDepth = 0, Opacity = 0.22 };
    bool _picked;

    public Button Button { get; }

    public PickCard(UIElement content, Thickness padding, double radius, Color idleBack, Color hoverBack, Color pickedBack, double unlitOpacity)
    {
        _idleBack = idleBack;
        _hoverBack = hoverBack;
        _pickedBack = pickedBack;
        _unlitOpacity = unlitOpacity;
        _boxBack = new SolidColorBrush(idleBack);

        var ringHost = new Grid();
        ringHost.Children.Add(content);
        _box = new Border
        {
            Background = _boxBack,
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(radius),
            Padding = padding,
            Child = ringHost,
        };
        // A soft shadow under the card: a blurred dark panel behind it (an Effect on the card itself would redraw the content).
        var shade = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0x59, 0, 0, 0)),
            CornerRadius = new CornerRadius(radius),
            Margin = new Thickness(6, 10, 6, -10),
            Effect = new BlurEffect { Radius = 14 },
            IsHitTestVisible = false,
        };
        _frame = new Border
        {
            BorderBrush = _outline,
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(radius + 2),
            Margin = new Thickness(-2),
            IsHitTestVisible = false,
        };
        // A thin white ring just outside the outline: the keyboard focus cue, shown only on the focused card that is also
        // picked, where the outline is already red.
        _ring = new System.Windows.Shapes.Rectangle
        {
            Stroke = Brushes.White,
            StrokeThickness = 1,
            Margin = new Thickness(-5),
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        _badge = PickBadge.Create();

        var root = new Grid { RenderTransform = _scale, RenderTransformOrigin = new Point(0.5, 0.5) };
        root.Children.Add(shade);
        root.Children.Add(_box);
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
        var outline = _picked ? Red : focus ? White : hover ? Dim : Colors.Transparent;
        var back = _picked ? _pickedBack : hover ? _hoverBack : _idleBack;
        var opacity = lit ? 1.0 : _unlitOpacity;
        _ring.Visibility = _picked && focus ? Visibility.Visible : Visibility.Collapsed;
        _badge.Visibility = _picked ? Visibility.Visible : Visibility.Collapsed;
        _frame.Effect = _picked ? _glow : null;
        // A card that is not on screen yet (not loaded) has nothing to animate.
        if (!animate || !Motion.Animates || !Button.IsLoaded)
        {
            _outline.BeginAnimation(SolidColorBrush.ColorProperty, null);
            _boxBack.BeginAnimation(SolidColorBrush.ColorProperty, null);
            _box.BeginAnimation(UIElement.OpacityProperty, null);
            _outline.Color = outline;
            _boxBack.Color = back;
            _box.Opacity = opacity;
            return;
        }
        _outline.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(outline, Motion.Fade) { EasingFunction = Motion.OutCurve });
        _boxBack.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(back, Motion.Fade) { EasingFunction = Motion.OutCurve });
        _box.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(opacity, Motion.Fade) { EasingFunction = Motion.OutCurve });
    }
}
