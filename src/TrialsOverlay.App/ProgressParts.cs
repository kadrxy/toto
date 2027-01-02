using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>What the two tabs of İlerleme share: number and time texts, the trial's photo and name, icons, colours and cards.</summary>
internal static class ProgressParts
{
    // The parts of a trial's XP and the bars (checked for colour blindness on the dark cards); a text is never in these colours.
    public static readonly Brush Completion = SpacedText.Hex("#3987E5");
    public static readonly Brush Grade = SpacedText.Hex("#C98500");
    public static readonly Brush Performance = SpacedText.Hex("#199E70");
    public static readonly Brush Bonus = SpacedText.Hex("#9085E9");

    /// <summary>The level bar: what was there before the last gain, and the gain.</summary>
    public static readonly Brush Earlier = SpacedText.Hex("#7D9CB8");
    public static readonly Brush Gain = SpacedText.Hex("#F2C500");
    public static readonly Brush Good = SpacedText.Hex("#8FD99A");
    public static readonly Brush GoodEdge = SpacedText.Hex("#BF5FBF6A");
    public static readonly Brush Harm = SpacedText.Hex("#FF8A8D");
    public static readonly Brush Track = SpacedText.Hex("#1FFFFFFF");
    public static readonly Brush Line = SpacedText.Hex("#14FFFFFF");

    /// <summary>A number with the language's group separator.</summary>
    public static string Number(int value) => Locales.WithoutFormatCharacters(value.ToString("N0", Strings.Current.Culture));

    /// <summary>A time in whole minutes, from an hour up in hours and minutes.</summary>
    public static string Span(double minutes)
    {
        var whole = (int)Math.Round(Math.Clamp(minutes, 0, 600_000));
        return whole < 60 ? WindowText.SpanMinutes(whole) : WindowText.SpanHours(whole / 60, whole % 60);
    }

    /// <summary>The kind of a trial: the difficulty, with Escalation's name before it for a trial of that program.</summary>
    /// <summary>The name of a kind of trial: the trial's, or Escalation's, whose stages bring any trial.</summary>
    public static string Name(string trialId, bool escalation) => escalation ? Strings.Current.Program("programchain") : TrialCatalog.TrialName(trialId);

    /// <summary>Its difficulty; Escalation's stages have any.</summary>
    public static string Kind(TrialRuns runs) => runs.Escalation ? "" : DifficultyBadge.For(runs.Difficulty)?.Title ?? runs.Difficulty;

    /// <summary>The trial's photo cropped to the box (the look of İstatistik's rows), or a plain dark box.</summary>
    public static Border Thumb(string trialId, double width, double height)
    {
        var box = new Border
        {
            Width = width, Height = height, Background = Track, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
        };
        box.SetResourceReference(FrameworkElement.StyleProperty, "StatThumb");
        if (PhotoBrush(trialId) is { } brush) box.Background = brush;
        return box;
    }

    /// <summary>The trial's photo as a brush that fills its box, null when there is none; a <paramref name="passing"/> one is not kept (<see cref="Art.Passing"/>).</summary>
    public static ImageBrush? PhotoBrush(string trialId, int width = ArtWidths.ListPhoto, bool passing = false)
    {
        if (ArtNames.Photo(trialId) is not { } name || (passing ? Art.Passing(name, width) : Art.Image(name, width)) is not { } image) return null;
        var brush = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        brush.Freeze();
        return brush;
    }

    /// <summary>A line icon (a 24 x 24 figure stroked in <paramref name="ink"/>) in a square of <paramref name="size"/>.</summary>
    public static FrameworkElement Icon(Geometry figure, double size, Brush ink, double stroke = 2) => new Viewbox
    {
        Width = size, Height = size, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center,
        Child = new Canvas
        {
            Width = 24, Height = 24, FlowDirection = FlowDirection.LeftToRight,
            Children =
            {
                new System.Windows.Shapes.Path
                {
                    Data = figure, Stroke = ink, StrokeThickness = stroke, StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                },
            },
        },
    };

    /// <summary>A figure of the drawing's own icon data (Lucide paths, one or more).</summary>
    public static Geometry Figure(params string[] paths) => RailGlyphs.Group(paths);

    /// <summary>A text in the page's face. <paramref name="ink"/> null: the theme's text colour.</summary>
    public static TextBlock Text(string text, double size, FontWeight weight, Brush? ink = null)
    {
        var block = new TextBlock
        {
            Text = text, FontSize = size, FontWeight = weight, Foreground = ink ?? InkScale.Active.At(0xFF),
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
        };
        block.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        block.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
        return block;
    }

    /// <summary>A number or a sum: always left to right.</summary>
    public static TextBlock Figures(string text, double size, FontWeight weight, Brush? ink = null)
    {
        var block = Text(text, size, weight, ink);
        block.FlowDirection = FlowDirection.LeftToRight;
        return block;
    }

    /// <summary>A card's small label, in the look of the pages' section labels.</summary>
    public static StackPanel Label(string text)
    {
        var host = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        SettingsView.SetLabel(host, text);
        return host;
    }

    /// <summary>A glass card (the pages' card with its shade) around <paramref name="content"/>.</summary>
    public static Grid Card(UIElement content, Thickness padding)
    {
        var shade = new SoftShadow();
        shade.SetResourceReference(FrameworkElement.StyleProperty, "CardShade");
        var card = new PageCard { Child = content, Padding = padding };
        card.SetResourceReference(FrameworkElement.StyleProperty, "PageCard");
        return new Grid { Children = { shade, card } };
    }
}
