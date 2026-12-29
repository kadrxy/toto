using System.Windows;
using System.Windows.Media;

namespace TrialsOverlay.App;

/// <summary>The two tokens İlerleme counts: the release token a Rebirth costs, and the one of the running event.</summary>
public enum TokenKind { Rebirth, Event }

/// <summary>
/// A token as the game draws it (its result page): the blue round one with the Murkoff mark, the pink hexagon with the bow. Drawn, not a
/// picture: sharp at every scale. Up to <see cref="Plain"/> it leaves the ring's marks and the small stars out and draws its sign larger,
/// or they would run together. One frozen drawing for all of a kind; hidden from assistive technology like every icon (the part it stands
/// in has the name).
/// </summary>
public sealed class TokenIcon : FrameworkElement
{
    const double Plain = 20;
    // The drawings' height, the same for both; the hexagon is wider than it is high.
    const double Box = 58, Wide = 66;

    // As wide as the coin's: the prongs of the mark stay apart in a small one.
    static readonly Geometry PlainMark = Geometry.Parse(
        "M-10.5,-14.5 H10.5 V-10.6 H-10.5 Z M-10.5,-8.4 H10.5 V3.4 L5.8,7.6 V-4 H3 V10 L-3,15 V-4 H-5.8 V16.4 L-10.5,18.6 Z").Frozen();

    static readonly Brush Blue = SpacedText.Hex("#92CBF0");
    static readonly Brush BlueBand = SpacedText.Hex("#46697F");
    static readonly Brush Pink = SpacedText.Hex("#FFADAD");
    static readonly Brush PinkBand = SpacedText.Hex("#8C5356");

    // All of them around 0,0.
    static readonly Geometry Mark = Geometry.Parse(
        "M-7.4,-12.8 H8 V-10.4 H-7.4 Z M-7.4,-9.2 H8 V2.6 L3.6,6.6 V-5.6 H2.4 V7.8 L-2,11.6 V-5.6 H-3.2 V12.6 L-7.4,15.2 Z").Frozen();
    static readonly Geometry Bow = Geometry.Parse(
        "F1 M-2.6,-4.6 C-5,-8 -9.6,-10 -11.8,-8.8 C-13.2,-6 -13.6,-3 -12.6,-0.2 C-9.6,1.6 -5.4,0.8 -2.6,-1.2 Z " +
        "M2.6,-4.6 C5,-8 9.6,-10 11.8,-8.8 C13.2,-6 13.6,-3 12.6,-0.2 C9.6,1.6 5.4,0.8 2.6,-1.2 Z " +
        "M-2.6,0.4 C-6,3 -9,7 -11,11 L-7.4,10.4 -5.6,13.4 C-4.4,9 -2.6,5 -0.2,1.9 Z M2.6,0.4 C6,3 9,7 11,11 L7.4,10.4 5.6,13.4 C4.4,9 2.6,5 0.2,1.9 Z " +
        "M-2.4,-5.4 h4.8 v5.4 h-4.8 Z").Frozen();

    static readonly Geometry Corner = Geometry.Parse("M-3.8,-22.6 L0,-24.8 3.8,-22.6 3.8,-20 0,-22.2 -3.8,-20 Z").Frozen();

    static readonly Drawing Rebirth = Coin(false), RebirthPlain = Coin(true), Event = Hexagon(false), EventPlain = Hexagon(true);

    readonly TokenKind kind;

