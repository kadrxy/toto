using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The Veriler page: the person's own saved codes (newest first, with delete), the import row (importing is done by
/// Kadrxy: its button opens the server's contact address) and delete all, and one line with the community count. The list is one Tab stop driven by the keys (RowList); the Delete key
/// deletes the focused row as its delete icon does, and after a delete the keyboard focus stays in the list.</summary>
public partial class DataPage : UserControl
{
    internal AnswerStore? Store { get; private set; }
    // The drafts are never listed here; Tümünü sil removes them too.
    internal DraftStore? Drafts { get; private set; }
    internal string? BrokenName { get; private set; }
    internal Window? Owner { get; private set; }

    // The table the list was last built from; AnswerTable is immutable, so the same reference means the same rows.
    AnswerTable? _built;
    // The rows the list was last built with, in list order.
    List<ListRow> _rows = new();
    bool _locked;
    // The rows' delete icon, made once for all of them (null when the art is missing).
    readonly ImageSource? _rowIcon;

    /// <summary>Answers a confirm question in place of the message box (the render harness); null asks the person.</summary>
    public Func<string, bool>? Confirmer { get; set; }

    // One list row: the entry, and whether it is the first (no line above it). Its text names the row's item for
    // screen readers (the list's items are these records): the trial and the seed.
    sealed record ListRow(AnswerEntry Entry, bool First)
    {
        public override string ToString() => TrialCatalog.TrialName(Entry.Trial) + " " + (Entry.IsSeedless ? WindowText.NoSeed : Entry.Seed);
    }

    public DataPage()
    {
        InitializeComponent();
        Rows.Build = item => item is ListRow row ? BuildRow(row.Entry, row.First) : new Border();
        // A row is the same row across rebuilds while its trial, seed (and, for a seedless code, canonical code) are listed (the First flag and the spelling may change).
        Rows.KeyOf = item => item is ListRow row ? (row.Entry.Trial, row.Entry.Seed, row.Entry.IsSeedless ? PuzzleCatalog.Canonical(row.Entry.Trial, row.Entry.Code) : "") : item;
        Rows.DeleteRequested += item => { if (item is ListRow row) DeleteOne(row.Entry); };
        ImportIcon.Source = PageGlyphs.Icon(ArtNames.Copy, PageGlyphs.Import);
        DeleteIcon.Source = PageGlyphs.Icon(ArtNames.TagDelete, PageGlyphs.Trash);
        _rowIcon = PageGlyphs.Icon(ArtNames.TagDelete, PageGlyphs.Trash);
        DeleteBox.Background = InkScale.Active.Red(0x14);
        DeleteBox.BorderBrush = InkScale.Active.Red(InkScale.Active.Rim(0x14, 0x33));
        ApplyLanguage();
        // The list takes the height the rest of the page leaves, so the action card always stays in view.
        foreach (var part in new FrameworkElement[] { this, BrokenText, ActsHost, FootHost }) part.SizeChanged += (_, _) => UpdateListMax();
        // Saves made on the Canlı durum tab show up as soon as this page becomes visible.
        IsVisibleChanged += (_, e) => { if ((bool)e.NewValue) { ShowResult("", false); Refresh(); } };
    }

    /// <summary>Re-texts the page in the active language and rebuilds the rows (dates and names follow the language).</summary>
    public void ApplyLanguage()
    {
        ColTrial.Text = WindowText.ColTrial;
        ColSeed.Text = WindowText.ColSeed;
        ColCode.Text = WindowText.ColCode;
        ColDate.Text = WindowText.ColDate;
        EmptyText.Text = WindowText.Empty;
        ImportTitle.Text = WindowText.Import;
        ImportNote.Text = WindowText.ImportContact;
        ContactButton.Content = WindowText.ContactOwner;
        DeleteTitle.Text = WindowText.DeleteAll;
        DeleteNote.Text = WindowText.DeleteAllNote;
        DeleteAllButton.Content = WindowText.DeleteAll;
        if (Store != null) ShowNotice();
        ShowResult("", false);
        ShowCommunity();
        _built = null;
        Refresh();
    }

    /// <summary>
    /// Hands the page the saved-codes store, the name of a broken data file (if any), whether saving is locked
    /// (the file could not be read; that message wins over the broken-file one), the owning window and the drafts
    /// (never listed; <c>Tümünü sil</c> clears them too).
    /// </summary>
    public void Bind(AnswerStore store, string? brokenName, bool locked, Window owner, DraftStore? drafts = null)
    {
        if (Store != null) Store.Changed -= OnStoreChanged;
        Store = store;
        Drafts = drafts;
        BrokenName = brokenName;
        Owner = owner;
        _locked = locked;
        store.Changed += OnStoreChanged;
        ShowNotice();
        ShowCommunity();
        Refresh();
    }

