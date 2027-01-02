using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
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
/// A part that hangs on another block (the goal counter on the level panel) is a clear block over that part (<see cref="Cover"/>): the other
/// block draws it. While it is dragged <see cref="Docking"/> says for every point where it hangs or that it is free, then the block draws
/// itself under the pointer; docked, the arrow keys pick its side (<see cref="SidePicked"/>).
/// </summary>
public sealed class HudBlock : Button
{
    const double Step = 0.01, ShiftStep = 0.05;
    // A press that moves less than this is a click: it picks the block.
    const double Slop = 3;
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
    bool dragging, moved, wasCovered;
    Vector grab;
    Point dragStart, pressedAt;
    Rect? cover;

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

    /// <summary>
    /// The rectangle on the frame of the part this block stands for, which another block draws; null: the block draws itself at its place.
    /// </summary>
    public Rect? Cover
    {
        get => cover;
        set
        {
            if (cover == value) return;
            cover = value;
            holder.Visibility = value is null ? Visibility.Visible : Visibility.Collapsed;
            (Width, Height) = value is { } rect ? (rect.Width, rect.Height) : (double.NaN, double.NaN);
            if (value is not null || !dragging) Settle();
            // A part that comes off its piece is lifted, one that hangs on it again is not.
            if (dragging && moved) Lift(true);
        }
    }

    /// <summary>Asked for every point of a drag: the rectangle of the part where it hangs for a pointer there, null where it is free.</summary>
    public Func<Point, Rect?>? Docking { get; set; }

    /// <summary>A drag ended with the part hanging on another block.</summary>
    public event Action? Docked;

    /// <summary>An arrow key was pressed on a part that hangs on another block: the side it asks for.</summary>
    public event Action<HudSide>? SidePicked;

    /// <summary>A drag begins (before anything moved), and one is over: after its drop, or without one (a click, Esc).</summary>
    public event Action? DragStarted, DragEnded;

    /// <summary>The block was pressed or took the keyboard: it is the one the player means.</summary>
    public event Action? Chosen;

    /// <summary>The block moved on the frame or changed its size, however it did.</summary>
    public event Action? Shifted;

