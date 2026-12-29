using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The floating island's drawing (spec 2026-12-18-dynamic-island-design.md): a black pill, sized to its content and capped at
/// <see cref="Cap"/>, that draws one <see cref="IslandModel"/>. It is code-built. A change of the model's kind morphs the pill's
/// width and height in 300 ms (ease-out) while the old content fades out and the new one in; inside one kind the content is
/// redrawn in place and the size snaps. With the system's animations off, or when asked not to animate, every change is
/// instant. The pill draws only: it never takes focus and no part of it is clickable.
/// </summary>
public sealed class IslandPill : UserControl, IOverlayContent
{
    static readonly Duration MorphTime = new(TimeSpan.FromMilliseconds(300));
    static readonly Duration FadeOut = new(TimeSpan.FromMilliseconds(110));
    static readonly Duration FadeIn = new(TimeSpan.FromMilliseconds(200));
    static readonly TimeSpan FadeInStart = TimeSpan.FromMilliseconds(100);

    readonly PillBody body = new()
    {
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        SnapsToDevicePixels = true,
    };
    // The pixels per DIP the current content was measured at (0 before the first measure).
    double measuredDpi;
    // A redraw for a DPI change is posted and has not run yet.
    bool dpiRedrawPending;
    readonly Grid host = new();
    readonly Border rim = new() { BorderThickness = new Thickness(1), IsHitTestVisible = false };
    FrameworkElement? current;
    Size size;
    int morphs;
    bool morphing;
    Size morphFrom;
    IIslandSkin skin;
    IslandDesign design = IslandDesign.Classic;

    public IslandPill()
    {
        skin = SkinFor(design);
        ApplyChrome();
        UseLayoutRounding = true;
        IsHitTestVisible = false;
        Focusable = false;
        host.Children.Add(rim);
        body.Child = host;
        body.DpiMoved = OnBodyDpiChanged;
        body.SizeChanged += (_, e) =>
        {
            var radius = skin.Radius(e.NewSize.Height);
            body.CornerRadius = new CornerRadius(radius);
            rim.CornerRadius = new CornerRadius(radius);
            host.Clip = skin.ClipsBody ? new RectangleGeometry(new Rect(0, 0, e.NewSize.Width, e.NewSize.Height), radius, radius) : null;
        };
        Content = body;
        ApplyFlow();
    }

    /// <summary>
    /// The widest the body may grow (its <c>MaxWidth</c>), in DIPs; <see cref="IslandFit.MaxWidth"/> gives it. Setting it, even to the
    /// same value, ends a running morph and redraws the current model (the render harness relies on this).
    /// </summary>
    public double Cap
    {
        get => body.MaxWidth;
        set
        {
            body.MaxWidth = value > 0 ? value : double.PositiveInfinity;
            if (Model is not null) Redraw();
        }
    }

    double scale = 1;

    /// <summary>
    /// The widest the pill's own layout may grow: <see cref="Cap"/>, and never over <see cref="IslandFit.WidthLimit"/> as drawn (the
    /// limit over the size, in the body's own DIPs). The skins limit what they lay out by it.
    /// </summary>
    public double Limit => Math.Min(Cap, IslandFit.WidthLimit / scale);

    /// <summary>
    /// The drawn size over the 100 % size (Ayarlar > Düzen); not finite or at most 0 gives 1. It is a frozen <c>LayoutTransform</c> on the
    /// body, so the body keeps laying itself out in its own DIPs (<see cref="Cap"/> is in them too) and the window sees the drawn size.
    /// Setting it, even to the same value, ends a running morph and redraws the current model, like <see cref="Cap"/>.
    /// </summary>
    public double Scale
    {
        get => scale;
        set
        {
            ApplyScale(value);
            if (Model is not null) Redraw();
        }
    }

    /// <summary>
    /// Sets <see cref="Scale"/> and <see cref="Cap"/> together and redraws the current model once (a running morph ends, as with either
    /// setter). A size change moves both; set one after the other, each setter redraws, the first at the new scale under the old cap.
    /// </summary>
    public void SetSize(double scale, double cap)
    {
        ApplyScale(scale);
        body.MaxWidth = cap > 0 ? cap : double.PositiveInfinity;
        if (Model is not null) Redraw();
    }

