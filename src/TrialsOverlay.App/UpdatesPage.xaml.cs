using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Güncellemeler: the bundled release notes, newest first, on a timeline: each release is a card with its version, its date (none
/// until it is released) and its lines; the newest one is marked in red. No releases show the empty line.
/// </summary>
public partial class UpdatesPage : UserControl, INotesPage
{
    // The node's centre and the version line's middle: 14 (card padding) + 15 (half the version line).
    const double NodeCentre = 29;

    IReadOnlyList<ReleaseNote> _releases = Array.Empty<ReleaseNote>();

    public UpdatesPage()
    {
        InitializeComponent();
        // The fade at the top edge draws the whole page a second time: only where the theme draws art (Modern draws in software).
        if (!PageGlyphs.DrawsArt) ScrollHost.OpacityMask = null;
        NotesView.KeepColumn(ScrollHost, Body);
    }

    ScrollViewer INotesPage.Scroll => ScrollHost;

    /// <summary>Shows these releases in the active language.</summary>
    public void Show(IReadOnlyList<ReleaseNote> releases)
    {
        _releases = releases;
        Build();
    }

    /// <summary>Rebuilds the page in the active language.</summary>
    public void ApplyLanguage() => Build();

    void Build()
    {
        Body.Children.Clear();
        if (_releases.Count == 0)
        {
            Body.Children.Add(NotesView.StateLine(WindowText.NotesEmpty, PageGlyphs.Icon(ArtNames.ObjectiveCheckmark, PageGlyphs.Bundled("list-checks"))));
            return;
        }
        var turkish = NotesView.ShowsTurkish;
        for (var i = 0; i < _releases.Count; i++) Body.Children.Add(Release(_releases[i], turkish, i, _releases.Count));
    }

    // One release: the timeline (its node, the line to its neighbours) and its card.
    static FrameworkElement Release(ReleaseNote release, bool turkish, int index, int count)
    {
        var newest = index == 0;
        var last = index == count - 1;
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        AutomationProperties.SetAutomationId(row, "notes-release");

        // The line joins the nodes: from this node down (not past the last one) and from the previous one (not above the first).
        if (count > 1)
            row.Children.Add(new Rectangle
            {
                Width = 2,
                Fill = NotesView.Ink(0x1F),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = last ? VerticalAlignment.Top : VerticalAlignment.Stretch,
                Height = last ? NodeCentre : double.NaN,
                Margin = new Thickness(0, newest ? NodeCentre : 0, 0, 0),
                IsHitTestVisible = false,
            });
        if (newest)
            row.Children.Add(Node(22, InkScale.Active.Red(0x38), null));
        if (newest)
        {
            row.Children.Add(Node(12, InkScale.Active.Red(), null));
        }
        else
        {
            // The plain node is a ring that hides the line behind it: the theme's colour for that.
            var node = Node(12, null, NotesView.Ink(0x66));
            node.SetResourceReference(Shape.FillProperty, "NodeBack");
            row.Children.Add(node);
        }

        var content = new StackPanel();
        var header = new DockPanel { LastChildFill = true };
        if (release.Date is { } date)
        {
            var day = NotesView.DateBlock(date, "MonoFont", 13, InkScale.Active.At(0x8C), "notes-date");
            day.VerticalAlignment = VerticalAlignment.Center;
            day.Margin = new Thickness(16, 2, 0, 0);
            DockPanel.SetDock(day, Dock.Right);
            header.Children.Add(day);
        }
        var version = NotesView.NoteText(release.Version, "SignFont", 22, InkScale.Active.At(0xFF), "notes-version");
        version.FontWeight = FontWeights.SemiBold;
        version.LineHeight = 30;
        version.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        // Modern has no sign face: the number is in the UI face, its digits of one width.
        if (!PageGlyphs.DrawsArt)
        {
            version.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
            version.FontSize = 20;
            Typography.SetNumeralAlignment(version, FontNumeralAlignment.Tabular);
        }
        header.Children.Add(version);
        content.Children.Add(header);

        var lines = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        foreach (var line in release.Lines) lines.Children.Add(LineRow(line.For(turkish), newest));
        content.Children.Add(lines);

        var card = NotesView.Card(content, new Thickness(22, 14, 22, 12), newest);
        card.Margin = new Thickness(0, 0, 0, last ? 0 : 14);
        Grid.SetColumn(card, 1);
        row.Children.Add(card);
        return row;
    }

    // A timeline node: a disc of <size> centred on the version line.
    static Ellipse Node(double size, Brush? fill, Brush? rim) => new()
    {
        Width = size,
        Height = size,
        Fill = fill,
        Stroke = rim,
        StrokeThickness = rim is null ? 0 : 2,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Top,
        Margin = new Thickness(0, NodeCentre - size / 2, 0, 0),
        IsHitTestVisible = false,
    };

    // One line of a release: a small diamond, then the text (wrapping).
    static FrameworkElement LineRow(string text, bool newest)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 5) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(new Rectangle
        {
            Width = 6,
            Height = 6,
            Fill = newest ? InkScale.Active.Red() : NotesView.Ink(0x73),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(2, 8, 0, 0),
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = NotesView.Frozen(new RotateTransform(45)),
            IsHitTestVisible = false,
        });
        var block = NotesView.NoteText(text, "UiFont", 14, InkScale.Active.At(0xE0), "notes-line");
        block.LineHeight = 21;
        Grid.SetColumn(block, 1);
        row.Children.Add(block);
        return row;
    }
}
