using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// One HUD element (the island, the modifier panel) in the Düzen tab's miniature of the game screen: a focusable button that draws the
/// element's live picture at the frame's scale and sits on the frame (its parent <see cref="Canvas"/>) where
/// <see cref="HudFit.Place(double, double, double, double, HudPlace, double, double, double)"/> puts its <see cref="Place"/> with the edge
/// scaled, exactly as the overlay would place it on that area. The mouse drags it (snapping with <see cref="HudSnap"/>), the arrow keys
/// nudge it, Esc during a drag puts it back; a drop or a key press that moved it raises <see cref="Moved"/> once with the new place, nothing
/// during a drag or on Esc. Every point is
/// in the frame's own coordinates (what <see cref="MouseEventArgs.GetPosition"/> gives for the frame), never in screen pixels, so a
/// scaled window (maximized at 150 %) drops the block where the pointer is.
/// </summary>
public sealed class HudBlock : Button
{
    const double Step = 0.01, ShiftStep = 0.05;
    // A block at an inset edge saves the area's edge itself (0 or 1), so it hugs that edge on any screen.
    const double Hug = 1e-6;

    static readonly ControlTemplate Face = BuildFace();

    readonly IOverlayContent content;
    readonly Grid holder;
    readonly ScaleTransform zoom = new(1, 1);
    // The element's own extent, and the size of its window in the overlay (IslandFit.WindowSize: whole device pixels with two to spare,
    // the body aligned by the place's anchor inside it): the holder is laid out at exactly that size, so a title that stays whole in
    // the overlay stays whole here, and the block's rectangle is the window's.
    Size drawn, extent;
    double scale = 1, frameWidth, frameHeight, left, top;
    HudPlace place;
    bool dragging;
    Vector grab;
    Point dragStart;

    public HudBlock(IOverlayContent content, HudPlace place)
    {
        this.content = content;
        this.place = place;
        var element = content as FrameworkElement ?? throw new ArgumentException("the content must be an element.", nameof(content));
        Template = Face;
        FocusVisualStyle = null;
        Focusable = true;
        SetResourceReference(CursorProperty, "PointerCursor");
        Motion.SetFeedback(this, Feedback.LiveDark);
        // A picture only: nothing inside takes a click, the keyboard or a place in the accessibility tree (see BlockPeer).
        holder = new Grid { LayoutTransform = zoom, IsHitTestVisible = false, Focusable = false, FlowDirection = FlowDirection.LeftToRight };
        KeyboardNavigation.SetTabNavigation(holder, KeyboardNavigationMode.None);
        holder.Children.Add(element);
        Content = holder;
        OverlayWindow.Align(content.Body, place);
        content.ExtentChanged += size =>
        {
            drawn = size;
            if (!Resize(false) && !dragging) Settle();
        };
    }

    /// <summary>The element's place on the area. Setting it moves the block at once and raises nothing (an invalid place is ignored).</summary>
    public HudPlace Place
    {
        get => place;
        set
        {
            if (!value.IsValid) return;
            place = value;
            OverlayWindow.Align(content.Body, value);
            Settle();
        }
    }

    /// <summary>A drop or a key press moved the block: its new place (once per drop or press).</summary>
    public event Action<HudPlace>? Moved;

    /// <summary>While dragging, whether the block snapped to the frame's vertical and horizontal centre line (both false when it ends).</summary>
    public event Action<bool, bool>? Guides;

    /// <summary>The block's rectangle on the frame, in the frame's own coordinates.</summary>
    public Rect Bounds => new(left, top, BlockWidth, BlockHeight);

    /// <summary>A drag is under way.</summary>
    public bool Dragging => dragging;

    double BlockWidth => extent.Width * scale;
    double BlockHeight => extent.Height * scale;
    double Edge => HudFit.Edge * scale;

    /// <summary>
    /// The frame: <paramref name="frameScale"/> (the frame's width over the area's width in DIPs) and the frame's size. The picture is
    /// drawn at that scale and the block moves to its place on it.
    /// </summary>
    public void Fit(double frameScale, double width, double height)
    {
        scale = frameScale > 0 ? frameScale : 1;
        frameWidth = width;
        frameHeight = height;
        zoom.ScaleX = scale;
        zoom.ScaleY = scale;
        if (!Resize(true)) Settle();
    }

