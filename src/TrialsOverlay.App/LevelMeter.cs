using System.Windows;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The four ways the level panel draws its bar.</summary>
public enum MeterLook { Round, Ring, Game, Paper }

/// <summary>
/// The level panel's bar: what was there before the last trial in blue, what the trial gave after it in yellow, as on the game's own
/// Progress page. Drawn in one pass and cheap to draw again, so the yellow part can grow (<see cref="LatestProperty"/>).
/// </summary>
public sealed class LevelMeter : FrameworkElement
{
    /// <summary>The part filled before the last trial, from 0 to 1.</summary>
    public static readonly DependencyProperty EarlierProperty = DependencyProperty.Register(
        nameof(Earlier), typeof(double), typeof(LevelMeter), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>The part the last trial filled, from 0 to 1.</summary>
    public static readonly DependencyProperty LatestProperty = DependencyProperty.Register(
        nameof(Latest), typeof(double), typeof(LevelMeter), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    const double RingWidth = 6;

    static readonly Brush Blue = SpacedText.Hex("#6F9CC4");
    static readonly Brush Yellow = SpacedText.Hex("#FFD21F");
    static readonly Brush Track = SpacedText.Hex("#2BFFFFFF");
    static readonly Brush GameTrack = SpacedText.Hex("#9E0A0C0E");
    static readonly Brush GameEdge = SpacedText.Hex("#A6000000");
    static readonly Brush PaperBlue = SpacedText.Hex("#6A8FAE");
    static readonly Brush PaperYellow = SpacedText.Hex("#F0C808");
    static readonly Brush PaperTrack = SpacedText.Hex("#9A9893");
    static readonly Brush PaperInk = SpacedText.Hex("#2B2A28");
    // The game's bar is hatched: a hair every 5 DIP, leaning 25 degrees.
    static readonly Brush Hatch = MakeHatch(5, 0x29);
    static readonly Brush PaperHatch = MakeHatch(4, 0x33);
    static readonly Pen TrackPen = new Pen(Track, RingWidth).Frozen();
    static readonly Pen BluePen = new Pen(Blue, RingWidth).Frozen();
    static readonly Pen YellowPen = new Pen(Yellow, RingWidth).Frozen();

    readonly MeterLook look;

    public LevelMeter(MeterLook look, double width, double height)
    {
        this.look = look;
        Width = width;
        Height = height;
        IsHitTestVisible = false;
        FlowDirection = FlowDirection.LeftToRight;
    }

    public double Earlier { get => (double)GetValue(EarlierProperty); set => SetValue(EarlierProperty, value); }

    public double Latest { get => (double)GetValue(LatestProperty); set => SetValue(LatestProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        var (width, height) = (ActualWidth, ActualHeight);
        if (width <= 0 || height <= 0) return;
        var earlier = Math.Clamp(Earlier, 0, 1);
        var latest = Math.Clamp(Latest, 0, 1 - earlier);
        switch (look)
        {
            case MeterLook.Ring:
                Ring(dc, width, earlier, latest);
                break;
            case MeterLook.Game:
                dc.DrawRectangle(GameEdge, null, new Rect(0, 0, width, height));
                Fill(dc, new Rect(1, 1, width - 2, height - 2), GameTrack, Blue, Yellow, Hatch, earlier, latest);
                for (var i = 1; i < 5; i++) dc.DrawRectangle(GameEdge, null, new Rect(Math.Round(width * i / 5), 0, 2, height));
                break;
            case MeterLook.Paper:
                dc.DrawRectangle(PaperInk, null, new Rect(0, 0, width, height));
                Fill(dc, new Rect(1.5, 1.5, width - 3, height - 3), PaperTrack, PaperBlue, PaperYellow, PaperHatch, earlier, latest);
                break;
            default:
                var bar = new Rect(0, 0, width, height);
                dc.PushClip(new RectangleGeometry(bar, height / 2, height / 2).Frozen());
                Fill(dc, bar, Track, Blue, Yellow, null, earlier, latest);
                dc.Pop();
                break;
        }
    }

    static void Fill(DrawingContext dc, Rect bar, Brush track, Brush blue, Brush yellow, Brush? hatch, double earlier, double latest)
    {
        dc.DrawRectangle(track, null, bar);
        var before = bar.Width * earlier;
        Part(new Rect(bar.X, bar.Y, before, bar.Height), blue);
        Part(new Rect(bar.X + before, bar.Y, bar.Width * latest, bar.Height), yellow);

        void Part(Rect part, Brush brush)
        {
            if (part.Width <= 0) return;
            dc.DrawRectangle(brush, null, part);
            if (hatch is not null) dc.DrawRectangle(hatch, null, part);
        }
    }

    // From the top, clockwise.
    static void Ring(DrawingContext dc, double size, double earlier, double latest)
    {
        var centre = new Point(size / 2, size / 2);
        var radius = (size - RingWidth) / 2;
        dc.DrawEllipse(null, TrackPen, centre, radius, radius);
        Arc(dc, BluePen, centre, radius, 0, earlier);
        Arc(dc, YellowPen, centre, radius, earlier, earlier + latest);
    }

    static void Arc(DrawingContext dc, Pen pen, Point centre, double radius, double from, double to)
    {
        if (to - from <= 0) return;
        if (to - from >= 0.9999)
        {
            dc.DrawEllipse(null, pen, centre, radius, radius);
            return;
        }
        var arc = new StreamGeometry();
        using (var draw = arc.Open())
        {
            draw.BeginFigure(At(from), false, false);
            draw.ArcTo(At(to), new Size(radius, radius), 0, to - from > 0.5, SweepDirection.Clockwise, true, false);
        }
        dc.DrawGeometry(null, pen, arc.Frozen());

        Point At(double part) => new(centre.X + radius * Math.Sin(2 * Math.PI * part), centre.Y - radius * Math.Cos(2 * Math.PI * part));
    }

    static Brush MakeHatch(double period, byte alpha)
    {
        const double lean = 25 * Math.PI / 180;
        var hair = Color.FromArgb(alpha, 0, 0, 0);
        var clear = Color.FromArgb(0, 0, 0, 0);
        return new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute, SpreadMethod = GradientSpreadMethod.Repeat,
            StartPoint = new Point(0, 0), EndPoint = new Point(period * Math.Cos(lean), period * Math.Sin(lean)),
            GradientStops = { new GradientStop(hair, 0), new GradientStop(hair, 1 / period), new GradientStop(clear, 1 / period), new GradientStop(clear, 1) },
        }.Frozen();
    }
}

/// <summary>A line of text (or a line figure) with a black edge around it, readable on any picture without an effect behind it.</summary>
public sealed class EdgedFigure : FrameworkElement
{
    static readonly Brush EdgeInk = SpacedText.Hex("#E6000000");

    readonly Geometry figure;
    readonly Brush ink;
    readonly double stroke, edge;
    readonly Size size;

    EdgedFigure(Geometry figure, Size size, Brush ink, double stroke, double edge)
    {
        (this.figure, this.size, this.ink, this.stroke, this.edge) = (figure, size, ink, stroke, edge);
        IsHitTestVisible = false;
        FlowDirection = FlowDirection.LeftToRight;
        VerticalAlignment = VerticalAlignment.Center;
    }

    public static EdgedFigure Text(string text, FontFamily font, double size, FontWeight weight, Brush ink)
    {
        // The figure holds the glyphs at 1 DIP per unit: the pixels per DIP only matter to a text that is drawn as text. The digits stay
        // the ones of the other looks beside Arabic letters too.
        var line = new FormattedText(text, Strings.Current.Culture, ModifierPanel.FlowOf(text),
            new Typeface(font, FontStyles.Normal, weight, FontStretches.Normal), size, ink,
            new NumberSubstitution(NumberCultureSource.Text, null, NumberSubstitutionMethod.European), 1);
        var width = line.WidthIncludingTrailingWhitespace;
        // A text that flows right to left hangs from its right end.
        var figure = line.BuildGeometry(new Point(line.FlowDirection == FlowDirection.RightToLeft ? width : 0, 0));
        figure.Freeze();
        return new EdgedFigure(figure, new Size(width, line.Height), ink, 0, 3);
    }

    /// <summary>A line figure of the 24 x 24 grid in a square of <paramref name="size"/>.</summary>
    public static EdgedFigure Icon(Geometry figure, double size, Brush ink)
    {
        var scaled = figure.Clone();
        scaled.Transform = new ScaleTransform(size / 24, size / 24);
        return new EdgedFigure(scaled.Frozen(), new Size(size, size), ink, 1.6, 3);
    }

    protected override Size MeasureOverride(Size availableSize) => size;

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawGeometry(null, Pen(EdgeInk, stroke + edge), figure);
        if (stroke > 0) dc.DrawGeometry(null, Pen(ink, stroke), figure);
        else dc.DrawGeometry(ink, null, figure);
    }

    static Pen Pen(Brush brush, double width) => new Pen(brush, width)
    {
        LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round,
    }.Frozen();
}
