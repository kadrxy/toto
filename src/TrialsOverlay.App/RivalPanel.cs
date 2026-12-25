using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The other team of a Hunt, on the modifier panel's plate: a head line (<c>Rakip takım</c> and, at its far end, the round and the
/// rivals' role as an icon with its name) and under it one row per rival in slot order, a name trimmed with an ellipsis past
/// <see cref="NameWidth"/>. The head follows the language's direction, a name its own letters. No avatars, no ids. Drawn at its size
/// step, smaller when it would not fit the game's area. Code-built; the window that shows it is the host's business.
/// </summary>
public sealed class RivalPanel : ContentControl, IOverlayContent
{
    /// <summary>A name's room: 22 <c>0</c> characters of the label face (Courier Prime, 0.6 em a character) at 13.</summary>
    public const double NameWidth = 22 * 0.6 * NameSize;

    public const double NameSize = 13;
    public const double RowHeight = 18;
    public const double HeadSize = ModifierPanel.LabelSize;
    public const double Icon = 12;

    readonly Border plate;

    public RivalPanel()
    {
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        IsHitTestVisible = false;
        Focusable = false;
        plate = new Border
        {
            Background = ModifierPanel.PlateBrush,
            BorderBrush = ModifierPanel.RimBrush,
            BorderThickness = new Thickness(ModifierPanel.Rim),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(ModifierPanel.Inset),
            Visibility = Visibility.Collapsed,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        Content = plate;
    }

    public FrameworkElement Body => plate;

    /// <summary>The body's size at 100 % in its own DIPs, unrounded: what the fit reads.</summary>
    public Size Natural { get; private set; }

    /// <summary>The drawn size over the 100 % size.</summary>
    public double Scale { get; private set; } = 1;

    public event Action<Size>? ExtentChanged;

    /// <summary>
    /// Draws <paramref name="model"/> in the active language at <paramref name="size"/> percent, or smaller where it would not fit
    /// <paramref name="room"/> (the game's area in DIPs). Raises <see cref="ExtentChanged"/> once with the drawn size.
    /// </summary>
    public void Show(RivalPanelModel model, int size, Size room)
    {
        var chosen = HudSize.Factor(size);
        Draw(model, false);
        Natural = plate.DesiredSize;
        Scale = PanelFit.Scale((Natural.Width, Natural.Height), (room.Width, room.Height), chosen);
        if (Scale == 1)
        {
            // Drawn at 100 %: whole device pixels, unless the rounded body no longer fits its room (as the modifier panel's).
            Draw(model, true);
            if (PanelFit.Scale((plate.DesiredSize.Width, plate.DesiredSize.Height), (room.Width, room.Height), 1) < 1) Draw(model, false);
        }
        else
        {
            var transform = new ScaleTransform(Scale, Scale);
            transform.Freeze();
            plate.LayoutTransform = transform;
            Measure();
        }
        ExtentChanged?.Invoke(plate.DesiredSize);
    }

    // The tree is built again, so every element takes the rounding it is measured with.
    void Draw(RivalPanelModel model, bool rounded)
    {
        UseLayoutRounding = rounded;
        SnapsToDevicePixels = rounded;
        plate.LayoutTransform = null;
        plate.FlowDirection = Strings.Current.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var lines = new StackPanel();
        lines.Children.Add(HeadOf(model));
        foreach (var name in model.Names) lines.Children.Add(RowOf(name));
        plate.Child = lines;
        plate.Visibility = Visibility.Visible;
        Measure();
    }

    // With no limit, after the plate's child or transform changed: every element up to the panel is marked first.
    void Measure()
    {
        for (DependencyObject? at = plate; at is not null && at != this; at = VisualTreeHelper.GetParent(at))
            (at as UIElement)?.InvalidateMeasure();
        InvalidateMeasure();
        Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
    }

    static DockPanel HeadOf(RivalPanelModel model)
    {
        var head = new DockPanel();
        var right = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 0, 0) };
        if (model.Round is { } round)
        {
            var text = TextOf(round.ToString(CultureInfo.InvariantCulture) + "/2", HeadSize);
            text.FlowDirection = FlowDirection.LeftToRight;
            right.Children.Add(text);
        }
        if (model.Role is { } role)
        {
            var reagent = role == HuntRole.Reagent;
            var figure = new Path
            {
                Data = reagent ? LiveGlyphs.RoleReagent : LiveGlyphs.RoleImposter, Stroke = ModifierPanel.LabelInk, StrokeThickness = 2,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
            };
            var grid = new Canvas { Width = 24, Height = 24 };
            grid.Children.Add(figure);
            right.Children.Add(new Viewbox
            {
                Width = Icon, Height = Icon, Child = grid, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 3, 0),
            });
            right.Children.Add(TextOf(reagent ? WindowText.RoleReagent : WindowText.RoleImposter, HeadSize));
        }
        DockPanel.SetDock(right, Dock.Right);
        head.Children.Add(right);
        head.Children.Add(TextOf(WindowText.RivalTeam, HeadSize));
        AutomationProperties.SetName(head, WindowText.RivalTeam);
        return head;
    }

    static TextBlock RowOf(string name)
    {
        var row = TextOf(name, NameSize);
        row.FlowDirection = ModifierPanel.FlowOf(name);
        row.MaxWidth = NameWidth;
        row.Height = RowHeight;
        row.LineHeight = RowHeight;
        row.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        row.TextTrimming = TextTrimming.CharacterEllipsis;
        // The start of the language's line, whichever way the name itself flows.
        row.HorizontalAlignment = HorizontalAlignment.Left;
        return row;
    }

    static TextBlock TextOf(string text, double size) => new()
    {
        Text = text, FontFamily = Art.MonoFont, FontWeight = FontWeights.Bold, FontSize = size, Foreground = ModifierPanel.LabelInk,
        TextWrapping = TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center,
    };
}
