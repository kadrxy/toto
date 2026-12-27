using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The Not defteri page: every trial in a list, those with a note first (<see cref="NoteOrder"/>), and beside it the open one with its photo,
/// its map and its note, the same field on the same notes as Canlı durum's (<see cref="NotePanel"/>). The order is made when the page opens
/// (<see cref="Open"/>) and stays while it is open, so that no row moves under the player's hand; a note written meanwhile changes its row's
/// line, and a trial the app does not know, played meanwhile, gets a row of its own. In the list the arrows move, Enter goes to the text,
/// and Esc in the text comes back.
/// </summary>
public partial class NotebookView : UserControl
{
    static readonly Duration NamesIn = new(TimeSpan.FromMilliseconds(200));
    const double NamesRise = 6;
    const double RowHeight = 58; // the rows' style

    /// <summary>A trial in the list; its text is what a screen reader says and what typing a letter in the list looks for.</summary>
    sealed class Entry
    {
        public required string Id { get; init; }

        public required string Name { get; init; }

        /// <summary>The first line of its note, or null without one.</summary>
        public string? Line { get; set; }

        public bool Live { get; set; }

        public override string ToString() => Name + (Live ? ", " + WindowText.LivePill : "") + ", " + (Line ?? WindowText.NoNote);
    }

    readonly List<Entry> entries = new();
    int noted; // how many stood first for their notes when the list was made
    NoteBook? notes;
    string? playing;
    bool listing; // the list is being filled

    public NotebookView()
    {
        InitializeComponent();
        var ink = InkScale.Active;
        var art = PageGlyphs.DrawsArt;
        // The rail's looks: under the mouse a breath of white, the open one lit (Modern) or in the theme's red with the red mark (Outlast).
        Resources["RowHover"] = SpacedText.Hex("#0FFFFFFF");
        Resources["RowOpen"] = art ? ink.Red(0x24) : SpacedText.Hex("#1FFFFFFF");
        Resources["RowOpenEdge"] = art ? Brushes.Transparent : SpacedText.Hex("#43FFFFFF");
        Resources["RowMark"] = art ? ink.Red() : Brushes.Transparent;
        Resources["RowCorner"] = new CornerRadius(art ? 6 : 10);
        // The photo fills the card's top inside its edge.
        var corner = Math.Max(0, ((CornerRadius)FindResource("GlassRadius")).TopLeft - 1);
        if (art) corner = 7;
        Photo.CornerRadius = PhotoShade.CornerRadius = new CornerRadius(corner, corner, 0, 0);
        TrialName.FontSize = art ? 25 : 24;
        TrialName.FontWeight = art ? FontWeights.Normal : FontWeights.Bold;
        Rows.Build = item => Row((Entry)item);
        Rows.KeyOf = item => ((Entry)item).Id;
        Editor.UsePageLook();
        Editor.GiveBack = () => Rows.Place(Rows.SelectedIndex);
        ApplyLanguage();
    }

    /// <summary>The note field of the open trial.</summary>
    public NotePanel Note => Editor;

    /// <summary>The open trial's id, or null before the page was opened once.</summary>
    public string? Chosen { get; private set; }

    /// <summary>The trials in the list's order (empty before the page was opened once).</summary>
    public IReadOnlyList<string> Listed => entries.Select(entry => entry.Id).ToList();

    /// <summary>The trial being played now, which carries Canlı durum's live sign; null while none is.</summary>
    public string? Playing
    {
        get => playing;
        set
        {
            if (playing == value) return;
            playing = value;
            ShowLive();
            if (entries.Count == 0) return;
            // A trial the app does not know has no row until it is played.
            if (value is not null && !entries.Any(entry => Same(entry.Id, value)) && NoteBook.IsTrialId(value)) Insert(value);
            foreach (var entry in entries) Refresh(entry);
        }
    }

    /// <summary>The notes the page lists and writes. Set once at startup.</summary>
    public void Bind(NoteBook book)
    {
        if (notes is not null) notes.Changed -= OnNoteChanged;
        notes = book;
        Editor.Bind(book);
        book.Changed += OnNoteChanged;
    }

    /// <summary>Lets the page go when its shell is replaced: the note is saved and the page stops following the notes.</summary>
    public void Release()
    {
        Editor.Release();
        if (notes is not null) notes.Changed -= OnNoteChanged;
        notes = null;
    }

    /// <summary>Saves the open note as it stands now; nothing when it is saved already.</summary>
    public void KeepNote() => Editor.Save();

    /// <summary>
    /// The page opens: the list in its new order, on the trial that was open before; the first time on the one being played, else on the
    /// list's first.
    /// </summary>
    public void Open()
    {
        Fill();
        Choose(Chosen ?? playing ?? entries[0].Id);
    }

