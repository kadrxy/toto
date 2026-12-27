using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The Modern shell's ambient light (spec 2026-12-23, section 6), behind the rail, the title bar and the pages: one opaque 128 x 80 picture
/// over the whole shell, composed once from the photo of the trial Canlı durum shows (<see cref="Art.Ambient"/>), or the red glow where
/// there is no photo (the lobby, a trial without one, a photo that does not decode; <see cref="Art.AmbientGlow"/>). The app draws in
/// software, where a scroll draws everything under the page again each frame, so at rest in a window the layer shows a copy of the picture
/// scaled once to half its device pixels, which needs no filtering. While the light changes, for 200 ms after a change of the
/// layer's size on the screen, and offscreen (no window) it shows the small picture itself, scaled linearly. It takes no mouse and is
/// invisible to UI Automation (decoration); no Effect, no OpacityMask, and nothing of it runs while it rests, is hidden or is off.
/// </summary>
public sealed class AmbientLayer : Decorator
{
    /// <summary>How long a change of the light takes: the old picture turns into the new one over this time.</summary>
    public static readonly Duration FadeTime = new(TimeSpan.FromMilliseconds(500));

    // How long the layer's size on the screen must have stayed the same before the scaled copy is made.
    static readonly TimeSpan RestTime = TimeSpan.FromMilliseconds(200);

    // The one picture drawn. A new one after each switch off: a collapsed element is not drawn again, so the old one would hold its copy.
    Image image = new LightImage();
    // Runs while a scaled copy is due (never offscreen or hidden), at a priority below layout and drawing.
    readonly DispatcherTimer rest = new(DispatcherPriority.Background);

    bool enabled;
    // The light's own 128 x 80 picture (a fade's target while one runs); null while off.
    BitmapSource? picture;
    // The fade that runs now; the layer is on CompositionTarget.Rendering exactly while there is one.
    Fade? fade;
    // The scaled copy shows, not the small picture or a fade.
    bool copied;
    // The layer's size on the screen in device pixels, as last seen (0 x 0: not in a window yet).
    (int Width, int Height) size;

    public AmbientLayer()
    {
        IsHitTestVisible = false;
        Visibility = Visibility.Collapsed;
        Child = image;
        rest.Tick += (_, _) => ShowCopy();
        // The shell keeps its own size while the window's Viewbox scales it, so the layer's SizeChanged does not tell its size on the screen.
        LayoutUpdated += (_, _) => FollowSize();
        IsVisibleChanged += (_, _) => OnVisible();
    }

    // The light is decoration: neither the layer nor its picture is in the automation tree.
    protected override AutomationPeer? OnCreateAutomationPeer() => null;

    /// <summary>The photo last asked for (null: none), kept also while the light is off.</summary>
    public string? Photo { get; private set; }

    /// <summary>Whether the light is changing now.</summary>
    public bool Fading => fade is not null;

    /// <summary>
    /// Whether the light shows. Off: collapsed, its picture and the scaled copy let go. On: shown, with <see cref="Photo"/> (or the glow) at once.
    /// </summary>
    public bool Enabled
    {
        get => enabled;
        set
        {
            enabled = value;
            Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            if (value)
            {
                Show(Photo, false);
                return;
            }
            StopFade();
            rest.Stop();
            picture = null;
            copied = false;
            Child = image = new LightImage();
        }
    }

    /// <summary>
    /// Shows <paramref name="photo"/>'s light, or the glow for null or a photo with none. It is kept in <see cref="Photo"/>; while the light
    /// is off nothing more happens, and the picture shown (or faded to) already changes nothing. Without <paramref name="animate"/> the new
    /// picture replaces the old one at once; with it what is on the screen, the mix of a running fade too, turns into the new picture over
    /// <see cref="FadeTime"/> on an ease-out curve. The caller asks for that only where the change is seen.
    /// </summary>
    public void Show(string? photo, bool animate)
    {
        Photo = photo;
        if (!enabled) return;
        var next = (photo is null ? null : Art.Ambient(photo)) ?? Art.AmbientGlow;
        if (ReferenceEquals(next, picture)) return;
        var from = !animate || picture is null ? null : fade?.Mix ?? Pixels(picture);
        StopFade();
        picture = next;
        if (from is null)
        {
            ShowPicture(next);
            RestSoon();
            return;
        }
        fade = new Fade(from, Pixels(next));
        ShowPicture(fade.Board);
        CompositionTarget.Rendering += OnRendering;
    }

    /// <summary>Ends a running fade: the new picture shows at once. Without one nothing happens.</summary>
    public void EndFade()
    {
        if (fade is null) return;
        StopFade();
        ShowPicture(picture);
        RestSoon();
    }

    // The layer asks for no room of its own: it takes the shell's.
    protected override Size MeasureOverride(Size constraint)
    {
        image.Measure(constraint);
        return default;
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        image.Arrange(copied ? new Rect(arrangeSize) : Around(arrangeSize));
        return arrangeSize;
    }

    void StopFade()
    {
        if (fade is null) return;
        fade = null;
        CompositionTarget.Rendering -= OnRendering;
    }

