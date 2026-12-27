using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The note field: the player's own text for one trial (<see cref="Show"/>), kept in the <see cref="NoteBook"/>, under a heading row that
/// also says that the note is saved, why it could not be, and near the limit how many characters it has. The Canlı durum tab has one, the
/// Not defteri page another; both follow the same notes. The text is saved half a second after the last key (<see cref="NoteDraft"/>), and
/// at once when another trial shows or <see cref="Save"/> is called. While the field has the keyboard it keeps every key; Esc and another
/// trial give the keyboard back (<see cref="GiveBack"/>). A line end in it is one character, as in the saved note. The text flows by its own
/// first letter, whatever the language.
/// </summary>
public partial class NotePanel : UserControl
{
    /// <summary>What the panel is drawn with in one place: the inks, the field's plate and edges, the heading and the writing font.</summary>
    sealed record Wardrobe(Brush Text, Brush State, Brush Hint, Brush Red, Brush Back, Brush Edge, Brush FocusEdge, double Radius, string Font, double Size,
        Action<StackPanel, string> Heading, double HeadHeight)
    {
        /// <summary>How far the field reaches out of the panel (below zero), and how far its text stays inside it beyond the usual.</summary>
        public Thickness Outset { get; init; }

        public Thickness Inset { get; init; }

        /// <summary>The sides of the field that have an edge.</summary>
        public Thickness Edges { get; init; } = new(1);

        /// <summary>
        /// What lies under the count and the line of a failed save, and the count's ink on it, where the panel stands on a photo's light: no
        /// red is legible on every colour. Null: they lie on the place itself.
        /// </summary>
        public (Brush Back, Brush Ink)? Plate { get; init; }
    }

    // A breath of ink over the paper, and the paper's own edges.
    static readonly Brush PaperWash = SpacedText.Hex("#0D1B1B1B");
    static readonly Brush PaperEdge = SpacedText.Hex("#731B1B1B");
    static readonly Brush DarkBack = SpacedText.Hex("#73101116");
    static readonly Brush DarkEdge = SpacedText.Hex("#3DFFFFFF");
    static readonly Brush DarkFocus = SpacedText.Hex("#8CFFFFFF");
    static readonly Brush DarkHint = SpacedText.Hex("#80FFFFFF");
    // The Modern field's plate and edges (the theme's FieldBox).
    static readonly Brush GlassEdge = SpacedText.Hex("#5B656565");
    static readonly Brush GlassFocus = SpacedText.Hex("#A0CCCCCC");
    // On the glass looks the red is a lighter one, on a plate.
    static readonly Brush GlassRed = SpacedText.Hex("#FF9EA1");
    static readonly (Brush, Brush) GlassPlate = (SpacedText.Hex("#80000000"), GlassInk.Ink);
    static readonly Duration StateIn = new(TimeSpan.FromMilliseconds(200));

    // Over the first line and under the last one, inside the field's padding.
    const double Headroom = 7;

    readonly DispatcherTimer pause = new() { Interval = NoteDraft.Pause };
    NoteBook? notes;
    NoteDraft? draft;
    Wardrobe look;
    bool filling;     // the text changes by code
    bool savedShown;  // the row says Kaydedildi
    bool opening;     // the Enter that opened the text may still be held down
    bool passOn;      // another trial opened while the player was in another window: the keyboard the window gives back is not for its note

    public NotePanel()
    {
        InitializeComponent();
        // Letters of a script the writing font lacks come from a taller one: the text's view keeps a little room of its own over the first
        // line, or their marks would be cut there (the field cuts at its view's edge).
        Box.ApplyTemplate();
        if (Box.Template.FindName("PART_ContentHost", Box) is ScrollViewer { Content: FrameworkElement view }) view.Margin = new Thickness(2, Headroom, 2, Headroom);
        Box.MaxLength = NoteBook.MaxLength;
        DataObject.AddPastingHandler(Box, OnPasting);
        pause.Tick += (_, _) => OnPause();
        // An input method writes its letters into the field before they are the text's.
        TextCompositionManager.AddPreviewTextInputStartHandler(Box, OnComposing);
        TextCompositionManager.AddPreviewTextInputUpdateHandler(Box, OnComposing);
        look = Page();
        Wear(look);
        ApplyLanguage();
        ShowFlow();
    }

    /// <summary>The text field (the page puts the keyboard into it, a check types into it).</summary>
    public TextBox Field => Box;

