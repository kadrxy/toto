using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The sizes of the Win the Truth entry in one look and shape (<see cref="For"/>): the round switcher's line, the cards'
/// row and the editor under them (truth-entry, truth-entry-d6, truth-entry-d7).
/// </summary>
internal sealed record TruthEntrySize
{
    /// <summary>The switcher's line; NaN: as wide as the switcher, centred (on paper the buttons are in the page's bottom row).</summary>
    public required double BarWidth { get; init; }

    /// <summary>The dark segmented switcher (the paper tabs have a size of their own).</summary>
    public required double SwitcherWidth { get; init; }

    /// <summary>Between the switcher's line and the cards.</summary>
    public required double CardsTop { get; init; }

    /// <summary>The floor labels' column (it grows for a longer label) and the labels' letter spacing.</summary>
    public required double LabelWidth { get; init; }

    public required double LabelSpacing { get; init; }

    public required double ChipWidth { get; init; }

    public required double ChipHeight { get; init; }

    public required double ChipFont { get; init; }

    public required int ChipsPerRow { get; init; }

    /// <summary>Between two chips of a row, and between two rows of a floor.</summary>
    public required double ChipGapX { get; init; }

    public required double ChipGapY { get; init; }

    public required double Tile { get; init; }

    public required double KeyWidth { get; init; }

    public required double KeyHeight { get; init; }

    public required double KeyFont { get; init; }

    /// <summary>Between the room grid, the signs and the keys (stacked: between the signs and the keys only).</summary>
    public required double GroupGap { get; init; }

    /// <summary>The signs and the keys go in a row under the rooms (design 6) instead of beside them.</summary>
    public required bool Stacked { get; init; }

    /// <summary>
    /// Design 5 (truth-entry): one line, five chips a row. The mockup had four; the Hourglass made Zemin kat nine rooms
    /// (2026-12-24), and a third row of four would push the editor's bottom 14 px past the page, so five a row keeps
    /// every floor's rows (Zemin kat 5 + 4, Üst katlar 5 + 1, Rabbit Hole 4) and the editor's height, at the same chip size.
    /// </summary>
    public static readonly TruthEntrySize Wide = new()
    {
        BarWidth = 1006, SwitcherWidth = 420, CardsTop = 8, LabelWidth = 100, LabelSpacing = 1.5,
        ChipWidth = 106, ChipHeight = 24, ChipFont = 14, ChipsPerRow = 5, ChipGapX = 4, ChipGapY = 4,
        Tile = 44, KeyWidth = 46, KeyHeight = 44, KeyFont = 22, GroupGap = 22, Stacked = false,
    };

    /// <summary>Design 6 (truth-entry-d6): the 694 px page side, five chips a row, the signs and the keys under the rooms.</summary>
    public static readonly TruthEntrySize Narrow = new()
    {
        BarWidth = 694, SwitcherWidth = 340, CardsTop = 10, LabelWidth = 92, LabelSpacing = 1,
        ChipWidth = 115, ChipHeight = 28, ChipFont = 14.5, ChipsPerRow = 5, ChipGapX = 4, ChipGapY = 4,
        Tile = 56, KeyWidth = 56, KeyHeight = 56, KeyFont = 26, GroupGap = 70, Stacked = true,
    };

    /// <summary>Design 7 (truth-entry-d7): ink on paper, three chips a row, one line across the paper.</summary>
    public static readonly TruthEntrySize Paper = new()
    {
        BarWidth = double.NaN, SwitcherWidth = 420, CardsTop = 10, LabelWidth = 90, LabelSpacing = 0.6,
        ChipWidth = 128, ChipHeight = 24, ChipFont = 13, ChipsPerRow = 3, ChipGapX = 4, ChipGapY = 3,
        Tile = 46, KeyWidth = 46, KeyHeight = 46, KeyFont = 26, GroupGap = 20, Stacked = false,
    };

    /// <summary>The paper look has one arrangement (design 7 is wide); the dark look follows the shape.</summary>
    public static TruthEntrySize For(CodeLook look, CodeShape shape) =>
        look == CodeLook.Paper ? Paper : shape == CodeShape.Narrow ? Narrow : Wide;
}

/// <summary>
/// The Win the Truth editor under the round's cards: the room chips grouped by floor (labels on the left), the nine
/// sign tiles (icons only; the name is the accessible name and the tooltip) and the keypad 1-9. A pick goes to the
/// owner's callback; <see cref="Mark"/> shows the active device's parts as picked. Wide: rooms, signs and keys in one
/// line; stacked (design 6): the signs and the keys in a row under the rooms. Every key is a non-focusable button. It draws
/// nothing before the first <see cref="SetLook"/>.
/// </summary>
internal sealed class TruthEditor
{
    const double FloorGap = 8;
    const double LabelGap = 8;
    const double CellGap = 6;
    const double StackGap = 14;
    // The Rabbit Hole rooms' floor: a place name, never translated.
    const string RabbitHole = "Rabbit Hole";

