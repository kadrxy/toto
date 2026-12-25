using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The panel that replaces the code area for a trial without a puzzle code: a title and one calm line, no buttons.
/// Dark look: the double list plate (600 x 132). Paper look (design 7): the same two lines in ink inside a dashed outline.
/// Glass look (Modern): a glass plate with a 1 px edge and rounded corners.
/// </summary>
public sealed class NoCodePanel : Border, ILookable, ILanguageAware
{
    readonly TextBlock title = new() { FontSize = 25, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
    readonly TextBlock line = new() { FontSize = 15, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    readonly Rectangle outline = new()
    {
        Stroke = PaperInk.Line, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 3, 2 },
        RadiusX = 4, RadiusY = 4, IsHitTestVisible = false,
    };
    public NoCodePanel()
    {
        Width = 600;
        Height = 132;
        HorizontalAlignment = HorizontalAlignment.Center;
        title.SetResourceReference(TextBlock.FontFamilyProperty, "TitleFont");
        title.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
        line.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(30, 0, 30, 0) };
        texts.Children.Add(title);
        texts.Children.Add(line);
        var grid = new Grid();
        grid.Children.Add(outline);
        grid.Children.Add(texts);
        Child = grid;
        ApplyLanguage(); // drawn at the first SetLook: the plate's art is asked for only where Dark is drawn
    }

    /// <summary>The look the panel is drawn in.</summary>
    public CodeLook Look { get; private set; }

    public void SetLook(CodeLook look)
    {
        Look = look;
        var paper = look == CodeLook.Paper;
        var glass = look == CodeLook.Glass;
        // A switch, not a pick: only the Dark look reads the plate's art.
        Background = look switch
        {
            CodeLook.Paper => Brushes.Transparent,
            CodeLook.Glass => GlassInk.Plate,
            _ => ArtBrush.Fill(ArtNames.ListBackgroundDouble, ArtWidths.Plate) ?? SpacedText.Hex("#17181D"),
        };
        BorderBrush = glass ? GlassInk.PlateEdge : null;
        BorderThickness = new Thickness(glass ? 1 : 0);
        CornerRadius = new CornerRadius(glass ? GlassInk.PlateRadius : 0);
        outline.Visibility = paper ? Visibility.Visible : Visibility.Collapsed;
        title.Foreground = LookTokens.Pick(look, Brushes.White, PaperInk.Ink, GlassInk.Ink);
        line.Foreground = LookTokens.Pick(look, SpacedText.Hex("#B3FFFFFF"), PaperInk.Soft, GlassInk.Soft);
        line.SetResourceReference(TextBlock.FontFamilyProperty, paper ? "MonoFont" : "UiFont");
        line.FontWeight = paper ? FontWeights.Bold : FontWeights.Normal;
        line.Margin = new Thickness(0, paper ? 14 : 8, 0, 0);
    }

    bool soon;

    /// <summary>Chooses the texts: the coming-soon pair when <paramref name="soon"/>, else the no-code pair.</summary>
    public void Show(bool soon)
    {
        this.soon = soon;
        ApplyLanguage();
    }

    public void ApplyLanguage()
    {
        title.Text = soon ? WindowText.SoonTitle : WindowText.NoCodeTitle;
        line.Text = soon ? WindowText.SoonLine : WindowText.NoCodeLine;
    }
}
