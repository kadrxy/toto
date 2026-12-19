using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Design 5's code area: the ŞİFRE plate, then the saved code or the input, the stamp over the plate's right, and under
/// a saved code one row with the source line, the vote row and Düzelt. A saved broadcast code mirrors its entry
/// (spec A): the panel where the entry's panel is, and in the column at its right (the entry's slots, Kaydet and
/// Temizle) the stamp, the source line, the vote row's room and Düzelt.
/// </summary>
public partial class CodeLayout5 : UserControl, ICodeLayout
{
    // Win the Truth's Kaydet and Temizle (and the error line, left of them) on the round switcher's line (truth-entry).
    readonly StackPanel switcherActions = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

    // The saved broadcast code's side column (the entry's slot column): stamp, source line, vote room, Düzelt.
    readonly StackPanel broadcastColumn = new();

    /// <summary>
    /// The room under the source line in the saved broadcast code's column for the vote row (spec B):
    /// <see cref="VoteRoomHeight"/> tall whether the row shows or not, so the column keeps its height.
    /// </summary>
    readonly Border voteRoom = new() { Height = VoteRoomHeight };

    const double VoteRoomHeight = 40;

    // The candidates card's height: fixed (its codes are centred in it), so Temizle under it and, in Broadcast, the panel
    // beside the column never move while the count changes (the keys never move under the pointer).
    const double CandidatesHeight = 200;

    // The own-entry row's grid: the source line, the vote row and Düzelt, never wider than the saved broadcast panel's
    // 1040 px (40 px inside the layout's 1120 on each side, so the badge's chip stays clear of the edge), so a long
    // adder's name ends in an ellipsis (review R4).
    readonly Grid sourceRow = CodeParts.SideBySide(1040);

    public CodeLayout5()
    {
        InitializeComponent();
    }

    public CodeLook Look => CodeLook.Dark;

    public CodeShape Shape => CodeShape.Wide;

    public void Arrange(CodeParts parts, bool known, PuzzleFormat format)
    {
        Place(Column, parts.Header, 0);
        NoCodeHost.Child = null;
        if (PuzzleCatalog.ShowsPanel(format))
        {
            // A trial without a code: the panel replaces the whole code area (header, stamp and buttons are hidden).
            KnownPanel.Visibility = Visibility.Collapsed;
            EntryPanel.Visibility = Visibility.Collapsed;
            Place(Root, parts.Stamp);
            NoCodeHost.Child = parts.NoCode;
            NoCodeHost.Visibility = Visibility.Visible;
            return;
        }
        NoCodeHost.Visibility = Visibility.Collapsed;
        KnownPanel.Visibility = known ? Visibility.Visible : Visibility.Collapsed;
        EntryPanel.Visibility = known ? Visibility.Collapsed : Visibility.Visible;

        CodeParts.Detach(parts.Display);
        CodeParts.Detach(broadcastColumn);
        broadcastColumn.Children.Clear();
        sourceRow.Children.Clear();
        OwnRow.Children.Clear();
        var panel = parts.Display as BroadcastDisplay;
        OwnRow.Visibility = panel is null ? Visibility.Visible : Visibility.Collapsed;
        if (panel is not null) PlaceBroadcastKnown(parts, panel);
        else
        {
            KnownHost.Child = parts.Display;
            // Keyed on what is shown: a Win the Truth code that does not parse is plain text and sits as the others do.
            // The rounds start 10 px under the plate and the own-entry row is 14 px under them (truth-known).
            if (parts.Display is TruthDisplay rounds) rounds.Margin = new Thickness(0, 6, 0, 0);
            OwnRow.Margin = new Thickness(0, parts.Display is TruthDisplay ? 14 : 16, 0, 0);
            // One row: the source line, the vote row (when it shows) and Düzelt.
            OwnRow.Children.Add(sourceRow);
            Place(sourceRow, parts.Source);
            Place(sourceRow, parts.Votes);
            Place(sourceRow, parts.EditButton);
            Grid.SetColumn(parts.Votes, 1);
            Grid.SetColumn(parts.EditButton, 2);
        }

        ActionColumn.Children.Clear();
        switcherActions.Children.Clear();
        // A notepad (no seed in the log) shows Kaydet only once its code is complete: without it Temizle takes its place, with no gap.
        var saveShown = parts.SaveButton.Visibility == Visibility.Visible;
        if (parts.Input is TruthInput)
        {
            // One line with the switcher: the error line grows to the left of the buttons, in the line's free middle.
            Place(switcherActions, parts.ErrorLine);
            Place(switcherActions, parts.SaveButton);
            Place(switcherActions, parts.ClearButton);
            var error = parts.ErrorLine;
            error.Margin = new Thickness(0, 0, 14, 0);
            error.MaxWidth = 250;
            error.TextAlignment = TextAlignment.Right;
            error.VerticalAlignment = VerticalAlignment.Center;
            parts.SaveButton.Width = 150;
            parts.SaveButton.Height = 38;
            parts.ClearButton.Width = 150;
            parts.ClearButton.Height = 38;
            parts.ClearButton.Margin = new Thickness(saveShown ? 10 : 0, 0, 0, 0);
        }
        else
        {
            // The piece candidates card (a seedless notepad) heads the column, above Temizle (mockups 1-3).
            Place(ActionColumn, parts.Candidates);
            parts.Candidates.MinHeight = CandidatesHeight;
            Place(ActionColumn, parts.SaveButton);
            Place(ActionColumn, parts.ClearButton);
            Place(ActionColumn, parts.ErrorLine);
            if (!saveShown) parts.ClearButton.Margin = new Thickness(0, CardShown(parts) ? 10 : 0, 0, 0);
            // Card, Kaydet and Temizle in one column: the buttons are as tall as Düzelt (34) so the column ends inside the page.
            if (saveShown && CardShown(parts))
            {
                parts.SaveButton.Height = 34;
                parts.ClearButton.Height = 34;
            }
        }
        PlaceInput(parts.Input, CardShown(parts));

        // Over the plate's right edge, except on the saved broadcast panel (its column holds it).
        if (panel is null) Place(Root, parts.Stamp);
    }