    static readonly Brush ChipFill = SpacedText.Hex("#0DFFFFFF");
    static readonly Brush ChipRim = SpacedText.Hex("#1FFFFFFF");
    static readonly Brush ChipText = SpacedText.Hex("#D9FFFFFF");
    static readonly Brush ChipFillOn = SpacedText.Hex("#38EF4444");
    static readonly Brush Red = SpacedText.Hex("#EF4444");
    static readonly Brush KeyInk = SpacedText.Hex("#16171B");
    static readonly Brush KeyInkOn = SpacedText.Hex("#C62828");
    static readonly Brush LabelInk = SpacedText.Hex("#73FFFFFF");
    static readonly Effect ChipGlow = new DropShadowEffect { Color = Color.FromRgb(0xEF, 0x44, 0x44), Opacity = 0.4, BlurRadius = 12, ShadowDepth = 0 }.Frozen();
    static readonly Effect KeyGlow = new DropShadowEffect { Color = Color.FromRgb(0xEF, 0x44, 0x44), Opacity = 0.45, BlurRadius = 14, ShadowDepth = 0 }.Frozen();

    sealed record Floor(TruthFloor Id, Grid Label, StackPanel Letters, List<Chip> Chips);
    sealed record Chip(string Room, Button Button, Border Face, TextBlock Text);
    sealed record SignKey(string Sign, Button Button, SignTile Tile);
    sealed record DigitKey(int Digit, Button Button, Border Face, TextBlock Text);

    readonly Style keyStyle;
    readonly StackPanel line = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
    readonly StackPanel under = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
    readonly Grid roomGrid = new() { VerticalAlignment = VerticalAlignment.Top };
    readonly Grid signGrid = new() { VerticalAlignment = VerticalAlignment.Top };
    readonly Grid keyGrid = new() { VerticalAlignment = VerticalAlignment.Top };
    readonly List<Floor> floors = new();
    readonly List<SignKey> signs = new();
    readonly List<DigitKey> keys = new();
    Brush? keyPlate; // asked for when Dark is first drawn
    CodeLook look;
    bool drawn;
    TruthEntrySize size = TruthEntrySize.Wide;
    string? markedRoom;
    string? markedSign;
    int? markedDigit;

    /// <param name="keyStyle">The live view's pick key style (<c>PickKey</c>).</param>
    public TruthEditor(Style keyStyle, Action<string> pickRoom, Action<string> pickSign, Action<int> pickDigit)
    {
        this.keyStyle = keyStyle;
        Root = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        Root.Children.Add(line);
        Root.Children.Add(under);
        foreach (var id in new[] { TruthFloor.Ground, TruthFloor.Upper, TruthFloor.RabbitHole })
        {
            var letters = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var floor = new Floor(id, new Grid { VerticalAlignment = VerticalAlignment.Top, Children = { letters } }, letters, new List<Chip>());
            foreach (var room in TruthCode.Rooms.Where(room => room.Floor == id)) floor.Chips.Add(AddChip(room, pickRoom));
            floors.Add(floor);
        }
        foreach (var sign in TruthCode.Signs) signs.Add(AddSign(sign, pickSign));
        for (var d = 1; d <= 9; d++) keys.Add(AddKey(d, pickDigit));
    }

    /// <summary>The editor; its owner places it.</summary>
    public StackPanel Root { get; }

    /// <summary>Draws and arranges the editor for a look and a shape; the marks stay.</summary>
    public void SetLook(CodeLook newLook, CodeShape newShape)
    {
        look = newLook;
        drawn = true;
        size = TruthEntrySize.For(newLook, newShape);
        Arrange();
        ApplyLanguage();
        Paint();
    }

    /// <summary>The room chip marked as picked (null: none).</summary>
    public string? MarkedRoom => markedRoom;

    /// <summary>Marks the active device's room chip, sign tile and digit key (null: nothing of that part).</summary>
    public void Mark(string? room, string? sign, int? digit)
    {
        markedRoom = room;
        markedSign = sign;
        markedDigit = digit;
        Paint();
    }

