using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// AMBIENT-CHECK window-*: the light in a real window, cloaked before it is first shown and never active (CloakedWindow): a Modern shell at
// 1184 x 720 in a Uniform Viewbox, as MainWindow holds it.
//   window-rest: at rest the layer shows one frozen Bgr32 copy of half its device pixels on each axis, drawn NearestNeighbor; drawn at those
//   pixels it differs from the small picture scaled linearly by at most 3 levels and is opaque to its last pixel; a photo and the glow.
//   window-light-change: a new light lets the copy go at once (collected) and gets a copy of its own.
//   window-fade: during a fade the 128 x 80 picture shows, scaled linearly, and no copy is held; the copy of the new light comes after its end.
//   window-size: after a change of the window's size (the layer's own 1184 x 720 stays) the small picture shows at once, the copy goes and a
//   new one of the new size comes no sooner than 200 ms after the last change.
//   window-off: UseAmbient(false) lets the copy go, and no later copy comes.
//   window-hidden: hiding the window ends a fade on its new picture; while it is hidden a change of light runs no fade and builds no copy;
//   shown again it has its copy.
//   window-active-only: a new trial photo changes the light at once in a window that is not the active one, and in a hidden one; it fades
//   in the active one (IsActive set by the harness: the control; not read where the system has animations off).
//   window-released: a shell taken out of the window at rest, during a fade, or with a copy due after a change of size leaves no handler on
//   CompositionTarget.Rendering and is collected at once.

static partial class AmbientChecks
{
    static readonly (string Name, Action Check)[] WindowChecks =
    {
        ("window-rest", WindowRest),
        ("window-light-change", WindowLightChange),
        ("window-fade", WindowFade),
        ("window-size", WindowSize),
        ("window-off", WindowOff),
        ("window-hidden", WindowHidden),
        ("window-active-only", WindowActiveOnly),
        ("window-released", WindowReleased),
    };

    static void WindowRest() => InWindow(TrialShell(), (window, shell) =>
    {
        foreach (var photo in new[] { TrialPhotoName(), null })
        {
            var what = "the copy of " + (photo ?? "the glow");
            shell.Ambient.Show(photo, false);
            var copy = NeedCopy(window, shell.Ambient, photo, "at rest");
            Need(copy.IsFrozen && copy.Format == PixelFormats.Bgr32, what + " is " + copy.Format + ", frozen " + copy.IsFrozen);
            Need(RenderOptions.GetBitmapScalingMode(Picture(shell.Ambient)) == BitmapScalingMode.NearestNeighbor,
                what + " is drawn " + RenderOptions.GetBitmapScalingMode(Picture(shell.Ambient)));
            var (width, height) = DevicePixels(window, shell.Ambient);
            var dpi = 96 * width / ShellFrame.DesignWidth;
            var drawn = new RenderTargetBitmap(width, height, dpi, 96 * height / ShellFrame.DesignHeight, PixelFormats.Pbgra32);
            drawn.Render(shell.Ambient);
            var small = new AmbientLayer { Enabled = true };
            small.Show(photo, false);
            NeedOpaque(drawn, what);
            NeedSame(drawn, Draw(small, ShellFrame.DesignWidth, ShellFrame.DesignHeight, dpi), (photo ?? "glow") + " copy");
        }
    });

    static void WindowLightChange() => InWindow(TrialShell(), (window, shell) =>
    {
        var old = CopyOf(window, shell.Ambient, TrialPhotoName());
        shell.Ambient.Show(OtherPhoto(), false);
        Need(ReferenceEquals(Picture(shell.Ambient).Source, Light(OtherPhoto())), "right after the change the light is not the new small picture");
        NeedCopy(window, shell.Ambient, OtherPhoto(), "after the change");
        Need(Collected(old), "the old light's copy is still held");
    });