    public TokenIcon(TokenKind kind, double size)
    {
        this.kind = kind;
        Width = kind == TokenKind.Event ? size * Wide / Box : size;
        Height = size;
        VerticalAlignment = VerticalAlignment.Center;
        IsHitTestVisible = false;
        FlowDirection = FlowDirection.LeftToRight;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var plain = Height <= Plain;
        var scale = Height / Box;
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, Width / 2, Height / 2).Frozen());
        dc.DrawDrawing(kind == TokenKind.Event ? plain ? EventPlain : Event : plain ? RebirthPlain : Rebirth);
        dc.Pop();
    }

    static Drawing Coin(bool plain)
    {
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            dc.DrawEllipse(Brushes.Black, null, default, 27.8, 27.8);
            if (plain)
            {
                dc.DrawEllipse(null, Pen(BlueBand, 3), default, 22.4, 22.4);
                dc.DrawEllipse(null, Pen(Blue, 3.4), default, 25.3, 25.3);
                dc.DrawGeometry(Blue, null, PlainMark);
            }
            else
            {
                dc.DrawEllipse(null, Pen(BlueBand, 7), default, 22.6, 22.6);
                for (var i = 0; i < 10; i++)
                {
                    dc.PushTransform(new RotateTransform(36 * i));
                    dc.DrawRectangle(Blue, null, new Rect(-3.6, -24.2, 7.2, 3.2));
                    dc.Pop();
                }
                dc.DrawEllipse(null, Pen(Blue, 1.6), default, 26, 26);
                dc.DrawEllipse(null, Pen(Blue, 1.4), default, 19, 19);
                dc.DrawGeometry(Blue, null, Mark);
                foreach (var x in new[] { -12.8, 12.6 }) dc.DrawEllipse(Blue, null, new Point(x, 1.4), 2.1, 2.1);
            }
        }
        return drawing.Frozen();
    }

    static Drawing Hexagon(bool plain)
    {
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            dc.DrawGeometry(Brushes.Black, null, Six(32.4));
            dc.DrawGeometry(PinkBand, null, Six(29.4));
            dc.DrawGeometry(Brushes.Black, null, Six(plain ? 23.6 : 20.8));
            if (plain)
            {
                dc.DrawGeometry(null, Pen(Pink, 3.4), Six(28.6));
                dc.PushTransform(new MatrixTransform(1.32, 0, 0, 1.32, 0, -1.6));
                dc.DrawGeometry(Pink, null, Bow);
                dc.Pop();
            }
            else
            {
                // A mark on the middle of every side and one on every corner.
                for (var i = 0; i < 6; i++)
                {
                    dc.PushTransform(new RotateTransform(60 * i));
                    dc.DrawRectangle(Pink, null, new Rect(-3.6, -23.2, 7.2, 3));
                    dc.Pop();
                    dc.PushTransform(new RotateTransform(60 * i + 30));
                    dc.DrawGeometry(Pink, null, Corner);
                    dc.Pop();
                }
                dc.DrawGeometry(null, Pen(Pink, 1.6), Six(29.4));
                dc.DrawGeometry(null, Pen(Pink, 1.4), Six(21.6));
                dc.DrawGeometry(Pink, null, Bow);
                foreach (var (x, y, size) in new[] { (-3.8, -13.8, 2.9), (4.8, -9.6, 1.4), (-13.8, 5.4, 2.6), (13.4, 5, 2.6), (0.4, 12.8, 1.7) })
                    dc.DrawGeometry(Pink, null, Star(x, y, size));
            }
        }
        return drawing.Frozen();
    }

    // A hexagon that lies on a side, its corners <reach> from the middle.
    static Geometry Six(double reach) => Points(Enumerable.Range(0, 6).Select(i => (reach, i * 60.0)), 0, 0);

    static Geometry Star(double x, double y, double size) =>
        Points(Enumerable.Range(0, 10).Select(i => (i % 2 == 0 ? size : size * 0.45, i * 36.0 - 90)), x, y);

    static Geometry Points(IEnumerable<(double Reach, double Angle)> corners, double x, double y)
    {
        var points = corners.Select(c => new Point(x + c.Reach * Math.Cos(c.Angle * Math.PI / 180), y + c.Reach * Math.Sin(c.Angle * Math.PI / 180))).ToArray();
        var figure = new StreamGeometry();
        using (var draw = figure.Open())
        {
            draw.BeginFigure(points[0], true, true);
            draw.PolyLineTo(points[1..], true, true);
        }
        return figure.Frozen();
    }

    static Pen Pen(Brush ink, double width) => new Pen(ink, width) { LineJoin = PenLineJoin.Miter }.Frozen();
}