    /// <summary>Stops following the store's changes (the shell is being replaced); the store stays bound for anything still reading it.</summary>
    internal void Release()
    {
        if (Store != null) Store.Changed -= OnStoreChanged;
    }

    // New community codes (a sync, a sign-out) change the count and may drop own codes equal to them: a shown page follows at once.
    void OnStoreChanged()
    {
        ShowCommunity();
        if (IsVisible) Refresh();
    }

    // The one quiet line with the community count; hidden while there are none (--preview, before the first sync, signed out).
    void ShowCommunity()
    {
        var count = Store?.Community.Count ?? 0;
        CommunityText.Text = count > 0 ? WindowText.CommunityCount(count) : "";
        CommunityText.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // Header 48 (22 above + 26), then the list, then the action card (18 above), then the result line (12 above).
    void UpdateListMax()
    {
        var notice = BrokenText.Visibility == Visibility.Visible ? BrokenText.ActualHeight + BrokenText.Margin.Top : 0;
        var rest = notice + 48 + ActsHost.Margin.Top + ActsHost.ActualHeight + FootHost.Margin.Top + FootHost.ActualHeight;
        var max = Math.Max(80, ActualHeight - rest);
        if (ActualHeight > 0 && Math.Abs(ListHost.MaxHeight - max) > 0.5) ListHost.MaxHeight = max;
    }

    void ShowNotice()
    {
        var notice = _locked ? WindowText.DataLocked : BrokenName is null ? "" : WindowText.BrokenFile(BrokenName);
        BrokenText.Text = notice;
        BrokenText.Visibility = notice.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>
    /// Lists the own codes (never the community ones), newest first. The rows are built as they scroll into view, and
    /// the scroll position stays when the list changes (a delete keeps the place).
    /// </summary>
    internal void Refresh()
    {
        var table = Store?.Own;
        if (table != null && ReferenceEquals(table, _built)) return;
        _built = table;
        var entries = table?.Entries ?? Array.Empty<AnswerEntry>();
        EmptyText.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        DeleteAllButton.IsEnabled = entries.Count > 0;
        var rows = new List<ListRow>(entries.Count);
        for (var i = 0; i < entries.Count; i++) rows.Add(new ListRow(entries[i], i == 0));
        Rows.ApplyTemplate();
        var scroll = Rows.Template.FindName("RowScroll", Rows) as ScrollViewer;
        var offset = scroll?.VerticalOffset ?? 0;
        // A rebuild drops the containers: a row that had keyboard focus gets it back once the new ones exist.
        var focused = Rows.IsKeyboardFocusWithin;
        _rows = rows;
        Rows.ItemsSource = rows;
        if (offset > 0) scroll?.ScrollToVerticalOffset(offset);
        if (focused) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Rows.Place(Rows.CurrentIndex));
    }

    UIElement BuildRow(AnswerEntry entry, bool first)
    {
        var grid = new Grid { Margin = new Thickness(14, 0, 14, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });

        var trialName = TrialCatalog.TrialName(entry.Trial);
        // Cells keep their places in every language. The trial name, the seed, the code and the date are data and read
        // left to right; the date sits at the left of its column.
        Add(grid, 0, new TextBlock
        {
            Style = (Style)FindResource("BodyText"),
            FlowDirection = FlowDirection.LeftToRight,
            Text = trialName,
            FontSize = 14.5,
            FontWeight = FontWeights.Medium,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        if (entry.IsSeedless)
        {
            // No seed: the dim words, language text that flows as the language does (BodyText's TextFlow).
            Add(grid, 1, new TextBlock { Style = (Style)FindResource("DimText"), FontSize = 14, Text = WindowText.NoSeed, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Left });
        }
        else
        {
            var seed = new TextBlock { Style = (Style)FindResource("MonoText"), FontSize = 15, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
            seed.Inlines.Add(new Run(entry.Seed));
            if (SeedNumber.Short(entry.Seed) is not null)
                seed.Inlines.Add(new Run(" " + SeedNumber.Label(entry.Seed)) { Foreground = (Brush)FindResource("Dim"), FontWeight = FontWeights.Normal });
            Add(grid, 1, seed);
        }
        var summary = CodeSummary.For(entry.Trial, entry.Code);
        if (summary.Symbols is { } symbols)
        {
            var icons = SymbolStrip.Build(symbols, 20, 6, false);
            icons.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetColumn(icons, 2);
            grid.Children.Add(icons);
        }
        else
            Add(grid, 2, new TextBlock { Style = (Style)FindResource("MonoText"), FontSize = 15, FontWeight = FontWeights.Bold, Text = summary.Text, TextTrimming = TextTrimming.CharacterEllipsis });
        Add(grid, 3, new TextBlock
        {
            Style = (Style)FindResource("MutedText"),
            FlowDirection = FlowDirection.LeftToRight,
            FontSize = 13.5,
            HorizontalAlignment = HorizontalAlignment.Left,
            Text = WindowText.EntryDate(entry.SavedAt),
        });

        var delete = new Button
        {
            Style = (Style)FindResource("RowIconButton"),
            Content = _rowIcon is null
                ? new TextBlock { Style = (Style)FindResource("DimText"), Text = WindowText.DeleteOne }
                : new Image { Source = _rowIcon, Width = 22, Height = 22, Stretch = Stretch.Uniform },
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = WindowText.DeleteOne,
        };
        AutomationProperties.SetName(delete, WindowText.DeleteOne);
        delete.Click += (_, _) => DeleteOne(entry);
        Add(grid, 4, delete);

        return new Border
        {
            Child = grid,
            Height = 46,
            BorderBrush = (Brush)FindResource("CardLine"),
            BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0),
        };
    }

    static void Add(Grid grid, int column, UIElement child)
    {
        if (child is TextBlock fe) fe.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(child, column);
        grid.Children.Add(child);
    }

    bool Confirm(string text) =>
        Confirmer is { } answer ? answer(text)
        : Owner != null && MessageBox.Show(Owner, text, WindowText.WindowTitle, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No,
            UiLanguage.BoxOptions) == MessageBoxResult.Yes;

    /// <summary>Shows a failed save on the result line (also how the render harness proves a long result stays in view).</summary>
    internal void ShowSaveFailed(string reason) => ShowResult(WindowText.SaveFailed(reason), true);

    void ShowResult(string text, bool error)
    {
        ResultText.Text = text;
        ResultText.Foreground = (Brush)FindResource(error ? "Red" : "Muted");
    }

    // The delete icon of a row and the Delete key on a focused row: the same question, the same delete. Afterwards the
    // keyboard focus goes to the row now at the deleted row's place (FocusAfterRemove).
    void DeleteOne(AnswerEntry entry)
    {
        if (Store == null) return;
        ShowResult("", false);
        // A seedless row has no seed to name, so the question names its code (several seedless codes of one trial differ by it).
        var seedLabel = entry.IsSeedless ? WindowText.NoSeed + " · " + (CodeSummary.For(entry.Trial, entry.Code).Text ?? entry.Code) : SeedNumber.Label(entry.Seed);
        if (!Confirm(WindowText.ConfirmDelete(TrialCatalog.TrialName(entry.Trial), seedLabel))) return;
        var index = _rows.FindIndex(row => row.Entry == entry);
        // The row may be stale (the table changed while the dialog was open): never delete what was not confirmed.
        if (Store.Own.Find(entry) != entry) { Refresh(); FocusAfterRemove(index); return; }
        var error = Store.Remove(entry);
        if (error != null) ShowResult(WindowText.SaveFailed(error), true);
        Refresh();
        FocusAfterRemove(index);
    }

    // Once the rebuilt list has its containers: the row now at <removed> (the new last row when the last one went), or with
    // no row left the contact button (delete-all is disabled on an empty list).
    void FocusAfterRemove(int removed) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (ListFocus.AfterRemove(removed, Rows.Items.Count) is int index) Rows.Place(index);
            else ContactButton.Focus();
        });

    void OnDeleteAll(object sender, RoutedEventArgs e)
    {
        if (Store == null) return;
        ShowResult("", false);
        if (!Confirm(WindowText.ConfirmDeleteAll)) return;
        Drafts?.Clear();
        var error = Store.Clear();
        if (error != null) ShowResult(WindowText.SaveFailed(error), true);
        Refresh();
        // Its button is disabled on the empty list, so the focus moves on (a failed clear keeps the rows and the focus).
        if (Rows.Items.Count == 0) FocusAfterRemove(0);
    }

    // The server's contact address (it redirects to Kadrxy's Discord profile) in the browser; LinkOpener opens only the
    // server's host. No server, or a browser that would not start, shows the failure on the result line.
    void OnContact(object sender, RoutedEventArgs e)
    {
        ShowResult("", false);
        if (ServerConfig.Contact(DataFolder.LoadServer()) is not { } url || !LinkOpener.Open(url))
            ShowResult(WindowText.ContactFailed, true);
    }
}