    // The holder at the overlay window's size for this visual's DPI; a DPI change redoes it. True when it called Settle.
    bool Resize(bool always)
    {
        if (drawn.Width <= 0 || drawn.Height <= 0 || double.IsNaN(drawn.Width))
        {
            extent = drawn.IsEmpty ? default : drawn;
            holder.Width = extent.Width;
            holder.Height = extent.Height;
            return false;
        }
        var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var size = new Size(IslandFit.WindowSize(drawn.Width, dpi), IslandFit.WindowSize(drawn.Height, dpi));
        if (!always && size == extent) return false;
        extent = size;
        holder.Width = size.Width;
        holder.Height = size.Height;
        if (dragging) return false;
        Settle();
        return true;
    }

    // A layout pass reads the DPI again (a tree whose DPI was set without a DpiChanged, like the render harness's, is caught here).
    protected override Size MeasureOverride(Size constraint)
    {
        Resize(false);
        return base.MeasureOverride(constraint);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Resize(false);
    }

    /// <summary>Starts a drag at <paramref name="at"/> (frame coordinates): the block keeps the pointer where it was grabbed.</summary>
    public void BeginDrag(Point at)
    {
        if (dragging || frameWidth <= 0 || frameHeight <= 0) return;
        dragging = true;
        grab = at - new Point(left, top);
        dragStart = new Point(left, top);
        Lift(true);
    }

    /// <summary>
    /// Starts a drag at the point <paramref name="at"/> gives for the frame: the block hands it its frame (its parent) to measure against,
    /// as the mouse handlers hand it <see cref="MouseEventArgs.GetPosition"/>.
    /// </summary>
    public void BeginDrag(Func<IInputElement, Point> at)
    {
        if (Parent is IInputElement frame) BeginDrag(at(frame));
    }

    /// <summary>Moves a drag on to <paramref name="at"/> (frame coordinates), snapped to the centre lines and the edges, kept inside the inset frame.</summary>
    public void DragTo(Point at)
    {
        if (!dragging) return;
        var corner = at - grab;
        var (l, t, vertical, horizontal) = HudSnap.Snap(corner.X, corner.Y, BlockWidth, BlockHeight, frameWidth, frameHeight, Edge);
        MoveTo(l, t);
        Guides?.Invoke(vertical, horizontal);
    }

    /// <summary>Moves a drag on to the point <paramref name="at"/> gives for the frame (see <see cref="BeginDrag(Func{IInputElement, Point})"/>).</summary>
    public void DragTo(Func<IInputElement, Point> at)
    {
        if (dragging && Parent is IInputElement frame) DragTo(at(frame));
    }

    /// <summary>
    /// Ends a drag without a drop: the block goes back to where it started, the guides hide, the mouse is released and nothing is
    /// saved (Esc).
    /// </summary>
    public void CancelDrag()
    {
        if (!dragging) return;
        dragging = false;
        Lift(false);
        Guides?.Invoke(false, false);
        // The place only changes on a drop, so it is still the one the drag started from.
        Settle();
        if (IsMouseCaptured) ReleaseMouseCapture();
    }

    /// <summary>Ends a drag: a block that moved takes the place its rectangle gives and raises <see cref="Moved"/> once.</summary>
    public void EndDrag()
    {
        if (!dragging) return;
        dragging = false;
        Lift(false);
        Guides?.Invoke(false, false);
        if (left == dragStart.X && top == dragStart.Y) return;
        Commit(left, top);
    }

    /// <summary>
    /// The block's key path: the arrows move it by 0.01 of the frame (with Shift 0.05), kept inside the inset frame; a press that moved it
    /// raises <see cref="Moved"/>. During a drag Esc cancels it (<see cref="CancelDrag"/>) and the arrows do nothing but stay the block's,
    /// so focus does not leave it mid-drag. Any other key, or Ctrl or Alt held, is not the block's (false).
    /// </summary>
    public bool HandleKey(Key key, ModifierKeys modifiers)
    {
        if (dragging)
        {
            if (key == Key.Escape)
            {
                CancelDrag();
                return true;
            }
            return key is Key.Left or Key.Right or Key.Up or Key.Down;
        }
        if ((modifiers & ~ModifierKeys.Shift) != ModifierKeys.None || frameWidth <= 0 || frameHeight <= 0) return false;
        var (dx, dy) = key switch
        {
            Key.Left => (-1, 0),
            Key.Right => (1, 0),
            Key.Up => (0, -1),
            Key.Down => (0, 1),
            _ => (0, 0),
        };
        if (dx == 0 && dy == 0) return false;
        var step = (modifiers & ModifierKeys.Shift) != 0 ? ShiftStep : Step;
        var l = Inside(left + dx * step * frameWidth, BlockWidth, frameWidth, Edge);
        var t = Inside(top + dy * step * frameHeight, BlockHeight, frameHeight, Edge);
        // At the edge already: nothing moved, nothing to save.
        if (l != left || t != top) Commit(l, t);
        return true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (HandleKey(e.Key, Keyboard.Modifiers))
        {
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }

    // The button's own press handling focuses the block and captures the mouse (in our window only); the drag rides on that capture.
    // The event measures against the element the block picks (its frame), the same path the render harness drives.
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (IsMouseCaptured) BeginDrag(e.GetPosition);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (dragging && IsMouseCaptured) DragTo(e.GetPosition);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        EndDrag();
    }