    /// <summary>The trial whose note is in the field, or null before the first.</summary>
    public string? Trial => draft?.Trial;

    /// <summary>Takes the keyboard after Esc and when another trial shows; the window takes it when this is not set.</summary>
    public Action? GiveBack { get; set; }

    /// <summary>The notes the field reads and writes; one written elsewhere shows here too, unless the player is typing.</summary>
    public void Bind(NoteBook book)
    {
        if (notes is not null) notes.Changed -= OnNoteChanged;
        var trial = Trial;
        notes = book;
        draft = new NoteDraft(book);
        book.Changed += OnNoteChanged;
        Fill(trial is null ? "" : draft.Open(trial));
    }

    /// <summary>
    /// Shows the note of <paramref name="trialId"/>; the one on show is saved first, and the keyboard is given back when the field has it: what
    /// the player goes on typing was meant for the note before. The same trial again changes nothing.
    /// </summary>
    public void Show(string trialId)
    {
        if (draft is null || string.Equals(draft.Trial, trialId, StringComparison.OrdinalIgnoreCase)) return;
        // First of all: letters an input method still holds become the text of the note before.
        if (Box.IsKeyboardFocusWithin) LetGo();
        else passOn = Box.IsFocused;
        pause.Stop();
        Fill(draft.Open(trialId));
    }

    /// <summary>Gives the text the keyboard, at the end of the note, for an Enter pressed elsewhere: while it is held down it writes no lines.</summary>
    public void TakeKeyboard()
    {
        opening = true;
        Box.Focus();
        Box.CaretIndex = Box.Text.Length;
        Box.ScrollToEnd();
    }

    /// <summary>Saves the note now; nothing when it is saved already.</summary>
    public void Save()
    {
        pause.Stop();
        draft?.Save();
        ShowState();
    }

    /// <summary>Saves the note and stops following the notes (the shell is being replaced).</summary>
    public void Release()
    {
        Save();
        if (notes is not null) notes.Changed -= OnNoteChanged;
        notes = null;
        draft = null;
    }

    /// <summary>Puts the panel into <paramref name="layout"/>'s place for it, in that design's look, with what is typed in it.</summary>
    internal void PlaceIn(ILiveLayout layout)
    {
        PartLook.Detach(this);
        Wear(Live(layout.Look));
        layout.NoteHost.Child = this;
    }

    /// <summary>Draws the panel as a part of a page, in the theme the shell was built in.</summary>
    public void UsePageLook() => Wear(Page());

    /// <summary>Re-texts the panel in the active language; the note is saved and stays.</summary>
    public void ApplyLanguage()
    {
        Save();
        look.Heading(Heading, WindowText.YourNote);
        Hint.Text = WindowText.NoteHint;
        AutomationProperties.SetName(Box, WindowText.YourNote);
        AutomationProperties.SetHelpText(Box, WindowText.NoteHint);
        ShowState();
        ShowCount();
    }

    // The heading of each look is one its place already has: the paper file's title, the dark designs' labels, the glass cards' captions.
    static Wardrobe Live(LiveLook look) => look switch
    {
        LiveLook.Paper => new(PaperInk.Ink, PaperInk.Soft, PaperInk.Soft, PaperInk.Red, PaperWash, PaperEdge, PaperInk.Ink, 3, "MonoFont", 17,
            (host, text) => SpacedText.Fill(host, text.ToUpper(Strings.Current.Culture), 16, PaperInk.Ink, "TitleFont", FontWeights.Normal, 4), 32),
        LiveLook.Glass => new(GlassInk.Ink, GlassInk.Faint, GlassInk.Faint, GlassRed, GlassInk.Inset, GlassEdge, GlassFocus, 10, "UiFont", 15,
            Caption(GlassInk.Faint), 28) { Plate = GlassPlate },
        _ => new(Brushes.White, GlassInk.Soft, DarkHint, GlassInk.Red, Plate() ?? DarkBack, Brushes.Transparent, GlassInk.Accent, 0, "UiFont", 16,
            (host, text) => SpacedText.Fill(host, text.ToUpper(Strings.Current.Culture), 17, Brushes.White, "TitleFont", FontWeights.Normal, 4), 36)
        {
            // The torn plate the trial's own values lie on; with the keyboard in it the rail's red mark stands at its side.
            Outset = new Thickness(-3, 0, 0, 0), Inset = new Thickness(14, 12, 14, 12), Edges = new Thickness(3, 0, 0, 0),
        },
    };

