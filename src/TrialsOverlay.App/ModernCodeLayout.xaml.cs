using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The Modern Canlı durum's code area (<see cref="ModernLayout"/>, 1092 x 348 under the tiles; Ruling: its own class, as each design owns
/// its code layout): <see cref="CodeLayout5"/>'s structure and arrangement rules at the area's width (the candidates card 4 px taller for
/// the Modern fonts, <see cref="CandidatesHeight"/>). The ŞİFRE label with the stamp pill
/// beside it, then the saved code or the input, and under a saved code one row with the source line, the vote row and Düzelt; a saved
/// broadcast code mirrors its entry (the panel where the entry's panel is, the stamp, the source line, the vote row's room and Düzelt in
/// the column at its right). The no-code panel stands in the middle of the area. No compact hero (Ruling): the area is 348 high,
/// design 5's is 340, where the Win the Truth entry already fits unscaled. Its look is Glass; its shape is Wide.
/// </summary>
public partial class ModernCodeLayout : UserControl, ICodeLayout
{
    // Win the Truth's Kaydet and Temizle (and the error line, left of them) on the round switcher's line (truth-entry).
    readonly StackPanel switcherActions = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

    // The saved broadcast code's side column (the entry's slot column), as tall as the panel: the stamp's slot, the source line and the
    // vote room from the top, Düzelt at the bottom, so it meets the panel's bottom whatever the source line's length.
    readonly DockPanel broadcastColumn = new() { LastChildFill = false, Width = 212, MinHeight = 230 };

    readonly Grid stampSlot = new() { Height = 114, Margin = new Thickness(0, -4, 0, 0) };

    /// <summary>
    /// The room under the source line in the saved broadcast code's column for the vote row (spec B):
    /// <see cref="VoteRoomHeight"/> tall whether the row shows or not, so the column keeps its height.
    /// </summary>
    readonly Border voteRoom = new() { Height = VoteRoomHeight };

    const double VoteRoomHeight = 40;

    // The candidates card's height: fixed (its codes are centred in it), so Temizle under it and, in Broadcast, the panel
    // beside the column never move while the count changes (the keys never move under the pointer). Design 5's 200 plus 4
    // (Ruling): under Modern the card's 15 px TitleFont header is the UI font, whose line is 1.21 high against Special Elite's 1,
    // 3.15 px more, and the Polish two-candidate Beguile card (199.55 in design 5) needs 202.7; the area's 348 has the room.
    const double CandidatesHeight = 204;

    // The own-entry row's grid: the source line, the vote row and Düzelt, never wider than the saved broadcast panel's
    // 1040 px (design 5's cap, 26 px inside the area's 1092 on each side), so a long adder's name ends in an ellipsis
    // (review R4).
    readonly Grid sourceRow = CodeParts.SideBySide(1040);

    public ModernCodeLayout()
    {
        InitializeComponent();
    }

    public CodeLook Look => CodeLook.Glass;

    public CodeShape Shape => CodeShape.Wide;

    public void Arrange(CodeParts parts, bool known, bool noCode)
    {
        StyleParts(parts);
        HeaderRow.Children.Clear();
        Place(HeaderRow, parts.Header);
        NoCodeHost.Child = null;
        if (noCode)
        {
            // A trial without a code: the panel replaces the whole code area (header, stamp and buttons are hidden).
            KnownPanel.Visibility = Visibility.Collapsed;
            EntryPanel.Visibility = Visibility.Collapsed;
            PlaceStamp(parts);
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
        stampSlot.Children.Clear();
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
            // Card, Kaydet and Temizle in one column: the buttons are the secondary 36 here (Ruling P24), so the column (the card's
            // 204, 36, 8 and 36) ends inside the code area's 288 under the header; the column's 42 would end 8 below it.
            if (saveShown && CardShown(parts))
            {
                parts.SaveButton.Height = 36;
                parts.ClearButton.Height = 36;
            }
        }
        PlaceInput(parts.Input, CardShown(parts));

        // Beside the label, except on the saved broadcast panel (its column holds it).
        if (panel is null) PlaceStamp(parts);
    }

    // The Modern buttons and the small source and error lines, over the stage 1 look the section put back.
    void StyleParts(CodeParts parts)
    {
        var primary = (Style)Resources["GlassPrimary"];
        var secondary = (Style)Resources["GlassSecondary"];
        GlassInk.Button(parts.SaveButton, primary, 42);
        GlassInk.Button(parts.ClearButton, secondary, 42);
        GlassInk.Button(parts.EditButton, secondary, 36);
        foreach (var (text, ink) in new[] { (parts.OwnLine, GlassInk.Soft), (parts.ErrorLine, GlassInk.Red) })
        {
            text.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
            text.FontSize = 13;
            text.Foreground = ink;
        }
        // The pill: no tilt, full strength, 28 high and as wide as its label.
        var stamp = parts.Stamp;
        stamp.Width = double.NaN;
        stamp.Height = 28;
        stamp.Opacity = 1;
        stamp.RenderTransform = Transform.Identity;
        stamp.ClearValue(LayoutTransformProperty);
    }

    // 12 right of the header's label on the 56 row; hidden, it takes no room and the label stands alone.
    void PlaceStamp(CodeParts parts)
    {
        parts.Stamp.Margin = new Thickness(12, 0, 0, 0);
        parts.Stamp.VerticalAlignment = VerticalAlignment.Center;
        Place(HeaderRow, parts.Stamp);
    }

    // The saved broadcast code as its entry draws it (mockup 5b): the panel at the entry panel's size and place, the
    // column at the slots' place with the stamp on top, the source line under it, the vote row's room and Düzelt at the
    // panel's bottom. Like the entry, the whole row shrinks only when it is wider than the room.
    void PlaceBroadcastKnown(CodeParts parts, BroadcastDisplay panel)
    {
        KnownHost.Child = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxWidth = 1040, Child = panel };

        var stamp = parts.Stamp;
        stamp.Margin = new Thickness(0);
        stamp.HorizontalAlignment = HorizontalAlignment.Center;
        stamp.VerticalAlignment = VerticalAlignment.Center;
        Place(stampSlot, stamp);
        DockIn(stampSlot);

        var line = parts.Source;
        line.Margin = new Thickness(0, 6, 0, 0);
        line.HorizontalAlignment = HorizontalAlignment.Center;
        parts.OwnLine.TextAlignment = TextAlignment.Center;
        parts.OwnLine.TextWrapping = TextWrapping.Wrap;
        // The column is 212 px wide: a long adder's name takes two lines at most, then an ellipsis (review R4).
        CodeParts.CapLines(parts.OwnLine, 2);
        DockIn(line);

        // The vote row in its room (it keeps its height when the row is hidden, so Düzelt never moves).
        var votes = parts.Votes;
        votes.Margin = new Thickness(0);
        votes.HorizontalAlignment = HorizontalAlignment.Center;
        votes.VerticalAlignment = VerticalAlignment.Center;
        voteRoom.Child = votes;
        DockIn(voteRoom);

        // Düzelt is the column's full-width button, as Temizle is in the entry.
        var edit = parts.EditButton;
        edit.Margin = new Thickness(0);
        edit.Height = 42;
        DockIn(edit, Dock.Bottom);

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

    void DockIn(UIElement part, Dock side = Dock.Top)
    {
        DockPanel.SetDock(part, side);
        Place(broadcastColumn, part);
    }

    static bool CardShown(CodeParts parts) => parts.Candidates.Visibility == Visibility.Visible;

    static void Place(Panel panel, UIElement part)
    {
        CodeParts.Detach(part);
        panel.Children.Add(part);
    }
}