    /// <summary>Re-texts the floor labels and the sign tiles' accessible names and tooltips.</summary>
    public void ApplyLanguage()
    {
        var culture = Strings.Current.Culture;
        var paper = look == CodeLook.Paper;
        foreach (var floor in floors)
        {
            // Rabbit Hole is a place name: never translated, upper-cased as English.
            var text = floor.Id switch
            {
                TruthFloor.Ground => WindowText.TruthGroundFloor.ToUpper(culture),
                TruthFloor.Upper => WindowText.TruthUpperFloors.ToUpper(culture),
                _ => RabbitHole.ToUpperInvariant(),
            };
            if (paper) SpacedText.Fill(floor.Letters, text, 12, PaperInk.Soft, "MonoFont", FontWeights.Bold, size.LabelSpacing);
            else SpacedText.Fill(floor.Letters, text, 12, look == CodeLook.Glass ? GlassInk.Faint : LabelInk, "UiFont", FontWeights.SemiBold, size.LabelSpacing);
        }
        foreach (var sign in signs)
        {
            var name = WindowText.TruthSign(sign.Sign);
            AutomationProperties.SetName(sign.Button, name);
            sign.Button.ToolTip = name;
        }
    }

    // Places every group for the size: the floors' chips in rows, the 3 x 3 grids, the groups in one line or stacked.
    void Arrange()
    {
        var paper = look == CodeLook.Paper;
        line.Children.Clear();
        under.Children.Clear();
        roomGrid.Children.Clear();
        roomGrid.RowDefinitions.Clear();
        roomGrid.ColumnDefinitions.Clear();
        roomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = size.LabelWidth });
        roomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        for (var f = 0; f < floors.Count; f++)
        {
            var floor = floors[f];
            var top = f == 0 ? 0 : FloorGap;
            roomGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            floor.Label.Height = size.ChipHeight;
            floor.Label.Margin = new Thickness(0, top, 0, 0);
            Grid.SetRow(floor.Label, f);
            roomGrid.Children.Add(floor.Label);

            var rows = new StackPanel { Margin = new Thickness(LabelGap, top, 0, 0) };
            StackPanel? row = null;
            foreach (var chip in floor.Chips)
            {
                if (row is null || row.Children.Count == size.ChipsPerRow)
                {
                    row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, rows.Children.Count == 0 ? 0 : size.ChipGapY, 0, 0) };
                    rows.Children.Add(row);
                }
                CodeParts.Detach(chip.Button);
                chip.Button.Margin = new Thickness(row.Children.Count == 0 ? 0 : size.ChipGapX, 0, 0, 0);
                row.Children.Add(chip.Button);
                StyleChip(chip, paper);
            }
            Grid.SetRow(rows, f);
            Grid.SetColumn(rows, 1);
            roomGrid.Children.Add(rows);
        }

        Cells(signGrid, size.Tile, size.Tile);
        foreach (var sign in signs)
        {
            sign.Tile.SetSize(size.Tile);
            sign.Tile.SetLook(look);
            Motion.SetFeedback(sign.Button, LookTokens.Feedback(look));
        }
        Cells(keyGrid, size.KeyWidth, size.KeyHeight);
        foreach (var key in keys) StyleKey(key, paper);

        line.Children.Add(roomGrid);
        var group = size.Stacked ? under : line;
        signGrid.Margin = new Thickness(size.Stacked ? 0 : size.GroupGap, 0, 0, 0);
        keyGrid.Margin = new Thickness(size.GroupGap, 0, 0, 0);
        group.Children.Add(signGrid);
        group.Children.Add(keyGrid);
        under.Margin = new Thickness(0, StackGap, 0, 0);
        under.Visibility = size.Stacked ? Visibility.Visible : Visibility.Collapsed;
    }

    void StyleChip(Chip chip, bool paper)
    {
        chip.Face.Width = size.ChipWidth;
        chip.Face.Height = size.ChipHeight;
        chip.Face.CornerRadius = LookTokens.Pick(look, new CornerRadius(4), new CornerRadius(3, 4, 3, 4), new CornerRadius(GlassInk.KeyRadius));
        chip.Face.BorderThickness = new Thickness(paper ? 1.5 : 1);
        // Glass: 13, where its font at 14 cuts the two longest room names in the chip.
        chip.Text.FontSize = look == CodeLook.Glass ? 13 : size.ChipFont;
        chip.Text.FontWeight = paper ? FontWeights.Bold : FontWeights.SemiBold;
        chip.Text.SetResourceReference(TextBlock.FontFamilyProperty, LookTokens.Pick(look, "SignFont", "MonoFont", "UiFont"));
        Motion.SetFeedback(chip.Button, LookTokens.Feedback(look));
    }

    void StyleKey(DigitKey key, bool paper)
    {
        key.Face.Width = size.KeyWidth;
        key.Face.Height = size.KeyHeight;
        key.Face.BorderThickness = new Thickness(LookTokens.Pick(look, 0, 2, 1));
        key.Face.CornerRadius = LookTokens.Pick(look, new CornerRadius(0), new CornerRadius(3, 4, 3, 4), new CornerRadius(GlassInk.KeyRadius));
        key.Text.FontSize = size.KeyFont;
        if (look == CodeLook.Glass) GlassInk.Digits(key.Text);
        else
        {
            key.Text.FontWeight = paper ? FontWeights.Normal : FontWeights.Bold;
            key.Text.SetResourceReference(TextBlock.FontFamilyProperty, paper ? "TitleFont" : "MonoFont");
            key.Text.ClearValue(System.Windows.Documents.Typography.NumeralAlignmentProperty);
        }
        Motion.SetFeedback(key.Button, LookTokens.Feedback(look));
    }

    // The marks follow the active device; everything the look decides about them is set here for every look.
    void Paint()
    {
        if (!drawn) return;
        var paper = look == CodeLook.Paper;
        var glass = look == CodeLook.Glass;
        foreach (var floor in floors)
            foreach (var chip in floor.Chips)
            {
                var on = chip.Room == markedRoom;
                chip.Face.Background = LookTokens.Pick(look, on ? ChipFillOn : ChipFill, on ? PaperInk.RedWash : Brushes.Transparent,
                    on ? GlassInk.Accent : GlassInk.KeyFace);
                chip.Face.BorderBrush = LookTokens.Pick(look, on ? Red : ChipRim, on ? PaperInk.Red : PaperInk.Line,
                    on ? GlassInk.Accent : GlassInk.KeyBorder);
                chip.Face.Effect = on && look == CodeLook.Dark ? ChipGlow : null;
                chip.Text.Foreground = LookTokens.Pick(look, on ? Brushes.White : ChipText, on ? PaperInk.Red : PaperInk.Ink,
                    on ? GlassInk.OnAccent : GlassInk.Ink);
            }
        foreach (var sign in signs) sign.Tile.SetMarked(sign.Sign == markedSign);
        foreach (var key in keys)
        {
            var on = key.Digit == markedDigit;
            key.Face.Background = paper ? (on ? PaperInk.RedWash : Brushes.Transparent)
                : glass ? on ? GlassInk.Accent : GlassInk.KeyFace
                : keyPlate ??= ArtBrush.Fill(ArtNames.TagBase);
            key.Face.BorderBrush = paper ? (on ? PaperInk.Red : PaperInk.Ink) : glass ? on ? GlassInk.Accent : GlassInk.KeyBorder : null;
            key.Face.Effect = on && look == CodeLook.Dark ? KeyGlow : null;
            key.Text.Foreground = LookTokens.Pick(look, on ? KeyInkOn : KeyInk, on ? PaperInk.Red : PaperInk.Ink, on ? GlassInk.OnAccent : GlassInk.Ink);
        }
    }

    Chip AddChip(TruthRoom room, Action<string> pick)
    {
        var text = new TextBlock { Text = room.Name, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var face = new Border { Child = text };
        var button = Key(face, () => pick(room.Key));
        AutomationProperties.SetName(button, room.Name);
        return new Chip(room.Key, button, face, text);
    }

    SignKey AddSign(string sign, Action<string> pick)
    {
        var tile = new SignTile();
        tile.Show(sign);
        var button = Key(tile, () => pick(sign));
        var index = signs.Count;
        Grid.SetRow(button, 2 * (index / 3));
        Grid.SetColumn(button, 2 * (index % 3));
        signGrid.Children.Add(button);
        return new SignKey(sign, button, tile);
    }

    DigitKey AddKey(int digit, Action<int> pick)
    {
        var text = new TextBlock
        {
            Text = digit.ToString(System.Globalization.CultureInfo.InvariantCulture),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        var face = new Border { Child = text };
        var button = Key(face, () => pick(digit));
        AutomationProperties.SetName(button, text.Text);
        Grid.SetRow(button, 2 * ((digit - 1) / 3));
        Grid.SetColumn(button, 2 * ((digit - 1) % 3));
        keyGrid.Children.Add(button);
        return new DigitKey(digit, button, face, text);
    }

    Button Key(UIElement face, Action pressed)
    {
        var button = new Button { Style = keyStyle, Content = face };
        button.Click += (_, _) => pressed();
        return button;
    }

    // A 3 x 3 grid of cells with gaps between them.
    static void Cells(Grid grid, double width, double height)
    {
        grid.ColumnDefinitions.Clear();
        grid.RowDefinitions.Clear();
        for (var i = 0; i < 5; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(i % 2 == 0 ? width : CellGap) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(i % 2 == 0 ? height : CellGap) });
        }
    }
}