    // The torn plate without the clear margin its art has around it, so that the field is as large as what is seen of it.
    static Brush? Plate()
    {
        if (Art.Image(ArtNames.ListBackgroundDouble, ArtWidths.Plate) is not { } image) return null;
        var brush = new ImageBrush(image) { Stretch = Stretch.Fill, Viewbox = new Rect(0.018, 0.016, 0.976, 0.962) };
        brush.Freeze();
        return brush;
    }

    static Wardrobe Page()
    {
        var ink = InkScale.Active;
        return PageGlyphs.DrawsArt
            ? new(ink.At(0xF2), ink.At(0xA6), ink.At(0x80), ink.Red(), SpacedText.Hex("#1C1D23"), DarkEdge, DarkFocus, 6, "UiFont", 15, Caption(ink.At(0xA6)), 28)
            : new(ink.At(0xF2), ink.At(0x80), ink.At(0x80), GlassRed, GlassInk.Inset, GlassEdge, GlassFocus, 10, "UiFont", 15, Caption(ink.At(0x80)), 28) { Plate = GlassPlate };
    }

    static Action<StackPanel, string> Caption(Brush ink) =>
        (host, text) => SpacedText.Fill(host, text.ToUpper(Strings.Current.Culture), 11, ink, "UiFont", FontWeights.Medium, 1.54);

    void Wear(Wardrobe next)
    {
        look = next;
        Head.Height = next.HeadHeight;
        next.Heading(Heading, WindowText.YourNote);
        Box.Foreground = Box.CaretBrush = Box.SelectionBrush = next.Text;
        Box.FontSize = Hint.FontSize = next.Size;
        Box.SetResourceReference(FontFamilyProperty, next.Font);
        Hint.SetResourceReference(TextBlock.FontFamilyProperty, next.Font);
        Hint.Foreground = next.Hint;
        TextBlock.SetLineHeight(Box, next.Size * 1.5);
        Hint.LineHeight = next.Size * 1.5;
        Frame.Background = next.Back;
        Frame.Margin = next.Outset;
        Frame.Padding = next.Inset;
        Frame.BorderThickness = next.Edges;
        Frame.CornerRadius = new CornerRadius(next.Radius);
        Box.Resources[typeof(ScrollBar)] = Resources[next.Text == PaperInk.Ink ? "PaperScrollBar" : typeof(ScrollBar)];
        ShowEdge();
        ShowState();
        ShowCount();
    }

    // The saved note into the field. The undo list goes with the old text, so Ctrl+Z never brings back another trial's note.
    void Fill(string text)
    {
        filling = true;
        Box.IsUndoEnabled = false;
        Box.Text = text;
        Box.IsUndoEnabled = true;
        // The keyboard comes to the note's end, by Tab as by Enter; the page shows its start.
        Box.CaretIndex = text.Length;
        filling = false;
        Box.ScrollToHome();
        ShowText();
        ShowState();
    }

    // What the text itself decides: the hint, the way it flows and the count.
    void ShowText()
    {
        Hint.Visibility = Box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowFlow();
        ShowCount();
    }

    // The note flows by its own first letter; one without a letter as the language does.
    void ShowFlow()
    {
        if (NoteText.RightToLeft(Box.Text) is { } rightToLeft) Box.FlowDirection = rightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        else Box.SetResourceReference(FlowDirectionProperty, ShellView.TextFlowKey);
    }

    void ShowCount()
    {
        var length = Box.Text.Length;
        CountPlate.Visibility = NoteText.ShowsCount(length) ? Visibility.Visible : Visibility.Collapsed;
        if (!NoteText.ShowsCount(length)) return;
        Count.Text = WindowText.NoteCount(length);
        Count.Foreground = length >= NoteBook.MaxLength ? look.Red : look.Plate?.Ink ?? look.State;
        OnPlate(CountPlate, true);
    }

