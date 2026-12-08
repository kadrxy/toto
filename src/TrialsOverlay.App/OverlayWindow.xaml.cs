using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

public partial class OverlayWindow : Window
{
    static readonly Duration FadeDuration = new(TimeSpan.FromMilliseconds(180));
    static readonly IEasingFunction FadeEase = new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 6 };

    static readonly FontFamily Mono = new("Consolas");
    static readonly FontFamily Sans = new("Segoe UI");
    static readonly Brush White = Frozen(Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF));
    static readonly Brush TimeBrush = Frozen(Color.FromArgb(0xE6, 0xFF, 0xFF, 0xFF));
    static readonly Brush ModifierBrush = Frozen(Color.FromArgb(0xB3, 0xFF, 0xFF, 0xFF));

    static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    IReadOnlyList<OverlayLine> _lines = Array.Empty<OverlayLine>();

    public OverlayWindow()
    {
        InitializeComponent();
        Opacity = 0;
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

    public void SetLines(IReadOnlyList<OverlayLine> lines)
    {
        if (_lines.SequenceEqual(lines)) return;
        var kindsChanged = !_lines.Select(l => l.Kind).SequenceEqual(lines.Select(l => l.Kind));
        _lines = lines.ToArray();

        if (kindsChanged)
        {
            LinesPanel.Children.Clear();
            var seenModifier = false;
            foreach (var line in _lines)
            {
                LinesPanel.Children.Add(CreateBlock(line.Kind, firstModifier: line.Kind == OverlayLineKind.Modifier && !seenModifier));
                seenModifier |= line.Kind == OverlayLineKind.Modifier;
            }
        }
        for (var i = 0; i < _lines.Count; i++)
            ((TextBlock)LinesPanel.Children[i]).Text = _lines[i].Text;
    }

    static TextBlock CreateBlock(OverlayLineKind kind, bool firstModifier)
    {
        var block = new TextBlock();
        switch (kind)
        {
            case OverlayLineKind.Seed:
                ApplyStyle(block, Mono, 22, FontWeights.Bold, White, 0);
                break;
            case OverlayLineKind.Title:
                ApplyStyle(block, Sans, 14, FontWeights.SemiBold, White, 2);
                break;
            case OverlayLineKind.Time:
            case OverlayLineKind.Region:
                ApplyStyle(block, Mono, 14, FontWeights.Normal, TimeBrush, 0);
                break;
            default:
                ApplyStyle(block, Sans, 12, FontWeights.SemiBold, ModifierBrush, firstModifier ? 6 : 1);
                break;
        }
        return block;
    }

    static void ApplyStyle(TextBlock block, FontFamily family, double size, FontWeight weight, Brush brush, double topMargin)
    {
        block.FontFamily = family;
        block.FontSize = size;
        block.FontWeight = weight;
        block.Foreground = brush;
        block.Margin = new Thickness(0, topMargin, 0, 0);
    }

    public void ShowAt(double leftDip, double topDip)
    {
        Left = leftDip;
        Top = topDip;
        if (IsVisible) return;

        Opacity = 0;
        Show();
        if (!SystemParameters.ClientAreaAnimation)
        {
            Opacity = 1;
            return;
        }
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, FadeDuration) { EasingFunction = FadeEase });
    }

    public void HideOverlay()
    {
        if (!IsVisible) return;
        BeginAnimation(OpacityProperty, null);
        Opacity = 0;
        Hide();
    }
}