    /// <summary>The block is the picked one: an outline in the theme's accent.</summary>
    public bool Picked
    {
        get => picked;
        set
        {
            if (picked == value) return;
            picked = value;
            ApplyTemplate();
            if (GetTemplateChild("PickRing") is not UIElement ring) return;
            ring.BeginAnimation(OpacityProperty, null);
            ring.Opacity = value ? 1 : 0;
            if (value && Motion.Animates && IsVisible) ring.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, PickTime) { FillBehavior = FillBehavior.Stop });
        }
    }

    static readonly Duration PickTime = new(TimeSpan.FromMilliseconds(140));
    bool picked;

    /// <summary>How much of the picture shows, 0 to 1; the outlines are not its own.</summary>
    public double Fade
    {
        get => holder.Opacity;
        set => holder.Opacity = value;
    }

    /// <summary>Where <paramref name="part"/> of the content's body (in its drawn coordinates) is on the frame.</summary>
    public Rect On(Rect part)
    {
        if (part.IsEmpty) return part;
        var x = place.Horizontal switch { HudAnchor.Start => 0, HudAnchor.End => extent.Width - drawn.Width, _ => (extent.Width - drawn.Width) / 2 };
        var y = place.Vertical switch { HudAnchor.Start => 0, HudAnchor.End => extent.Height - drawn.Height, _ => (extent.Height - drawn.Height) / 2 };
        return new Rect(left + (x + part.X) * scale, top + (y + part.Y) * scale, part.Width * scale, part.Height * scale);
    }

    /// <summary>A drop or a key press moved the block: its new place (once per drop or press).</summary>
    public event Action<HudPlace>? Moved;

    /// <summary>While dragging, whether the block snapped to the frame's vertical and horizontal centre line (both false when it ends).</summary>
    public event Action<bool, bool>? Guides;

    /// <summary>The block's rectangle on the frame, in the frame's own coordinates.</summary>
    public Rect Bounds => new(left, top, BlockWidth, BlockHeight);

    /// <summary>A drag is under way.</summary>
    public bool Dragging => dragging;

    double BlockWidth => cover?.Width ?? extent.Width * scale;
    double BlockHeight => cover?.Height ?? extent.Height * scale;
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
        if (dragging)
        {
            return false;
        }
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
        (dragging, moved, wasCovered) = (true, false, cover is not null);
        pressedAt = at;
        grab = at - new Point(left, top);
        dragStart = new Point(left, top);
        DragStarted?.Invoke();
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
        if (!moved)
        {
            if ((at - pressedAt).Length < Slop) return;
            moved = true;
            Lift(true);
        }
        if (Docking?.Invoke(at) is { } rect)
        {
            Cover = rect;
            Guides?.Invoke(false, false);
            return;
        }
        if (cover is not null)
        {
            // Off the other block: the part draws itself, held in its middle.
            Cover = null;
            grab = new Vector(BlockWidth / 2, BlockHeight / 2);
        }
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
        DragEnded?.Invoke();
        if (IsMouseCaptured) ReleaseMouseCapture();
    }

    /// <summary>Ends a drag: a block that moved takes the place its rectangle gives and raises <see cref="Moved"/> once.</summary>
    public void EndDrag()
    {
        if (!dragging) return;
        dragging = false;
        Lift(false);
        Guides?.Invoke(false, false);
        if (moved && cover is not null) Docked?.Invoke();
        else if (moved && (wasCovered || left != dragStart.X || top != dragStart.Y)) Commit(left, top);
        DragEnded?.Invoke();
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
        if (cover is not null)
        {
            SidePicked?.Invoke(dx < 0 ? HudSide.Left : dx > 0 ? HudSide.Right : dy < 0 ? HudSide.Above : HudSide.Below);
            return true;
        }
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
        Chosen?.Invoke();
        if (IsMouseCaptured) BeginDrag(e.GetPosition);
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        Chosen?.Invoke();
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
        place = PlaceAt(l, t);
        OverlayWindow.Align(content.Body, place);
        Settle();
        Moved?.Invoke(place);
    }

    HudPlace PlaceAt(double l, double t)
    {
        var at = HudFit.PlaceOf(l, t, BlockWidth, BlockHeight, frameWidth, frameHeight);
        return new HudPlace(Hugged(at.X, l, BlockWidth, frameWidth), Hugged(at.Y, t, BlockHeight, frameHeight));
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
        if (cover is { } rect)
        {
            MoveTo(rect.Left, rect.Top);
            return;
        }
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
        Shifted?.Invoke();
    }

    // The dragged block rises above the other and shows its lift, the theme's shadow or outline, at once: a block can be large, and the app
    // draws in software. A part over another block stays above both.
    void Lift(bool up)
    {
        Panel.SetZIndex(this, (Docking is null ? 0 : 2) + (up ? 1 : 0));
        ApplyTemplate();
        if (GetTemplateChild("Shade") is UIElement shade) shade.Opacity = up && cover is null ? 1 : 0;
    }

    // The lift (LiftShade: a shadow or an outline, by the theme; hidden until a drag), the part Motion animates (hover glow, press)
    // holding the picture, the picked block's outline and the keyboard focus frame.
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
        var pick = new FrameworkElementFactory(typeof(Border), "PickRing");
        pick.SetResourceReference(Border.BorderBrushProperty, "Accent");
        pick.SetValue(Border.BorderThicknessProperty, new Thickness(2));
        pick.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        pick.SetValue(MarginProperty, new Thickness(-5));
        pick.SetValue(IsHitTestVisibleProperty, false);
        pick.SetValue(OpacityProperty, 0.0);
        root.AppendChild(shade);
        root.AppendChild(feedback);
        root.AppendChild(pick);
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