    // Why the last save failed (it is every note's: they are one file), or Kaydedildi until the next key, or what the start found of the file.
    void ShowState()
    {
        var problem = draft?.Problem;
        var saved = problem is null && draft?.Saved == true;
        var trouble = problem is not null ? WindowText.SaveFailed(problem) : saved ? null : notes?.Notice;
        var news = trouble is not null && trouble != State.Text;
        State.Text = trouble ?? (saved ? WindowText.NoteSaved : "");
        State.ToolTip = trouble;
        State.Foreground = trouble is null ? look.State : look.Red;
        OnPlate(StatePlate, trouble is not null);
        AutomationProperties.SetLiveSetting(State, trouble is null ? AutomationLiveSetting.Off : AutomationLiveSetting.Assertive);
        // WPF tells a screen reader of the live region only when it is asked to.
        if (news && IsVisible && AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
            UIElementAutomationPeer.CreatePeerForElement(State)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        if (saved && !savedShown && Motion.Animates && IsVisible) State.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, StateIn));
        else if (!saved) State.BeginAnimation(OpacityProperty, null);
        savedShown = saved;
    }

    void OnPlate(Border under, bool on)
    {
        under.Background = on ? look.Plate?.Back : null;
        under.Padding = on && look.Plate is not null ? new Thickness(8, 2, 8, 2) : default;
    }

    /// <summary>Draws the field's edge as with or without the keyboard in it (the render harness, whose field never has it).</summary>
    public void ShowFocus(bool on) => Frame.BorderBrush = on ? look.FocusEdge : look.Edge;

    void ShowEdge() => ShowFocus(Box.IsKeyboardFocusWithin);

    void OnNoteChanged(string trialId)
    {
        if (draft is null || notes is null) return;
        if (!draft.Typed && string.Equals(draft.Trial, trialId, StringComparison.OrdinalIgnoreCase) && NoteBook.Clean(Box.Text) != notes.Text(trialId))
            Fill(draft.Read());
        else ShowState();
    }

    void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (filling) return;
        ShowText();
        if (draft is null) return;
        draft.Type(Box.Text);
        pause.Stop();
        pause.Interval = NoteDraft.Pause;
        pause.Start();
        ShowState();
    }

    void OnPause()
    {
        pause.Stop();
        if (draft is null) return;
        draft.Tick();
        ShowState();
        // The timer came a moment early: the rest of the pause.
        if (draft.Left is not { } left) return;
        pause.Interval = left;
        pause.Start();
    }

    void OnComposing(object sender, TextCompositionEventArgs e) =>
        Hint.Visibility = Box.Text.Length == 0 && string.IsNullOrEmpty(e.TextComposition.CompositionText) ? Visibility.Visible : Visibility.Collapsed;

    // A line end is one character here as in the saved note, so the field takes as much as a note holds.
    void BreakLine()
    {
        if (Box.Text.Length - Box.SelectionLength >= Box.MaxLength) return;
        Box.BeginChange();
        Box.SelectedText = "\n";
        Box.CaretIndex = Box.SelectionStart + 1;
        Box.EndChange();
    }

    static void OnPasting(object sender, DataObjectPastingEventArgs e)
    {
        if (e.SourceDataObject.GetData(DataFormats.UnicodeText) is string text && text.Contains('\r'))
            e.DataObject = new DataObject(DataFormats.UnicodeText, NoteText.LineEnds(text));
    }

    void OnFocusChanged(object sender, DependencyPropertyChangedEventArgs e) => ShowEdge();

    // The window gives the keyboard back to the part that had it before the player went to the game. That comes before the press of the
    // mouse that brought the window back, so a press in the field still gets it.
    void OnKeyboardCame(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!passOn) return;
        passOn = false;
        LetGo();
    }

    void OnLeft(object sender, RoutedEventArgs e) => passOn = false;

    void OnKeyDown(object sender, KeyEventArgs e)
    {
        // The Enter that opened the text writes nothing while it is held down; the box itself would write a line end as two characters.
        if (e.Key == Key.Enter && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift)
        {
            e.Handled = true;
            opening &= e.IsRepeat;
            if (!opening) BreakLine();
            return;
        }
        opening = false;
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        Save();
        LetGo();
    }

    // The keyboard goes back to where the field's place wants it.
    void LetGo()
    {
        if (GiveBack is { } giveBack)
        {
            giveBack();
            return;
        }
        // A window hands the keyboard on to the part of it that had it last: it would be back in the field at once.
        FocusManager.SetFocusedElement(FocusManager.GetFocusScope(Box), null);
        if (Window.GetWindow(this) is { } window) Keyboard.Focus(window);
        else Keyboard.ClearFocus();
    }
}