    void ApplyScale(double value)
    {
        scale = double.IsFinite(value) && value > 0 ? value : 1;
        // Rounding the own layout to device pixels is wrong once the drawing is scaled: it would round the body (and a title's width)
        // down by a pixel's worth of the wrong grid and end a title in an ellipsis with room to spare.
        UseLayoutRounding = scale == 1;
        body.SnapsToDevicePixels = scale == 1;
        if (scale == 1) body.LayoutTransform = null;
        else
        {
            var transform = new ScaleTransform(scale, scale);
            transform.Freeze();
            body.LayoutTransform = transform;
        }
    }

    /// <summary>
    /// The island's design (Ayarlar > Tasarım). A change draws the current model again at once, with no morph. Şerit draws its own
    /// bar, Kapsül its pods and Dosya its paper sheet.
    /// </summary>
    public IslandDesign Design
    {
        get => design;
        set
        {
            if (value == design) return;
            design = value;
            skin = SkinFor(value);
            ApplyChrome();
            if (Model is not null) Redraw();
        }
    }

    HudSide mapSide = HudSide.Below;

    /// <summary>
    /// Where Kapsül hangs its line with the map and the difficulty (Ayarlar &gt; Düzen; no other design has one): under, over, left or right of its
    /// pods. Beside them it shares <see cref="Limit"/> with them, and goes under them where the two have no room side by side. A change draws the
    /// current model again at once, with no morph.
    /// </summary>
    public HudSide MapSide
    {
        get => mapSide;
        set
        {
            if (value == mapSide) return;
            mapSide = value;
            if (Model is not null && design == IslandDesign.Capsule) Redraw();
        }
    }

    // Kapsül's line with the map and its row of pods in the content drawn last, while there is such a line.
    internal FrameworkElement? MapPart { get; set; }
    internal FrameworkElement? PodsPart { get; set; }

    /// <summary>
    /// That line as it is drawn, in the drawn body's own coordinates (the ones of <see cref="ExtentChanged"/>'s size); empty where none is drawn.
    /// Between two morphs, as <see cref="Show"/> without one leaves the pill.
    /// </summary>
    public Rect MapBounds => MapPart is { } part ? Drawn(part) : Rect.Empty;

    /// <summary>The same for the pods beside that line; the whole body where no line is drawn.</summary>
    public Rect PodsBounds => Drawn(MapPart is null ? body : PodsPart ?? body);

    // Right after a redraw the body has not been laid out: it is here, as the window's layout would do it.
    Rect Drawn(FrameworkElement part)
    {
        if (!host.IsMeasureValid || !host.IsArrangeValid || !body.IsMeasureValid || !body.IsArrangeValid)
        {
            BodyFit.MeasureAfter(this, new UIElement[] { host });
            body.Arrange(new Rect(body.DesiredSize));
        }
        var box = new Rect(part.RenderSize);
        if (part != body) box = part.TransformToAncestor(body).TransformBounds(box);
        box.Scale(scale, scale);
        return box;
    }

    IIslandSkin SkinFor(IslandDesign value) => value switch
    {
        IslandDesign.Strip => new StripSkin(this),
        IslandDesign.Capsule => new CapsuleSkin(this),
        IslandDesign.Dossier => new DossierSkin(this),
        _ => new ClassicSkin(this),
    };

    // The skin's ground, rim and corner rule; the radius follows the next size change, so it is set for the current size too.
    void ApplyChrome()
    {
        body.Background = skin.Back;
        rim.BorderBrush = skin.Rim;
        if (!skin.ClipsBody) host.Clip = null;
        if (body.ActualHeight > 0)
        {
            var radius = skin.Radius(body.ActualHeight);
            body.CornerRadius = new CornerRadius(radius);
            rim.CornerRadius = new CornerRadius(radius);
            if (skin.ClipsBody) host.Clip = new RectangleGeometry(new Rect(0, 0, body.ActualWidth, body.ActualHeight), radius, radius);
        }
    }

    /// <summary>What the pill draws now; null before the first <see cref="Show"/>.</summary>
    public IslandModel? Model { get; private set; }

    /// <summary>The black pill (the harness reads its size and place).</summary>
    public FrameworkElement Body => body;

    /// <summary>The title of the drawn content, the text that trims first (null when the content has none).</summary>
    public TextBlock? TitleBlock { get; internal set; }