    static void WindowFade() => InWindow(TrialShell(), (window, shell) =>
    {
        var layer = shell.Ambient;
        var old = CopyOf(window, layer, TrialPhotoName());
        var frames = Frames(layer, () =>
        {
            layer.Show(OtherPhoto(), true);
            Need(layer.Fading, "no fade");
            Need(RenderOptions.GetBitmapScalingMode(Picture(layer)) == BitmapScalingMode.Linear, "a fade is drawn " + RenderOptions.GetBitmapScalingMode(Picture(layer)));
        });
        NeedFade(Bytes(Light(TrialPhotoName())), Bytes(Light(OtherPhoto())), frames, "the fade in a window");
        Need(Hooked(layer) == 0, "after the fade the layer is still on CompositionTarget.Rendering");
        NeedCopy(window, layer, OtherPhoto(), "after the fade");
        Need(Collected(old), "the old light's copy is still held");
    });

    static void WindowSize() => InWindow(TrialShell(), (window, shell) =>
    {
        var layer = shell.Ambient;
        var photo = TrialPhotoName();
        var old = CopyOf(window, layer, photo);
        void Resize(double factor)
        {
            window.Width = ShellFrame.DesignWidth * factor;
            window.Height = ShellFrame.DesignHeight * factor;
            window.UpdateLayout();
            Need(layer.ActualWidth == ShellFrame.DesignWidth && layer.ActualHeight == ShellFrame.DesignHeight, "the layer itself became " + layer.RenderSize);
            Need(ReferenceEquals(Picture(layer).Source, Light(photo)), "right after a change of size the light is not the small picture");
        }
        Resize(0.75);
        Pump(() => false, 120);
        var watch = Stopwatch.StartNew();
        Resize(0.5);
        NeedCopy(window, layer, photo, "after the change of size");
        // 200 ms less one tick of the system's clock, which the dispatcher's timers count in.
        Need(watch.ElapsedMilliseconds >= 184, "the copy came " + watch.ElapsedMilliseconds + " ms after the last change of size");
        Need(Collected(old), "the old size's copy is still held");
    });

    static void WindowOff() => InWindow(TrialShell(), (window, shell) =>
    {
        var old = CopyOf(window, shell.Ambient, TrialPhotoName());
        shell.UseAmbient(false);
        NeedNone(shell, "off");
        Pump(() => false, 400);
        NeedNone(shell, "400 ms after off");
        Need(Collected(old), "off: the copy is still held");
        shell.UseAmbient(true);
        NeedCopy(window, shell.Ambient, TrialPhotoName(), "on again");
    });

    static void WindowHidden() => InWindow(TrialShell(), (window, shell) =>
    {
        var layer = shell.Ambient;
        NeedCopy(window, layer, TrialPhotoName(), "before");
        layer.Show(OtherPhoto(), true);
        Need(layer.Fading, "no fade to hide");
        window.Hide();
        NeedEnded(layer, OtherPhoto(), "hidden during a fade");
        layer.Show(null, false);
        Pump(() => false, 400);
        NeedEnded(layer, null, "400 ms after a change while hidden");
        CloakedWindow.Show(window);
        NeedCopy(window, layer, null, "shown again");
    });

    static void WindowActiveOnly() => InWindow(LobbyShell(), (window, shell) =>
    {
        var layer = shell.Ambient;
        Need(!window.IsActive, "the harness's window is the active one");
        PageScenes.ShowTrial(shell, KnownTrial());
        NeedEnded(layer, TrialPhotoName(), "a new photo in an inactive window");
        if (!Motion.Animates) return;
        // Nothing here may take the owner's focus: the property alone is set.
        var active = typeof(Window).GetFields(BindingFlags.Static | BindingFlags.NonPublic).Select(f => f.GetValue(null)).OfType<DependencyPropertyKey>()
            .Single(key => key.DependencyProperty == Window.IsActiveProperty);
        window.SetValue(active, true);
        PageScenes.Lobby(shell, PreviewData.Last("978978"));
        Need(layer.Fading && layer.Photo is null, "a new photo in the active window does not fade");
        window.Hide();
        PageScenes.ShowTrial(shell, KnownTrial());
        NeedEnded(layer, TrialPhotoName(), "a new photo in a hidden window");
    });

