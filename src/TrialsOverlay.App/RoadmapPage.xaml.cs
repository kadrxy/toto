using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Yakında: the roadmap from the server, one card per item in the server's order: its title, its optional line and its state
/// (Planlandı, or Yapılıyor with the game's in-progress tag and a red edge). Offline shows the offline line, no items the empty line;
/// before the first answer the page is blank.
/// </summary>
public partial class RoadmapPage : UserControl, INotesPage
{
    bool _known;
    IReadOnlyList<NoteItem>? _items;

    public RoadmapPage()
    {
        InitializeComponent();
        // The fade at the top edge draws the whole page a second time: only where the theme draws art (Modern draws in software).
        if (!PageGlyphs.DrawsArt) ScrollHost.OpacityMask = null;
        NotesView.KeepColumn(ScrollHost, Body);
    }

    ScrollViewer INotesPage.Scroll => ScrollHost;

    /// <summary>Shows the roadmap items in the active language; null: the server could not be reached.</summary>
    public void Show(IReadOnlyList<NoteItem>? items)
    {
        _known = true;
        _items = items;
        Build();
    }

    /// <summary>Rebuilds the page in the active language.</summary>
    public void ApplyLanguage() => Build();

    void Build()
    {
        Body.Children.Clear();
        if (!_known) return;
        var icon = PageGlyphs.Icon(ArtNames.ItemTimeExtender, PageGlyphs.Hourglass);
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
        foreach (var item in _items) Body.Children.Add(Item(item, turkish));
    }

    // One item: a thin edge (red while it is being done), the title over the optional line, the state tag at the right.
    static FrameworkElement Item(NoteItem item, bool turkish)
    {
        var doing = item.State == NoteState.Doing;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        grid.Children.Add(new Rectangle
        {
            Width = 3,
            RadiusX = 1.5,
            RadiusY = 1.5,
            Fill = doing ? InkScale.Active.Red() : NotesView.Ink(0x2E),
            Margin = new Thickness(0, 2, 16, 2),
            IsHitTestVisible = false,
        });

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var title = NotesView.NoteText(item.TitleFor(turkish) ?? string.Empty, "UiFont", 16, InkScale.Active.At(0xFF), "roadmap-title");
        title.FontWeight = FontWeights.SemiBold;
        text.Children.Add(title);
        if (item.TextFor(turkish) is { Length: > 0 } line && !string.IsNullOrWhiteSpace(line))
        {
            var lineBlock = NotesView.NoteText(line, "UiFont", 13.5, InkScale.Active.At(0xA6), "roadmap-text");
            lineBlock.LineHeight = 20;
            lineBlock.Margin = new Thickness(0, 4, 0, 0);
            text.Children.Add(lineBlock);
        }
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        var tag = StateTag(doing);
        Grid.SetColumn(tag, 2);
        grid.Children.Add(tag);

        var card = NotesView.Card(grid, new Thickness(16, 14, 16, 14));
        card.Margin = new Thickness(0, 0, 0, 10);
        AutomationProperties.SetAutomationId(card, "roadmap-card");
        return card;
    }

    // The state tag: a pill with Yapılıyor (red, with the game's in-progress tag where the theme draws art, else a red disc), or with
    // a ring and Planlandı (quiet).
    static FrameworkElement StateTag(bool doing)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var art = doing && PageGlyphs.DrawsArt;
        if (art)
            row.Children.Add(new Image { Source = Art.Image(ArtNames.TagInProgress), Width = 18, Height = 18, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
        else
        {
            var mark = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(2, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            if (doing)
            {
                mark.Fill = InkScale.Active.Red();
            }
            else
            {
                mark.Stroke = NotesView.Ink(0x8C);
                mark.StrokeThickness = 1.5;
            }
            row.Children.Add(mark);
        }
        var label = NotesView.AppText(doing ? WindowText.RoadmapDoing : WindowText.RoadmapPlanned, 12.5, InkScale.Active.At(doing ? (byte)0xFF : (byte)0xB3), "roadmap-tag-text");
        label.FontWeight = FontWeights.SemiBold;
        label.TextWrapping = TextWrapping.NoWrap;
        label.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(label);
        var pill = new Border
        {
            Child = row,
            CornerRadius = new CornerRadius(13),
            Padding = new Thickness(art ? 6 : 10, 3, 12, 3),
            MinHeight = 26,
            Margin = new Thickness(18, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Background = doing ? InkScale.Active.Red(0x2E) : NotesView.Ink(0x0F),
            BorderBrush = doing ? InkScale.Active.Red(InkScale.Active.Rim(0x2E, 0x80)) : NotesView.Ink(InkScale.Active.Rim(0x0F, 0x26)),
            BorderThickness = new Thickness(1),
        };
        AutomationProperties.SetAutomationId(pill, "roadmap-tag");
        AutomationProperties.SetName(pill, label.Text);
        return pill;
    }
}