    // One frame of the fade: its time runs from the first frame, so a slow machine draws fewer steps in the same time.
    void OnRendering(object? sender, EventArgs e)
    {
        if (fade is null) return;
        var now = ((RenderingEventArgs)e).RenderingTime;
        fade.Start ??= now;
        var part = (now - fade.Start.Value) / FadeTime.TimeSpan;
        if (part < 1) fade.Step(Motion.OutCurve.Ease(part));
        else EndFade();
    }

    // Hidden, or taken out of its window (a theme switch's old shell): nothing runs on, so nothing holds the shell. Shown again: the copy
    // the light lacks is made.
    void OnVisible()
    {
        if (IsVisible)
        {
            FollowSize();
            RestSoon();
            return;
        }
        EndFade();
        rest.Stop();
    }

    // After any layout pass: a new size on the screen lets the copy of the old one go and asks for one RestTime after the last change.
    void FollowSize()
    {
        if (!IsVisible || DevicePixels() is not { Width: > 0, Height: > 0 } now || now == size) return;
        size = now;
        if (fade is null) ShowPicture(picture);
        rest.Stop();
        rest.Interval = RestTime;
        rest.Start();
    }

    // Asks for the copy as soon as the dispatcher has nothing more urgent; one due after a change of size keeps its time.
    void RestSoon()
    {
        if (!IsVisible || rest.IsEnabled) return;
        rest.Interval = TimeSpan.Zero;
        rest.Start();
    }

    // The scaled copy in the small picture's place, unless a fade runs (it asks again at its end) or a copy shows already.
    void ShowCopy()
    {
        rest.Stop();
        if (fade is not null || picture is null || copied || size.Width == 0) return;
        Put(Scaled(picture, (size.Width + 1) / 2, (size.Height + 1) / 2), copy: true);
    }

    // The small picture, or the fade's board; the copy it replaces goes.
    void ShowPicture(BitmapSource? small) => Put(small, copy: false);

    void Put(BitmapSource? source, bool copy)
    {
        image.Source = source;
        RenderOptions.SetBitmapScalingMode(image, copy ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.Linear);
        copied = copy;
        InvalidateArrange();
    }

    // Where the small picture lies over a layer of <size>: the centres of its outermost pixels on the edges (AmbientLight.Compose), so half
    // a pixel of it beyond each; the shell clips that.
    static Rect Around(Size size)
    {
        var (width, height) = (size.Width / (AmbientLight.Width - 1), size.Height / (AmbientLight.Height - 1));
        return new Rect(-width / 2, -height / 2, width * AmbientLight.Width, height * AmbientLight.Height);
    }

    // The layer's size on the screen in device pixels; 0 x 0 without a window.
    (int Width, int Height) DevicePixels()
    {
        if (PresentationSource.FromVisual(this) is not { CompositionTarget: { } target, RootVisual: { } root }) return (0, 0);
        var box = TransformToAncestor(root).TransformBounds(new Rect(RenderSize));
        return ((int)Math.Round(box.Width * target.TransformToDevice.M11), (int)Math.Round(box.Height * target.TransformToDevice.M22));
    }

    // <small> scaled linearly to <width> x <height>, opaque and frozen. The pixels are copied out of the RenderTargetBitmap: that object
    // holds more than them.
    static BitmapSource Scaled(BitmapSource small, int width, int height)
    {
        var drawing = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(drawing, BitmapScalingMode.Linear);
        using (var context = drawing.RenderOpen()) context.DrawImage(small, Around(new Size(width, height)));
        var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        target.Render(drawing);
        return Art.Opaque(Pixels(target), width, height);
    }

    static byte[] Pixels(BitmapSource source)
    {
        var pixels = new byte[source.PixelWidth * source.PixelHeight * 4];
        source.CopyPixels(pixels, source.PixelWidth * 4, 0);
        return pixels;
    }

    // A running fade: the two pictures' pixels, the mix on the screen and the bitmap that shows it.
    sealed class Fade
    {
        readonly byte[] from, to;

        public Fade(byte[] from, byte[] to)
        {
            (this.from, this.to) = (from, to);
            Mix = (byte[])from.Clone();
            Write();
        }

        public byte[] Mix { get; }

        public WriteableBitmap Board { get; } = new(AmbientLight.Width, AmbientLight.Height, 96, 96, PixelFormats.Bgr32, null);

        /// <summary>The rendering time of the first frame; null before it.</summary>
        public TimeSpan? Start { get; set; }

        /// <summary>Shows the mix <paramref name="t"/> of the way to the new picture.</summary>
        public void Step(double t)
        {
            AmbientLight.Mix(from, to, t, Mix);
            Write();
        }

        void Write() => Board.WritePixels(new Int32Rect(0, 0, AmbientLight.Width, AmbientLight.Height), Mix, AmbientLight.Width * 4, 0);
    }

    // The picture: an Image over the place it is given, to the fraction of a pixel, which the automation tree never sees.
    sealed class LightImage : Image
    {
        public LightImage()
        {
            Stretch = Stretch.Fill;
            UseLayoutRounding = false;
        }

        protected override AutomationPeer? OnCreateAutomationPeer() => null;
    }
}
