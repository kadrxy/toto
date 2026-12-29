using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// A click-through overlay window (the floating island's, the modifier panel's): it holds one <see cref="IOverlayContent"/>, is sized
/// to the content's extent, sits on the game's area where its <see cref="Place"/> puts it (<see cref="FrameOf"/>) and never takes focus
/// or a click. The content's body hangs from the place's anchor inside the window (<see cref="Align"/>), so a content that changes size
/// grows from that anchor: a left anchor keeps its left edge, a right anchor its right edge, a bottom anchor its bottom edge.
/// </summary>
public partial class OverlayWindow : Window
{
    static readonly Duration FadeDuration = new(TimeSpan.FromMilliseconds(180));
    static readonly IEasingFunction FadeEase = new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 6 };

    ScreenRect? _area;
    double _scale = 1;
    Size _extent;
    // It is fading out (the count tells a fade's end from an earlier one's).
    bool _leaving;
    int _fades;
    HudPlace _place = HudPlace.IslandDefault;

    public OverlayWindow(IOverlayContent content)
    {
        InitializeComponent();
        Opacity = 0;
        Element = content;
        Align(content.Body, _place);
        content.ExtentChanged += extent =>
        {
            _extent = extent;
            Resize();
        };
        Content = content;
    }

    /// <summary>What this window draws.</summary>
    public IOverlayContent Element { get; }

    /// <summary>
    /// Where the window sits on the game's area (the island's default until set). A change aligns the body to the new anchor and moves
    /// a shown window at once.
    /// </summary>
    public HudPlace Place
    {
        get => _place;
        set
        {
            if (value == _place) return;
            _place = value;
            Align(Element.Body, value);
            Resize();
        }
    }

    /// <summary>
    /// The window's frame in DIPs for a content <paramref name="extent"/> on <paramref name="areaPx"/> (the game's area, device pixels;
    /// <paramref name="scale"/> pixels per DIP): its size whole device pixels with two to spare (<see cref="IslandFit.WindowSize"/>), its
    /// left and top <see cref="HudFit.Place(ScreenRect, double, HudPlace, double, double)"/>'s for that size. The one placement of an
    /// overlay window (the render harness lays its windows out through it too).
    /// </summary>
    public static Rect FrameOf(ScreenRect areaPx, double scale, HudPlace place, Size extent)
    {
        var width = IslandFit.WindowSize(extent.Width, scale);
        var height = IslandFit.WindowSize(extent.Height, scale);
        var (left, top) = HudFit.Place(areaPx, scale, place, width, height);
        return new Rect(left, top, width, height);
    }

    /// <summary>The body's alignment in its window by the place's anchors: Start is left or top, Center the centre, End right or bottom.</summary>
    public static void Align(FrameworkElement body, HudPlace place)
    {
        body.HorizontalAlignment = place.Horizontal switch
        {
            HudAnchor.Start => HorizontalAlignment.Left,
            HudAnchor.End => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center,
        };
        body.VerticalAlignment = place.Vertical switch
        {
            HudAnchor.Start => VerticalAlignment.Top,
            HudAnchor.End => VerticalAlignment.Bottom,
            _ => VerticalAlignment.Center,
        };
    }

    public IntPtr EnsureHwnd() => new WindowInteropHelper(this).EnsureHandle();

    void OnSourceInitialized(object? sender, EventArgs e)
    {
        const long required = Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED | Native.WS_EX_NOACTIVATE;
        var hwnd = new WindowInteropHelper(this).Handle;
        var style = Native.GetWindowLongPtrW(hwnd, Native.GWL_EXSTYLE).ToInt64();
        style |= required | Native.WS_EX_TOOLWINDOW;
        Native.SetWindowLongPtrW(hwnd, Native.GWL_EXSTYLE, new IntPtr(style));

        var applied = Native.GetWindowLongPtrW(hwnd, Native.GWL_EXSTYLE).ToInt64();
        if ((applied & required) != required)
            throw new InvalidOperationException("The overlay window could not be made click-through; refusing to show it.");
    }

    /// <summary>
    /// Sizes the window to the content's extent and places it on <paramref name="areaPx"/> (the game's area on its monitor, in device
    /// pixels) by <see cref="Place"/>; <paramref name="scale"/> is the pixels per DIP. Fades in when it was hidden.
    /// </summary>
    public void ShowIn(ScreenRect areaPx, double scale)
    {
        _area = areaPx;
        _scale = scale;
        Resize();
        if (IsVisible && !_leaving) return;

        var from = _leaving ? Opacity : 0;
        _leaving = false;
        Opacity = 0;
        Show();
        if (!Motion.Animates)
        {
            BeginAnimation(OpacityProperty, null);
            Opacity = 1;
            return;
        }
        BeginAnimation(OpacityProperty, new DoubleAnimation(from, 1, FadeDuration) { EasingFunction = FadeEase });
    }

    // The window is its content's extent (R14), placed again on the last area whenever the extent or the place changes.
    void Resize()
    {
        if (_extent.Width <= 0 || _extent.Height <= 0) return;
        if (_area is not { } area)
        {
            Width = IslandFit.WindowSize(_extent.Width, _scale);
            Height = IslandFit.WindowSize(_extent.Height, _scale);
            return;
        }
        var frame = FrameOf(area, _scale, _place, _extent);
        Width = frame.Width;
        Height = frame.Height;
        Left = frame.Left;
        Top = frame.Top;
    }

    /// <summary>Hides the window while the others stay over the game: it fades, and a show before it is gone brings it back from there.</summary>
    public void FadeOut()
    {
        if (!IsVisible || _leaving) return;
        if (!Motion.Animates)
        {
            HideOverlay();
            return;
        }
        _leaving = true;
        var fade = ++_fades;
        var away = new DoubleAnimation(0, FadeDuration) { EasingFunction = FadeEase };
        away.Completed += (_, _) =>
        {
            if (_leaving && fade == _fades) HideOverlay();
        };
        BeginAnimation(OpacityProperty, away);
    }

    public void HideOverlay()
    {
        _leaving = false;
        if (!IsVisible) return;
        BeginAnimation(OpacityProperty, null);
        Opacity = 0;
        Hide();
    }
}
