using System.Windows;
using System.Windows.Media;

namespace TrialsOverlay.App;

/// <summary>The look of one kind of pick card in the active theme (the dictionaries' <c>ChoiceLook</c>, <c>CursorLook</c> and <c>DesignLook</c>).</summary>
public sealed class PickLook
{
    /// <summary>The card's fill idle, under the mouse and picked.</summary>
    public Color Idle { get; set; }
    public Color Hover { get; set; }
    public Color Picked { get; set; }

    /// <summary>
    /// The card's edge, and its outline picked, under the mouse and with the keyboard focus. Where the outline lies on the edge
    /// (<see cref="FrameInset"/> 0) the edge itself takes <see cref="HoverEdge"/>, so the two never show through each other.
    /// </summary>
    public Color Edge { get; set; }
    public Color PickedEdge { get; set; }
    public Color HoverEdge { get; set; }
    public Color FocusEdge { get; set; }

    /// <summary>The line inside the card's top edge; null: none.</summary>
    public Brush? TopLine { get; set; }

    /// <summary>The card's corner radius.</summary>
    public double Radius { get; set; }

    /// <summary>The outline's width and margin; its radius is the card's less the margin.</summary>
    public double FrameWidth { get; set; }
    public double FrameInset { get; set; }

    /// <summary>The focus ring of a picked card: its margin and corner radius.</summary>
    public double RingInset { get; set; }
    public double RingRadius { get; set; }

    /// <summary>The picked card's glow (clear: none).</summary>
    public Color Glow { get; set; }

    /// <summary>The opacity of a card that is not picked, hovered or focused.</summary>
    public double IdleOpacity { get; set; }

    /// <summary>The application's look named <paramref name="key"/>.</summary>
    public static PickLook Of(string key) => (PickLook)Application.Current.FindResource(key);
}
