using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The click-through window the floating island is drawn in: it holds one <see cref="IslandPill"/>, is sized to the pill's
/// extent, centred on the game's area (<see cref="IslandFit.Place"/>) and never takes focus or a click.
/// </summary>
public partial class OverlayWindow : Window
{
    static readonly Duration FadeDuration = new(TimeSpan.FromMilliseconds(180));
    static readonly IEasingFunction FadeEase = new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 6 };

    ScreenRect? _area;
    double _scale = 1;
    Size _extent;

    public OverlayWindow()
    {
        InitializeComponent();
        Opacity = 0;
        Island = new IslandPill();
        // The window is as wide as the larger of the old and new pill while it morphs; the pill stays in its middle.
        Island.Body.HorizontalAlignment = HorizontalAlignment.Center;
        Island.ExtentChanged += extent =>
        {
            _extent = extent;
            Resize();
        };
        Content = Island;
    }

    /// <summary>The pill this window draws.</summary>
    public IslandPill Island { get; }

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
    /// Sizes the window to the pill's extent and centres it on <paramref name="areaPx"/> (the game's area on its monitor, in
    /// device pixels); <paramref name="scale"/> is the pixels per DIP. Fades in when it was hidden.
    /// </summary>
    public void ShowIn(ScreenRect areaPx, double scale)
    {
        _area = areaPx;
        _scale = scale;
        Resize();
        if (IsVisible) return;

        Opacity = 0;
        Show();
        if (!Motion.Animates)
        {
            Opacity = 1;
            return;
        }
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, FadeDuration) { EasingFunction = FadeEase });
    }

    // The window is its pill's extent (R14), re-centred on the last area whenever the extent changes.
    void Resize()
    {
        if (_extent.Width <= 0 || _extent.Height <= 0) return;
        var width = IslandFit.WindowSize(_extent.Width, _scale);
        Width = width;
        Height = IslandFit.WindowSize(_extent.Height, _scale);
        if (_area is not { } area) return;
        var (left, top) = IslandFit.Place(area, _scale, width);
        Left = left;
        Top = top;
    }

    public void HideOverlay()
    {
        if (!IsVisible) return;
        BeginAnimation(OpacityProperty, null);
        Opacity = 0;
        Hide();
    }
}