    // The saved broadcast code as its entry draws it (mockup 5b): the panel at the entry panel's size and place, the
    // column at the slots' place with the stamp on top, the source line under it, the vote row's room and Düzelt at the
    // bottom where Temizle is. Like the entry, the whole row shrinks only when it is wider than the room.
    void PlaceBroadcastKnown(CodeParts parts, BroadcastDisplay panel)
    {
        KnownHost.Child = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxWidth = 1040, Child = panel };

        var stamp = parts.Stamp;
        stamp.Margin = new Thickness(0, -4, 0, 0);
        stamp.HorizontalAlignment = HorizontalAlignment.Center;
        stamp.LayoutTransform = new ScaleTransform(0.8, 0.8);
        Place(broadcastColumn, stamp);

        var line = parts.Source;
        line.Margin = new Thickness(0, 6, 0, 0);
        line.HorizontalAlignment = HorizontalAlignment.Center;
        parts.OwnLine.TextAlignment = TextAlignment.Center;
        parts.OwnLine.TextWrapping = TextWrapping.Wrap;
        // The column is 212 px wide: a long adder's name takes two lines at most, then an ellipsis (review R4).
        CodeParts.CapLines(parts.OwnLine, 2);
        Place(broadcastColumn, line);

        // The vote row in its room (it keeps its height when the row is hidden, so Düzelt never moves).
        var votes = parts.Votes;
        votes.Margin = new Thickness(0);
        votes.HorizontalAlignment = HorizontalAlignment.Center;
        votes.VerticalAlignment = VerticalAlignment.Center;
        voteRoom.Child = votes;
        broadcastColumn.Children.Add(voteRoom);

        // Düzelt is the column's full-width button, as Temizle is in the entry.
        var edit = parts.EditButton;
        edit.Margin = new Thickness(0);
        edit.Height = 42;
        Place(broadcastColumn, edit);

        panel.SetSide(broadcastColumn);
    }

    // Broadcast: the buttons go under the slots inside the panel's own slot column (mockup 5b), and the panel,
    // wider than the room next to the buttons, shrinks to fit. Win the Truth: the buttons go on the round switcher's
    // line (truth-entry). Every other format has them in a column beside the input (murder and Beguile a little lower,
    // as in 5d and beguile-entry).
    // With the candidates card the column starts level with the input (its slots, or the 30 px drop, would push it past
    // the page's bottom).
    void PlaceInput(UIElement? input, bool cardShown)
    {
        CodeParts.Detach(input);
        CodeParts.Detach(ActionColumn);
        CodeParts.Detach(switcherActions);
        if (input is BroadcastInput broadcast)
        {
            InputHost.Child = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxWidth = 1040, Child = broadcast };
            ActionColumn.Margin = new Thickness(0, cardShown ? 0 : 14, 0, 0);
            broadcast.SetBelowSlots(ActionColumn);
        }
        else if (input is TruthInput truth)
        {
            // The switcher's line starts 6 px under the plate (truth-entry).
            truth.Margin = new Thickness(0, 2, 0, 0);
            InputHost.Child = truth;
            truth.SetBesideSwitcher(switcherActions);
        }
        else
        {
            InputHost.Child = input;
            ActionColumn.Margin = new Thickness(30, !cardShown && input is MurderInput or BeguileInput or DecoderInput ? 30 : 0, 0, 0);
            EntryPanel.Children.Add(ActionColumn);
        }
    }

    static bool CardShown(CodeParts parts) => parts.Candidates.Visibility == Visibility.Visible;

    static void Place(Panel panel, UIElement part, int? index = null)
    {
        CodeParts.Detach(part);
        if (index is { } at) panel.Children.Insert(at, part);
        else panel.Children.Add(part);
    }
}