    /// <summary>
    /// The size the host window must have now: while a morph runs the larger of the old and the new body size in each
    /// direction, otherwise the body's size. Raised at a morph's start and end and on every in-place size change.
    /// </summary>
    public event Action<Size>? ExtentChanged;

    /// <summary>Re-texts the pill in the active language (the language's text flow) and draws <see cref="Model"/> again.</summary>
    public void ApplyLanguage()
    {
        ApplyFlow();
        if (Model is not null) Redraw();
    }

    void ApplyFlow() =>
        Resources[ShellView.TextFlowKey] = Strings.Current.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    /// <summary>
    /// Draws <paramref name="model"/>. An equal model changes nothing. A different kind morphs when <paramref name="animate"/> and
    /// the system animates; anything else is drawn at once.
    /// </summary>
    public void Show(IslandModel model, bool animate)
    {
        if (Equals(model, Model)) return;
        var old = Model;
        Model = model;
        // A change inside the kind a morph is heading for updates its texts and keeps the morph running.
        if (morphing && old is not null && old.Kind == model.Kind)
        {
            Retarget(model);
            return;
        }
        if (animate && Motion.Animates && old is not null && old.Kind != model.Kind && current is not null) Morph(model);
        else Redraw();
    }

    // The content in place, at its own size, with no morph under way.
    void Redraw()
    {
        EndMorph();
        if (Model is null) return;
        var next = Build(Model);
        host.Children.Remove(current);
        current = next;
        host.Children.Insert(0, next);
        Place(next);
        size = Measured(next);
        RaiseExtent(size);
    }

    // The content's pinned width during a morph is its measured width plus this: pinned to exactly the measured width, the star column
    // hands the title its width rounded down to a device pixel and the title ends in an ellipsis (the body clips the overhang).
    const double PinSlack = 2;

