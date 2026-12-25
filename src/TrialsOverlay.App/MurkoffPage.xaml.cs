using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Murkoff notları: what Red Barrels staff said about the app, from the server, as memos: the date and who said it, the statement
/// (its line breaks kept) and the optional source line, small. Where the theme draws art a memo is a typed sheet of the game's
/// paper with a clip (Special Elite, Courier Prime); else it is a note card as wide as the column, in the title face. No logo.
/// The fan-project notice ends the page in every state. Offline shows the offline line, no notes the empty line; before the first
/// answer only the notice shows.
/// </summary>
public partial class MurkoffPage : UserControl, INotesPage
{
    static readonly Brush PaperBack = NotesView.Frozen(new SolidColorBrush(Color.FromRgb(0xE8, 0xE4, 0xDC)));
    static readonly Brush Rule = NotesView.Frozen(new SolidColorBrush(Color.FromArgb(0x40, 0x1B, 0x1B, 0x1B)));
    static readonly Brush SheetDrop = NotesView.Frozen(new SolidColorBrush(Color.FromArgb(0x66, 0x00, 0x00, 0x00)));
    // The plain paper inside Newspaper_paper01, as fractions of the image. The crop cuts the stacked top edge (the top 12 %)
    // and the shadowed borders (6 % off each side, 14 % off the bottom).
    const double PaperSideCut = 0.06, PaperTopCut = 0.12, PaperBottomCut = 0.14;
    static readonly Rect PaperMiddle = new(PaperSideCut, PaperTopCut, 1 - 2 * PaperSideCut, 1 - PaperTopCut - PaperBottomCut);

    bool _known;
    IReadOnlyList<NoteItem>? _items;

    public MurkoffPage()
    {
        InitializeComponent();
        // The fade at the top edge draws the whole page a second time: only where the theme draws art (Modern draws in software).
        if (!PageGlyphs.DrawsArt) ScrollHost.OpacityMask = null;
        // Without the paper the first memo starts where the first release does (Güncellemeler's column starts 8 lower).
        if (!PageGlyphs.DrawsArt) Body.Margin = new Thickness(0, 8, 0, 0);
        // The column is the memos and the notice together.
        NotesView.KeepColumn(ScrollHost, (FrameworkElement)Body.Parent);
        Disclaimer.Foreground = InkScale.Active.At(0x66);
        AutomationProperties.SetAutomationId(Disclaimer, "notes-disclaimer");
        Disclaimer.Text = WindowText.NotesDisclaimer;
    }

    ScrollViewer INotesPage.Scroll => ScrollHost;

    /// <summary>Shows the Murkoff notes in the active language; null: the server could not be reached.</summary>
    public void Show(IReadOnlyList<NoteItem>? items)
    {
        _known = true;
        _items = items;
        Build();
    }

    /// <summary>Rebuilds the page (and its notice) in the active language.</summary>
    public void ApplyLanguage()
    {
        Disclaimer.Text = WindowText.NotesDisclaimer;
        Build();
    }

    void Build()
    {
        Body.Children.Clear();
        if (!_known) return;
        var icon = PageGlyphs.Icon(ArtNames.CustoPlayerIcon, PageGlyphs.FileText);
        if (_items is null)
        {
            Body.Children.Add(NotesView.StateLine(WindowText.AccessOffline, icon));
            return;
        }
        if (_items.Count == 0)
        {
            Body.Children.Add(NotesView.StateLine(WindowText.NotesEmpty, icon));
            return;
        }
        var turkish = NotesView.ShowsTurkish;
        var art = PageGlyphs.DrawsArt;
        foreach (var item in _items) Body.Children.Add(art ? Memo(item, turkish) : PlainMemo(item, turkish));
    }