    // A capture taken away (another window, a message box) ends the drag where the block is.
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        EndDrag();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new BlockPeer(this);

    // The place the rectangle gives (HudFit.PlaceOf, an inset edge as the area's edge), then the block at exactly that place.
    void Commit(double l, double t)
    {
        var at = HudFit.PlaceOf(l, t, BlockWidth, BlockHeight, frameWidth, frameHeight);
        place = new HudPlace(Hugged(at.X, l, BlockWidth, frameWidth), Hugged(at.Y, t, BlockHeight, frameHeight));
        OverlayWindow.Align(content.Body, place);
        Settle();
        Moved?.Invoke(place);
    }

    double Hugged(double value, double start, double size, double frame) =>
        Math.Abs(start - Edge) < Hug ? 0 : Math.Abs(start + size - (frame - Edge)) < Hug ? 1 : value;

    static double Inside(double position, double size, double frame, double edge)
    {
        var max = frame - edge - size;
        return max < edge ? edge : Math.Clamp(position, edge, max);
    }

    // The block where the overlay would put the element on this frame.
    void Settle()
    {
        if (frameWidth <= 0 || frameHeight <= 0) return;
        var (l, t) = HudFit.Place(0, 0, frameWidth, frameHeight, place, BlockWidth, BlockHeight, Edge);
        MoveTo(l, t);
    }

    void MoveTo(double l, double t)
    {
        left = l;
        top = t;
        Canvas.SetLeft(this, l);
        Canvas.SetTop(this, t);
    }

    // The dragged block rises above the other and shows its lift, the theme's shadow or outline, at once: a block can be large, and the app
    // draws in software.
    void Lift(bool up)
    {
        Panel.SetZIndex(this, up ? 1 : 0);
        ApplyTemplate();
        if (GetTemplateChild("Shade") is UIElement shade) shade.Opacity = up ? 1 : 0;
    }

    // The lift (LiftShade: a shadow or an outline, by the theme; hidden until a drag), the part Motion animates (hover glow, press)
    // holding the picture, and the keyboard focus frame.
    static ControlTemplate BuildFace()
    {
        var root = new FrameworkElementFactory(typeof(Grid));
        var shade = new FrameworkElementFactory(typeof(Border), "Shade");
        shade.SetResourceReference(StyleProperty, "LiftShade");
        shade.SetValue(OpacityProperty, 0.0);
        shade.SetValue(IsHitTestVisibleProperty, false);
        var feedback = new FrameworkElementFactory(typeof(Border), "Feedback");
        feedback.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        feedback.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        var ring = new FrameworkElementFactory(typeof(Border), "FocusRing");
        ring.SetValue(Border.BorderBrushProperty, Brushes.White);
        ring.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        ring.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        ring.SetValue(MarginProperty, new Thickness(-3));
        ring.SetValue(IsHitTestVisibleProperty, false);
        ring.SetValue(VisibilityProperty, Visibility.Collapsed);
        root.AppendChild(shade);
        root.AppendChild(feedback);
        root.AppendChild(ring);
        return new ControlTemplate(typeof(HudBlock)) { VisualTree = root };
    }

    // The block is one named button: the picture inside is not in the accessibility tree.
    sealed class BlockPeer : ButtonAutomationPeer
    {
        public BlockPeer(Button owner) : base(owner) { }
        protected override List<AutomationPeer>? GetChildrenCore() => null;
    }
}