    void Morph(IslandModel model)
    {
        // A morph under way stops where it is: its size is where the next one starts.
        var from = body.ActualWidth > 0 ? new Size(body.ActualWidth, body.ActualHeight) : size;
        EndMorph();
        var old = current!;
        var next = Build(model);
        host.Children.Insert(0, next);
        Place(next);
        var to = Measured(next);
        var id = ++morphs;
        morphing = true;
        morphFrom = from;

        var (slotFrom, slotTo) = Slot(from, to);
        old.Width = from.Width;
        old.Height = from.Height;
        next.Width = to.Width + PinSlack;
        next.Height = to.Height;
        next.Opacity = 0;
        body.Width = slotFrom.Width;
        body.Height = slotFrom.Height;
        current = next;
        size = to;
        RaiseExtent(new Size(Math.Max(from.Width, to.Width), Math.Max(from.Height, to.Height)));

        RunBody(slotFrom, slotTo, id);
        old.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, FadeOut));
        next.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, FadeIn) { BeginTime = FadeInStart });
    }

    // The room the body takes during a morph. A skin whose body is the pill (Klasik) grows it from the old to the new size, the content
    // clipped to it. A skin that draws its own shapes (a bar, pods, a sheet) keeps the body at the larger of the two sizes (its extent)
    // for the whole morph: the body is invisible, and a body smaller than a pinned bar would cut the bar's rounded ends.
    (Size From, Size To) Slot(Size from, Size to)
    {
        if (skin.ClipsBody) return (from, to);
        var room = new Size(Math.Max(from.Width, to.Width), Math.Max(from.Height, to.Height));
        return (room, room);
    }

    // The body's size animation from <from> to <to>; the end of the latest one ends the morph.
    void RunBody(Size from, Size to, int id)
    {
        var curve = new CubicEase { EasingMode = EasingMode.EaseOut };
        body.BeginAnimation(WidthProperty, new DoubleAnimation(from.Width, to.Width, MorphTime) { EasingFunction = curve });
        var height = new DoubleAnimation(from.Height, to.Height, MorphTime) { EasingFunction = curve };
        height.Completed += (_, _) =>
        {
            if (id != morphs) return;
            EndMorph();
            RaiseExtent(size);
        };
        body.BeginAnimation(HeightProperty, height);
    }

    // The new content of a same-kind update during a morph: it takes the running content's place (and its fade state), and
    // the body heads for the new content's size from where it is now.
    void Retarget(IslandModel model)
    {
        var next = Build(model);
        var shown = current!.Opacity;
        host.Children.Remove(current);
        host.Children.Insert(0, next);
        Place(next);
        var to = Measured(next);
        next.Width = to.Width + PinSlack;
        next.Height = to.Height;
        next.Opacity = shown;
        next.BeginAnimation(OpacityProperty, new DoubleAnimation(shown, 1, FadeIn));
        current = next;
        if (to != size)
        {
            size = to;
            var (slotFrom, slotTo) = Slot(new Size(body.ActualWidth, body.ActualHeight), to);
            RunBody(slotFrom, slotTo, ++morphs);
        }
        // The window never gets smaller than the body that is still drawn (its animated size now) or than the new target.
        var drawn = new Size(double.IsNaN(body.Width) ? body.ActualWidth : body.Width, double.IsNaN(body.Height) ? body.ActualHeight : body.Height);
        RaiseExtent(new Size(Math.Max(drawn.Width, to.Width), Math.Max(drawn.Height, to.Height)));
    }

    // Stops a morph where it stands: the animations go, the body is sized to its content again, the old content is gone.
    void EndMorph()
    {
        morphing = false;
        // The animation that was running must not end this morph's successor (or raise a second extent) when its completion arrives late.
        morphs++;
        body.BeginAnimation(WidthProperty, null);
        body.BeginAnimation(HeightProperty, null);
        body.ClearValue(WidthProperty);
        body.ClearValue(HeightProperty);
        foreach (var child in host.Children.OfType<FrameworkElement>().ToList())
        {
            if (child == rim) continue;
            if (child != current) host.Children.Remove(child);
            else
            {
                child.BeginAnimation(OpacityProperty, null);
                child.ClearValue(OpacityProperty);
                child.ClearValue(WidthProperty);
                child.ClearValue(HeightProperty);
            }
        }
    }

    static void Place(FrameworkElement content)
    {
        content.HorizontalAlignment = HorizontalAlignment.Center;
        content.VerticalAlignment = VerticalAlignment.Center;
    }

    // The content's size under the cap: the size the body takes when it is sized to it.
    Size Measured(FrameworkElement content)
    {
        measuredDpi = VisualTreeHelper.GetDpi(body).PixelsPerDip;
        content.Measure(new Size(double.IsInfinity(Cap) ? double.PositiveInfinity : Cap, double.PositiveInfinity));
        return content.DesiredSize;
    }

    // The content is measured, and the extent raised, at the DPI the body has then: before the window's first layout that is the DPI a
    // detached element gets (the system's), not the screen's. WPF keeps a measured element's desired size, rounded to the old device
    // pixels, when its DPI changes under an unchanged constraint, so on a screen at another DPI (the window's first layout there, or a
    // move to it) widths came out on the wrong pixel grid: a window short of the body, a title in an ellipsis with room to spare, a digit
    // clipped by part of a pixel, a gap a pixel wide of its siblings. When the body reaches a DPI its content was not measured at, the
    // model is drawn again once the layout pass that brought the change is over (a running morph ends, as for a new Cap or Scale), and
    // the new extent is raised; drawn inside that pass, the window's new size would be lost to the pass.
    void OnBodyDpiChanged(DpiScale dpi)
    {
        if (Model is null || dpiRedrawPending || dpi.PixelsPerDip == measuredDpi) return;
        dpiRedrawPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            dpiRedrawPending = false;
            if (Model is not null && VisualTreeHelper.GetDpi(body).PixelsPerDip != measuredDpi) Redraw();
        });
    }

    // The pill's body: it tells the pill when its DPI changes (it joins a tree at another DPI, or the tree's DPI changes).
    sealed class PillBody : Border
    {
        public Action<DpiScale>? DpiMoved { get; set; }

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            DpiMoved?.Invoke(newDpi);
        }
    }

    void RaiseExtent(Size extent) => ExtentChanged?.Invoke(new Size(extent.Width * scale, extent.Height * scale));

    /// <summary>The air above and below every island kind, in DIPs (the owner, round 2: the pill looked cramped).</summary>
    public const double VerticalPadding = 4;
    FrameworkElement Build(IslandModel m)
    {
        MapPart = PodsPart = null;
        return skin.Build(m);
    }
}