    // One memo without art: a note card, the same lines in the title face. Nothing of the paper or the clip is asked for.
    static FrameworkElement PlainMemo(NoteItem item, bool turkish)
    {
        var ink = InkScale.Active.At(0xFF);
        var rule = new Rectangle { Height = 1, Margin = new Thickness(0, 9, 0, 13), IsHitTestVisible = false };
        rule.SetResourceReference(Shape.FillProperty, "CardLine");
        var statement = NotesView.NoteText(item.TextFor(turkish), "TitleFont", 15, ink, "memo-text");
        statement.LineHeight = 23;
        // A line as wide as the column is too long to read.
        statement.MaxWidth = 760;
        statement.HorizontalAlignment = HorizontalAlignment.Left;

        var text = new StackPanel();
        text.Children.Add(Head(item, 15, ink));
        text.Children.Add(rule);
        text.Children.Add(statement);
        if (!string.IsNullOrWhiteSpace(item.Source)) text.Children.Add(SourceLine(item.Source, "TitleFont", InkScale.Active.At(0xB3)));

        var memo = NotesView.Card(text, new Thickness(22, 18, 22, 18));
        memo.Margin = new Thickness(0, 0, 0, 14);
        AutomationProperties.SetAutomationId(memo, "memo-card");
        return memo;
    }

    // "date · who": the date as the language writes it, then who said it (a long name wraps beside the date).
    static DockPanel Head(NoteItem item, double size, Brush ink)
    {
        var head = new DockPanel { LastChildFill = true };
        if (item.Date is { } date)
        {
            var day = NotesView.DateBlock(date, "TitleFont", size, ink, "memo-date");
            DockPanel.SetDock(day, Dock.Left);
            head.Children.Add(day);
            var dot = NotesView.NoteText("·", "TitleFont", size, ink, "memo-dot");
            dot.Margin = new Thickness(8, 0, 8, 0);
            DockPanel.SetDock(dot, Dock.Left);
            head.Children.Add(dot);
        }
        head.Children.Add(NotesView.NoteText(item.Who ?? string.Empty, "TitleFont", size, ink, "memo-who"));
        return head;
    }

    static TextBlock SourceLine(string source, string font, Brush ink)
    {
        var line = NotesView.NoteText(source, font, 12.5, ink, "memo-source");
        line.Margin = new Thickness(0, 14, 0, 0);
        return line;
    }

    // One memo: the paper (a plain sheet when the art is missing), the typed lines on it and the clip over its top edge.
    static FrameworkElement Memo(NoteItem item, bool turkish)
    {
        var memo = new Grid { Width = 860, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 0) };
        AutomationProperties.SetAutomationId(memo, "memo-card");
        // A soft drop under the sheet (no effect: the page may hold many memos).
        memo.Children.Add(new Border { Background = SheetDrop, CornerRadius = new CornerRadius(3), Margin = new Thickness(2, 5, -2, -6), IsHitTestVisible = false });
        // The paper is a fill, never a size (the memo is as tall as its lines): the art's plain middle, its stacked top edge and
        // shadowed borders cut away, covering the sheet unstretched; a plain sheet when the art is missing.
        var sheet = Art.Image(ArtNames.NewspaperPaper) is { } paper
            ? NotesView.Frozen(new ImageBrush(paper) { Viewbox = PaperMiddle, Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top })
            : PaperBack;
        memo.Children.Add(new Border { Background = sheet, CornerRadius = new CornerRadius(2), IsHitTestVisible = false });

        var text = new StackPanel { Margin = new Thickness(46, 34, 46, 30) };
        text.Children.Add(Head(item, 17, PaperInk.Ink));
        text.Children.Add(new Rectangle { Height = 1, Fill = Rule, Margin = new Thickness(0, 9, 0, 13), IsHitTestVisible = false });
        var statement = NotesView.NoteText(item.TextFor(turkish), "MonoFont", 15, PaperInk.Ink, "memo-text");
        statement.LineHeight = 23;
        text.Children.Add(statement);
        if (!string.IsNullOrWhiteSpace(item.Source)) text.Children.Add(SourceLine(item.Source, "MonoFont", PaperInk.Soft));
        memo.Children.Add(text);

        if (Art.Image(ArtNames.Clip) is { } clip)
        {
            var image = new Image
            {
                Source = clip,
                Width = 22,
                Height = 44,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(40, -18, 0, 0),
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = NotesView.Frozen(new RotateTransform(-4)),
                IsHitTestVisible = false,
            };
            AutomationProperties.SetAutomationId(image, "memo-clip");
            memo.Children.Add(image);
        }
        return memo;
    }
}
