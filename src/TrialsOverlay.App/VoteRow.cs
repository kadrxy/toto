using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The vote row under a community code (spec B): a check and a cross, each an icon button with its count, drawn as
/// vector paths. The caller's vote is drawn selected: the check filled with the KAYITLI stamp's green and ink, the cross
/// with the app red. A press raises <see cref="Pressed"/> with the button's vote; the owner applies it (pressing the
/// selected one clears it) and shows the new state through <see cref="Show"/>. Drawn in the live design's look
/// (<see cref="ILookable"/>: dark for designs 5 and 6, ink on paper for 7, Glass under Modern, where the selected button is
/// outlined and washed in its colour instead of filled), left to right in every language, never
/// focusable (like every live view button). Accessible names <see cref="WindowText.VoteUp"/> / <see cref="WindowText.VoteDown"/>.
/// </summary>
public sealed class VoteRow : StackPanel, ILookable
{
    /// <summary>The height of a vote button.</summary>
    public const double ButtonHeight = 34;

    static readonly Geometry CheckIcon = Frozen(Geometry.Parse("M 2.5,8.5 L 6.5,12.5 L 13.5,3.5"));
    static readonly Geometry CrossIcon = Frozen(Geometry.Parse("M 3.5,3.5 L 12.5,12.5 M 12.5,3.5 L 3.5,12.5"));

    // The selected looks, the same in both designs: the stamp's green with its label ink, the app red with white.
    static readonly Brush StampGreen = SpacedText.Hex("#5FBF6A");
    static readonly Brush StampInk = SpacedText.Hex("#0D0E12");
    static readonly Brush AppRed = SpacedText.Hex("#EF4444");
    static readonly Brush White = SpacedText.Hex("#FFFFFF");

    // The idle looks: a dark pill with a faint edge (designs 5 and 6), an ink outline on paper (design 7).
    static readonly Brush DarkFill = SpacedText.Hex("#B31C1D23");
    static readonly Brush DarkEdge = SpacedText.Hex("#3DFFFFFF");
    static readonly Brush DarkIcon = SpacedText.Hex("#D9FFFFFF");
    static readonly Brush DarkCount = SpacedText.Hex("#B3FFFFFF");

    readonly Choice up;
    readonly Choice down;
    CodeMeta shown = new(null, 0, 0, CodeVote.None);
    CodeLook look = CodeLook.Dark;

    /// <param name="resources">Where the live view's <c>PickKey</c> button style comes from.</param>
    public VoteRow(FrameworkElement resources)
    {
        Orientation = Orientation.Horizontal;
        FlowDirection = FlowDirection.LeftToRight;
        var style = (Style)resources.FindResource("PickKey");
        up = new Choice(style, CheckIcon, () => Pressed?.Invoke(CodeVote.Up));
        down = new Choice(style, CrossIcon, () => Pressed?.Invoke(CodeVote.Down));
        down.Button.Margin = new Thickness(8, 0, 0, 0);
        Children.Add(up.Button);
        Children.Add(down.Button);
        ApplyLanguage();
        Redraw();
    }

    /// <summary>A button was pressed: the vote it stands for (pressing the selected one is the owner's to clear).</summary>
    public event Action<CodeVote>? Pressed;

    /// <summary>The look the row is drawn in.</summary>
    public CodeLook Look => look;

    /// <summary>What the row shows now: the counts and the caller's vote.</summary>
    public CodeMeta Shown => shown;

    /// <summary>The check button (its accessible name is <see cref="WindowText.VoteUp"/>).</summary>
    public Button UpButton => up.Button;

    /// <summary>The cross button (its accessible name is <see cref="WindowText.VoteDown"/>).</summary>
    public Button DownButton => down.Button;

    /// <summary>Shows the counts of <paramref name="meta"/> and its <see cref="CodeMeta.Mine"/> as the selected button.</summary>
    public void Show(CodeMeta meta)
    {
        shown = meta;
        Redraw();
    }

    public void SetLook(CodeLook codeLook)
    {
        look = codeLook;
        Redraw();
    }

    /// <summary>Re-texts the accessible names in the active language.</summary>
    public void ApplyLanguage()
    {
        AutomationProperties.SetName(up.Button, WindowText.VoteUp);
        AutomationProperties.SetName(down.Button, WindowText.VoteDown);
    }

    void Redraw()
    {
        foreach (var button in new[] { up.Button, down.Button })
            Motion.SetFeedback(button, LookTokens.Feedback(look));
        up.Draw(shown.Up, shown.Mine == CodeVote.Up, look, StampGreen, StampInk, GlassInk.StampFill, GlassInk.Good);
        down.Draw(shown.Down, shown.Mine == CodeVote.Down, look, AppRed, White, GlassInk.RedWash, GlassInk.Red);
    }

    static Geometry Frozen(Geometry geometry)
    {
        geometry.Freeze();
        return geometry;
    }

    // One button: a pill with the icon and the count; the colours follow the selected state and the look.
    sealed class Choice
    {
        readonly Border pill;
        readonly Path icon;
        readonly TextBlock count;

        public Choice(Style style, Geometry glyph, Action press)
        {
            icon = new Path
            {
                Data = glyph, Width = 16, Height = 16, StrokeThickness = 2.2, Stretch = Stretch.None,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                VerticalAlignment = VerticalAlignment.Center,
            };
            count = new TextBlock { FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var content = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            content.Children.Add(icon);
            content.Children.Add(count);
            pill = new Border
            {
                Height = ButtonHeight, MinWidth = 58, CornerRadius = new CornerRadius(ButtonHeight / 2),
                Padding = new Thickness(12, 0, 14, 0), Child = content,
            };
            Button = new Button { Style = style, Content = pill, VerticalAlignment = VerticalAlignment.Center };
            Button.Click += (_, _) => press();
        }

        public Button Button { get; }

        // A selected button: Dark and Paper fill it with <fill> and ink on it; Glass washes it and draws edge, icon and count in <mark>.
        public void Draw(int value, bool selected, CodeLook look, Brush fill, Brush ink, Brush wash, Brush mark)
        {
            var paper = look == CodeLook.Paper;
            var glass = look == CodeLook.Glass;
            count.Text = value.ToString(CultureInfo.InvariantCulture);
            count.SetResourceReference(TextBlock.FontFamilyProperty, paper ? "MonoFont" : "UiFont");
            count.FontSize = paper ? 17 : 14; // the typewriter face draws its digits smaller
            count.FontWeight = glass ? FontWeights.SemiBold : FontWeights.Bold;
            if (glass) Typography.SetNumeralAlignment(count, FontNumeralAlignment.Tabular);
            else count.ClearValue(Typography.NumeralAlignmentProperty);
            pill.BorderThickness = new Thickness(glass ? 1 : 1.5);
            if (selected)
            {
                pill.Background = LookTokens.Pick(look, fill, fill, wash);
                pill.BorderBrush = LookTokens.Pick(look, fill, fill, mark);
                icon.Stroke = LookTokens.Pick(look, ink, ink, mark);
                count.Foreground = LookTokens.Pick(look, ink, ink, mark);
                return;
            }
            pill.Background = LookTokens.Pick(look, DarkFill, Brushes.Transparent, GlassInk.KeyFace);
            pill.BorderBrush = LookTokens.Pick(look, DarkEdge, PaperInk.Line, GlassInk.KeyBorder);
            icon.Stroke = LookTokens.Pick(look, DarkIcon, PaperInk.Ink, GlassInk.Ink);
            count.Foreground = LookTokens.Pick(look, DarkCount, PaperInk.Soft, GlassInk.Soft);
        }
    }
}