    /// <summary>Opens <paramref name="trialId"/> in the editor and marks its row, without giving it the keyboard; an id the list does not have opens the first.</summary>
    public void Choose(string trialId)
    {
        if (entries.Count == 0) Fill();
        var index = Math.Max(0, entries.FindIndex(entry => Same(entry.Id, trialId)));
        Rows.Mark(index);
        if (Rows.SelectedIndex != index) Rows.SelectedIndex = index;
        else Show(entries[index], false);
        Rows.ScrollIntoView(Rows.Items[index]);
    }

    /// <summary>
    /// What a key does in the list: Enter goes to the open trial's text, a move key opens the trial it moves to. False for any other key.
    /// </summary>
    public bool HandleKey(Key key)
    {
        if (key == Key.Enter)
        {
            Editor.TakeKeyboard();
            return true;
        }
        if (!Rows.HandleKey(key)) return false;
        Rows.SelectedIndex = Rows.CurrentIndex;
        return true;
    }

    /// <summary>Re-texts the page in the active language; the open note stays.</summary>
    public void ApplyLanguage()
    {
        Title.Text = WindowText.TabNotebook;
        LiveText.Text = WindowText.LivePill;
        AutomationProperties.SetName(Rows, WindowText.TabNotebook);
        Editor.ApplyLanguage();
        if (entries.Count == 0) return;
        entries.Clear();
        Fill();
        ShowNames();
    }