    static void WindowReleased() => InWindow(TrialShell(), (window, _) =>
    {
        foreach (var (what, busy) in new (string, Action<AmbientLayer>)[]
        {
            ("at rest", _ => { }),
            ("during a fade", layer => { layer.Show(null, true); Need(layer.Fading, "no fade to release"); }),
            ("with a copy due", _ => { window.Width *= 0.9; window.Height *= 0.9; window.UpdateLayout(); }),
        })
        {
            var shell = Released(window, busy);
            Need(!Hooks().Any(hook => hook.Target is AmbientLayer), what + ": the released shell's light is still on CompositionTarget.Rendering");
            Need(Collected(shell), what + ": the released shell is not collected");
        }
    });

    // A shell put into the window, lit and rested, then <busy>, then taken out again; no local of the caller holds it.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference Released(Window window, Action<AmbientLayer> busy)
    {
        var box = (Viewbox)window.Content;
        var shell = TrialShell();
        box.Child = shell;
        window.UpdateLayout();
        NeedCopy(window, shell.Ambient, TrialPhotoName(), "in the window");
        // What the shell left in the dispatcher's queue goes now, so nothing but the light can hold it afterwards.
        Shells.LetGo();
        busy(shell.Ambient);
        box.Child = null;
        // As MainWindow.UseShell: the window lets go of the part of the shell it remembers as focused.
        FocusManager.SetFocusedElement(window, null);
        return new WeakReference(shell);
    }

    static void InWindow(ShellView shell, Action<Window, ShellView> run)
    {
        var window = CloakedWindow.Create((Brush)shell.FindResource("Bg"));
        try
        {
            window.Width = ShellFrame.DesignWidth;
            window.Height = ShellFrame.DesignHeight;
            window.Content = new Viewbox { Stretch = Stretch.Uniform, Child = shell };
            CloakedWindow.Show(window);
            run(window, shell);
        }
        finally
        {
            window.Close();
        }
    }

    // Waits for the scaled copy of <photo>'s picture (null: the glow's); its size is half the layer's device pixels, rounded up.
    static BitmapSource NeedCopy(Window window, AmbientLayer layer, string? photo, string when)
    {
        bool Copied() => Picture(layer).Source is { } shown && !layer.Fading && !ReferenceEquals(shown, Light(photo));
        Need(layer.Photo == photo, when + ": the light asks for " + Show(layer.Photo));
        Pump(Copied, 3000);
        Need(Copied(), when + ": no scaled copy within 3 s");
        var copy = (BitmapSource)Picture(layer).Source;
        var (width, height) = DevicePixels(window, layer);
        Need(copy.PixelWidth == (width + 1) / 2 && copy.PixelHeight == (height + 1) / 2,
            when + ": the copy is " + copy.PixelWidth + " x " + copy.PixelHeight + " for " + width + " x " + height + " device pixels");
        return copy;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference CopyOf(Window window, AmbientLayer layer, string? photo) => new(NeedCopy(window, layer, photo, "before"));

    static (int Width, int Height) DevicePixels(Window window, AmbientLayer layer)
    {
        var box = VisualReading.Bounds(layer, window);
        var dpi = VisualTreeHelper.GetDpi(window);
        return ((int)Math.Round(box.Width * dpi.DpiScaleX), (int)Math.Round(box.Height * dpi.DpiScaleY));
    }

    static bool Collected(WeakReference held)
    {
        Shells.LetGo();
        GC.Collect(2, GCCollectionMode.Forced, true, true);
        GC.WaitForPendingFinalizers();
        GC.Collect(2, GCCollectionMode.Forced, true, true);
        return !held.IsAlive;
    }
}