    static bool Same(string? one, string? other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

    // The list in the notes' order of now. The same order again keeps the rows and where they are scrolled to.
    void Fill()
    {
        var order = notes is null ? TrialCatalog.Ids : NoteOrder.Of(TrialCatalog.Ids, notes, playing);
        if (order.SequenceEqual(entries.Select(entry => entry.Id), StringComparer.OrdinalIgnoreCase))
        {
            foreach (var entry in entries) Refresh(entry);
            return;
        }
        entries.Clear();
        entries.AddRange(order.Select(EntryOf));
        noted = entries.TakeWhile(entry => entry.Line is not null).Count();
        listing = true;
        Rows.Items.Clear();
        foreach (var entry in entries) Rows.Items.Add(entry);
        Rows.SelectedIndex = entries.FindIndex(entry => Same(entry.Id, Chosen));
        listing = false;
    }

    Entry EntryOf(string id) => new() { Id = id, Name = TrialCatalog.TrialName(id), Line = LineOf(id), Live = Same(id, playing) };

    // A trial without a row gets one where a new list would have it (NoteOrder). The other rows keep their places, and what the player sees of
    // them stays: a row put in above the view moves the view along, one put in above the open row does not push that row out of it.
    void Insert(string id)
    {
        var scroll = Rows.Template.FindName("RowScroll", Rows) as ScrollViewer;
        var (offset, view) = (scroll?.VerticalOffset ?? 0, scroll?.ViewportHeight ?? 0);
        var open = entries.FindIndex(entry => Same(entry.Id, Chosen));
        var seen = open >= 0 && open * RowHeight >= offset - 1 && (open + 1) * RowHeight <= offset + view + 1;
        var entry = EntryOf(id);
        listing = true;
        entries.Insert(noted, entry);
        Rows.Items.Insert(noted, entry);
        listing = false;
        if (scroll is null) return;
        Rows.UpdateLayout();
        if (noted * RowHeight < offset) scroll.ScrollToVerticalOffset(offset + RowHeight);
        else if (seen) Rows.ScrollIntoView(Rows.SelectedItem);
        Rows.UpdateLayout();
    }

    string? LineOf(string id) => notes?.Text(id) is { Length: > 0 } text ? NoteText.FirstLine(text) : null;

    // A row whose note or live sign changed is built again in its place; one out of view is built when it comes into view.
    void Refresh(Entry entry)
    {
        var (line, live) = (LineOf(entry.Id), Same(entry.Id, playing));
        if (entry.Line == line && entry.Live == live) return;
        (entry.Line, entry.Live) = (line, live);
        if (Rows.ContainerAt(entries.IndexOf(entry)) is not { } container) return;
        container.Content = Row(entry);
        AutomationProperties.SetName(container, entry.ToString());
    }

    void OnNoteChanged(string trialId)
    {
        if (entries.Find(entry => Same(entry.Id, trialId)) is { } entry) Refresh(entry);
    }

    void OnChosen(object sender, SelectionChangedEventArgs e)
    {
        if (listing || Rows.SelectedItem is not Entry entry) return;
        Show(entry, Chosen is not null && !Same(Chosen, entry.Id) && IsVisible);
    }

    // The keyboard in a row opens its trial: Tab into the list, a letter typed in it.
    void OnRowFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!listing && Rows.CurrentIndex is >= 0 and var index) Rows.SelectedIndex = index;
    }

    void OnRowsKey(object sender, KeyEventArgs e)
    {
        // An Enter still held from elsewhere opens nothing.
        if (Keyboard.Modifiers == ModifierKeys.None && ((e.Key == Key.Enter && e.IsRepeat) || HandleKey(e.Key))) e.Handled = true;
    }

    // The trial into the editor; the note open before is saved by the field (NotePanel.Show). A trial the player picks rises a little.
    void Show(Entry entry, bool picked)
    {
        Editor.Show(entry.Id);
        if (Same(Chosen, entry.Id)) return;
        Chosen = entry.Id;
        ShowNames();
        ShowLive();
        var photo = ArtNames.Photo(entry.Id) is { } name ? Art.Passing(name) : null;
        Photo.Background = photo is null ? (Brush)FindResource("SceneBack") : PhotoBrush(photo);
        if (!picked || !Motion.Animates) return;
        if (Names.RenderTransform is not TranslateTransform { IsFrozen: false } rise) Names.RenderTransform = rise = new TranslateTransform();
        rise.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(NamesRise, 0, NamesIn) { EasingFunction = Motion.OutCurve });
    }

    void ShowNames()
    {
        if (Chosen is not { } id) return;
        var ink = InkScale.Active;
        TrialName.Text = TrialCatalog.TrialName(id);
        TrialName.ToolTip = TrialName.Text;
        AutomationProperties.SetName(Editor.Field, WindowText.YourNote + ", " + TrialName.Text);
        var map = MapNames.For(id);
        MapName.Visibility = map is null ? Visibility.Collapsed : Visibility.Visible;
        if (map is not null) SpacedText.Fill(MapName, map.ToUpperInvariant(), 11.5, ink.At(0xA6), "UiFont", FontWeights.Medium, 1.2);
    }

    void ShowLive() => LivePill.Visibility = Chosen is not null && Same(Chosen, playing) ? Visibility.Visible : Visibility.Collapsed;

    // The photo without the black bars at its sides, as Canlı durum crops it.
    static Brush PhotoBrush(ImageSource image)
    {
        var brush = new ImageBrush(image) { Viewbox = new Rect(0.08, 0, 0.84, 1), Stretch = Stretch.UniformToFill };
        brush.Freeze();
        return brush;
    }

    // A trial's row: its photo, its name with the live sign while it is played, and the first line of its note.
    static UIElement Row(Entry entry)
    {
        var ink = InkScale.Active;
        var row = new Grid { Margin = new Thickness(15, 0, 14, 0) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.RowDefinitions.Add(new RowDefinition());
        row.RowDefinitions.Add(new RowDefinition());

        var image = ArtNames.Photo(entry.Id) is { } name ? Art.Image(name, ArtWidths.ListPhoto) : null;
        var photo = new Border
        {
            Width = 66,
            Height = 42,
            CornerRadius = new CornerRadius(PageGlyphs.DrawsArt ? 4 : 6),
            Background = image is null ? (Brush)Application.Current.FindResource("SceneBack") : PhotoBrush(image),
            VerticalAlignment = VerticalAlignment.Center,
            Child = image is null ? Sign(RailGlyphs.Live, 18, ink.At(0x80)) : null,
        };
        Grid.SetRowSpan(photo, 2);
        row.Children.Add(photo);

        var title = new TextBlock
        {
            Text = entry.Name,
            ToolTip = entry.Name,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = ink.At(0xF2),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(12, 0, 0, 1),
        };
        title.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        Grid.SetColumn(title, 1);
        row.Children.Add(title);

        // The note flows by its own first letter in a row that does not turn, so it always starts beside the photo.
        var line = new TextBlock
        {
            Text = entry.Line ?? WindowText.NoNote,
            FontSize = 12.5,
            Foreground = ink.At(entry.Line is null ? (byte)0x80 : (byte)0xA6),
            TextTrimming = TextTrimming.CharacterEllipsis,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(12, 2, 0, 0),
        };
        line.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        if (entry.Line is not null && NoteText.RightToLeft(entry.Line) is { } rightToLeft)
            line.FlowDirection = rightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        else line.SetResourceReference(FlowDirectionProperty, ShellView.TextFlowKey);
        Grid.SetColumn(line, 1);
        Grid.SetColumnSpan(line, 2);
        Grid.SetRow(line, 1);
        row.Children.Add(line);

        if (!entry.Live) return row;
        var sign = Sign(LiveGlyphs.BroadcastArcs, 14, ink.At(0xF2), LiveGlyphs.BroadcastDot);
        sign.ToolTip = WindowText.LivePill;
        sign.VerticalAlignment = VerticalAlignment.Bottom;
        sign.Margin = new Thickness(8, 0, 0, 3);
        Grid.SetColumn(sign, 2);
        row.Children.Add(sign);
        return row;
    }

    // A line figure of the 24 x 24 grid at <size>, with a filled part where it has one.
    static FrameworkElement Sign(Geometry line, double size, Brush ink, Geometry? filled = null)
    {
        var canvas = new Canvas { Width = 24, Height = 24, Background = Brushes.Transparent };
        if (filled is not null) canvas.Children.Add(new Path { Data = filled, Fill = ink });
        canvas.Children.Add(new Path
        {
            Data = line,
            Stroke = ink,
            StrokeThickness = 2.4,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
        });
        return new Viewbox { Width = size, Height = size, Child = canvas };
    }
}
