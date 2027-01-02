using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Düzen's settings column: the icon row that picks a piece, and the picked one's card with its name, a legible picture of it and its own
/// settings. The lines are built once and shared: a piece shows the ones it has.
/// </summary>
public partial class LayoutPage
{
    static readonly Duration TurnTime = new(TimeSpan.FromMilliseconds(160));

    static readonly (IslandParts Part, Func<string> Name)[] IslandSays =
        [(IslandParts.Time, () => WindowText.HudTime), (IslandParts.Map, () => WindowText.HudMap), (IslandParts.Difficulty, () => WindowText.HudDifficulty), (IslandParts.Result, () => WindowText.HudResult)];

    static readonly (LevelParts Part, Func<string> Name)[] LevelSays =
        [(LevelParts.Prestige, () => WindowText.ProgressPrestige), (LevelParts.Numbers, () => WindowText.ProgressXp), (LevelParts.Next, () => WindowText.HudNext)];

    readonly GoalPicker goalPicker = new();
    readonly WrapPanel parts = new() { Margin = new Thickness(0, 0, -6, -6) };
    readonly Viewbox sample = new() { StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(10, 8, 10, 8) };
    // The picture's own copies of the pieces, made when one is first picked.
    IslandPill? samplePill;
    ModifierPanel? samplePanel;
    LevelPanel? sampleLevel;
    GoalPanel? sampleGoal;
    SettingLine showLine = null!, secondsLine = null!, goalLine = null!, lookLine = null!, sideLine = null!, mapLine = null!, sizeLine = null!, opacityLine = null!,
        perRowLine = null!, flowLine = null!, partsLine = null!;

    /// <summary>The piece whose settings are shown; it is outlined in the miniature.</summary>
    public HudPiece Piece { get; private set; }

    /// <summary>The pieces.</summary>
    public SegmentRow PieceRow { get; } = SegmentRow.Figures(HudFigures.Pieces, 19);

    /// <summary>When the piece shows, in <see cref="HudShow"/>'s order.</summary>
    public SegmentRow ShowRow { get; } = SegmentRow.Figures(HudFigures.Shows);

    /// <summary>How long it stays after a change: one option per <see cref="HudWhen.Times"/> step.</summary>
    public SegmentRow SecondsRow { get; } = new(HudWhen.Times.Count);

    /// <summary>The look of the pieces that have several.</summary>
    public LookRow Looks { get; } = new();

    /// <summary>Where the goal counter hangs, in <see cref="HudSide"/>'s order.</summary>
    public SegmentRow SideRow { get; } = SegmentRow.Figures(HudFigures.Sides);

    /// <summary>Where the Kapsül look's map line hangs: a side, never free.</summary>
    public SegmentRow MapRow { get; } = SegmentRow.Figures([.. HudFigures.Sides.Take((int)HudSide.Free)]);

    /// <summary>One option per <see cref="AppSettings.Sizes"/> step.</summary>
    public SegmentRow SizeRow { get; } = new(AppSettings.Sizes.Count);

    /// <summary>One option per <see cref="HudSize.Opacities"/> step.</summary>
    public SegmentRow OpacityRow { get; } = new(HudSize.Opacities.Count);

    /// <summary>Modifiers per line: 1 to <see cref="PanelGrid.PerRowMost"/>.</summary>
    public SegmentRow PerRowRow { get; } = new(PanelGrid.PerRowMost);

    /// <summary>The panel's direction, in <see cref="PanelFlow"/>'s order.</summary>
    public SegmentRow FlowRow { get; } = SegmentRow.Figures(HudFigures.Flows);

    /// <summary>What the island says besides the trial: the time, the map, the difficulty, the result.</summary>
    public IReadOnlyList<ChoiceChip> IslandChips { get; } = Chips(IslandSays.Length);

    /// <summary>What the level panel says besides the level: the prestige, the XP, the next level.</summary>
    public IReadOnlyList<ChoiceChip> LevelChips { get; } = Chips(LevelSays.Length);

    /// <summary>The names under the panel's icons.</summary>
    public ChoiceChip NamesChip { get; } = Chips(1)[0];

    /// <summary>The goal's field and its two buttons (the same goal as Hesaplayıcı's).</summary>
    public GoalPicker Goal => goalPicker;

    /// <summary>The picked piece back to its defaults.</summary>
    public StepButton PieceReset { get; } = ResetButton(HudFigures.Reset, 32);

    /// <summary>All of Düzen back to its defaults.</summary>
    public StepButton AllReset { get; } = ResetButton(HudFigures.ResetAll, 34);

    // One press, taken where it is let go.
    static StepButton ResetButton(Geometry figure, double size) => new(figure) { Delay = int.MaxValue, ClickMode = ClickMode.Release, Width = size, Height = size };

    static ChoiceChip[] Chips(int count) => [.. Enumerable.Range(0, count).Select(_ => new ChoiceChip { Margin = new Thickness(0, 0, 6, 6) })];

    void BuildPiece()
    {
        PieceHost.Child = PieceRow;
        PieceResetHost.Child = PieceReset;
        ResetHost.Child = AllReset;
        SampleHost.Child = new PictureHost { Child = sample };
        showLine = Line(ShowRow);
        secondsLine = Line(SecondsRow);
        goalLine = Line(goalPicker.Row());
        lookLine = Line(Looks);
        sideLine = Line(SideRow);
        mapLine = Line(MapRow);
        sizeLine = Line(SizeRow);
        opacityLine = Line(OpacityRow);
        perRowLine = Line(PerRowRow);
        flowLine = Line(FlowRow);
        partsLine = Line(parts);

        PieceRow.Picked += index => Choose((HudPiece)index);
        PieceReset.Click += (_, _) => Set(Piece switch
        {
            HudPiece.Island => hud with { Island = hud.Island.Reset() },
            HudPiece.Panel => hud with { Panel = HudSetup.Default.Panel },
            HudPiece.Level => hud with { Level = hud.Level.Reset() },
            _ => hud with { Goal = HudSetup.Default.Goal },
        });
        AllReset.Click += (_, _) => ResetPieces();
        ShowRow.Picked += index => SetWhen(When with { Show = (HudShow)index });
        SecondsRow.Picked += index => SetWhen(When with { Seconds = HudWhen.Times[index] });
        Looks.Picked += index => Set(
            Piece == HudPiece.Island ? hud with { Island = hud.Island with { Design = (IslandDesign)index } }
            : hud with { Level = hud.Level with { Design = (LevelDesign)index } });
        SideRow.Picked += index => Set(hud with { Goal = hud.Goal with { Side = (HudSide)index } });
        MapRow.Picked += index => Set(hud with { Island = hud.Island with { MapSide = (HudSide)index } });
        SizeRow.Picked += index => SetSize(AppSettings.Sizes[index]);
        OpacityRow.Picked += index => SetOpacity(HudSize.Opacities[index]);
        PerRowRow.Picked += index => SetShape(hud.Panel.Shape with { PerRow = index + PanelGrid.PerRowLeast });
        FlowRow.Picked += index => SetShape(hud.Panel.Shape with { Flow = (PanelFlow)index });
        NamesChip.Picked += () => Set(hud with { Panel = hud.Panel with { Names = !hud.Panel.Names } });
        for (var i = 0; i < IslandChips.Count; i++)
        {
            var part = IslandSays[i].Part;
            IslandChips[i].Picked += () => Set(hud with { Island = hud.Island.Toggle(part) });
        }
        for (var i = 0; i < LevelChips.Count; i++)
        {
            var part = LevelSays[i].Part;
            LevelChips[i].Picked += () => Set(hud with { Level = hud.Level with { Parts = hud.Level.Parts ^ part } });
        }

        SettingLine Line(FrameworkElement control)
        {
            var line = new SettingLine(control);
            Lines.Children.Add(line);
            return line;
        }
    }

    HudWhen When => Piece switch
    {
        HudPiece.Island => hud.Island.When,
        HudPiece.Panel => hud.Panel.When,
        HudPiece.Level => hud.Level.When,
        _ => hud.Goal.When,
    };

    void SetWhen(HudWhen when) => Set(Piece switch
    {
        HudPiece.Island => hud with { Island = hud.Island with { When = when } },
        HudPiece.Panel => hud with { Panel = hud.Panel with { When = when } },
        HudPiece.Level => hud with { Level = hud.Level with { When = when } },
        _ => hud with { Goal = hud.Goal with { When = when } },
    });

    void SetSize(int size)
    {
        if (Piece == HudPiece.Panel) SetShape(hud.Panel.Shape with { Size = size });
        else Set(Piece switch
        {
            HudPiece.Island => hud with { Island = hud.Island with { Size = size } },
            HudPiece.Level => hud with { Level = hud.Level with { Size = size } },
            _ => hud with { Goal = hud.Goal with { Size = size } },
        });
    }

    void SetOpacity(int opacity) => Set(Piece switch
    {
        HudPiece.Island => hud with { Island = hud.Island with { Opacity = opacity } },
        HudPiece.Panel => hud with { Panel = hud.Panel with { Opacity = opacity } },
        HudPiece.Level => hud with { Level = hud.Level with { Opacity = opacity } },
        _ => hud with { Goal = hud.Goal with { Opacity = opacity } },
    });

    void SetShape(PanelShape shape) => Set(hud with { Panel = hud.Panel with { Shape = shape } });

    /// <summary>Shows a piece's settings and outlines it in the miniature.</summary>
    public void Choose(HudPiece piece)
    {
        var turned = Piece != piece;
        if (turned && Piece == HudPiece.Goal) goalPicker.Commit();
        Piece = piece;
        if (PieceRow.Selected != (int)piece) PieceRow.Selected = (int)piece;
        IslandBlock.Picked = piece == HudPiece.Island;
        PanelBlock.Picked = piece == HudPiece.Panel;
        LevelBlock.Picked = piece == HudPiece.Level;
        GoalBlock.Picked = piece == HudPiece.Goal;
        if (!turned || !bound) return;
        ShowPiece();
        if (Motion.Animates && IsVisible)
            PieceCard.BeginAnimation(OpacityProperty, new DoubleAnimation(0.25, 1, TurnTime) { EasingFunction = Motion.OutCurve, FillBehavior = FillBehavior.Stop });
    }

    // The card of the picked piece: its name, its picture and the lines it has, on the setup's values.
    void ShowPiece()
    {
        var goal = Piece == HudPiece.Goal;
        var own = !goal || hud.Goal.IsFree;   // hanging on the level panel the goal counter has that panel's size and opacity
        var island = Piece == HudPiece.Island;
        var panels = Piece == HudPiece.Panel;
        PieceName.Text = NameOf(Piece);
        ShowResets();

        ShowRow.Selected = (int)When.Show;
        showLine.Say(WindowText.HudVisible, WindowText.HudShowName(When.Show));
        SecondsRow.Selected = IndexOf(HudWhen.Times, When.Seconds);
        On(secondsLine, When.Show == HudShow.Change);
        On(goalLine, goal && progress is not null);
        On(lookLine, island || Piece == HudPiece.Level);
        if (island) Looks.Show([.. Enum.GetValues<IslandDesign>().Select(WindowText.IslandDesignName)], (int)hud.Island.Design, WindowText.HudLook);
        else if (Piece == HudPiece.Level) Looks.Show([.. Enum.GetValues<LevelDesign>().Select(WindowText.LevelDesignName)], (int)hud.Level.Design, WindowText.HudLook);
        On(sideLine, goal);
        SideRow.Selected = (int)hud.Goal.Side;
        sideLine.Say(WindowText.HudPosition, WindowText.HudSideName(hud.Goal.Side));
        On(mapLine, island && hud.Island.Design == IslandDesign.Capsule && (hud.Island.Says & (IslandParts.Map | IslandParts.Difficulty)) != IslandParts.None);
        MapRow.Selected = (int)hud.Island.MapSide;
        mapLine.Say(WindowText.HudMapSide, WindowText.HudSideName(hud.Island.MapSide));
        On(sizeLine, own);
        On(opacityLine, own);
        var (size, opacity) = Piece switch
        {
            HudPiece.Island => (hud.Island.Size, hud.Island.Opacity),
            HudPiece.Panel => (hud.Panel.Shape.Size, hud.Panel.Opacity),
            HudPiece.Level => (hud.Level.Size, hud.Level.Opacity),
            _ => (hud.Goal.Size, hud.Goal.Opacity),
        };
        SizeRow.Selected = IndexOf(AppSettings.Sizes, size);
        OpacityRow.Selected = IndexOf(HudSize.Opacities, opacity);
        On(perRowLine, panels);
        On(flowLine, panels);
        PerRowRow.Selected = hud.Panel.Shape.PerRow - PanelGrid.PerRowLeast;
        FlowRow.Selected = (int)hud.Panel.Shape.Flow;
        flowLine.Say(WindowText.PanelFlowSetting, hud.Panel.Shape.Flow == PanelFlow.Rows ? WindowText.PanelFlowRows : WindowText.PanelFlowColumns);
        On(partsLine, !goal);
        for (var i = 0; i < IslandChips.Count; i++) IslandChips[i].Said = (hud.Island.Says & IslandSays[i].Part) != IslandParts.None;
        for (var i = 0; i < LevelChips.Count; i++) LevelChips[i].Said = (hud.Level.Parts & LevelSays[i].Part) != LevelParts.None;
        NamesChip.Said = hud.Panel.Names;
        IReadOnlyList<ChoiceChip> chips = island ? IslandChips : panels ? [NamesChip] : goal ? [] : LevelChips;
        if (parts.Children.Count != chips.Count || chips.Count > 0 && parts.Children[0] != chips[0])
        {
            parts.Children.Clear();
            foreach (var chip in chips) parts.Children.Add(chip);
        }
        NameRows();
        DrawSample();

        static void On(SettingLine line, bool shown) => line.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
    }

    // A reset is there to press while there is something to put back.
    void ShowResets()
    {
        Can(PieceReset, Piece switch
        {
            HudPiece.Island => hud.Island != hud.Island.Reset(),
            HudPiece.Panel => hud.Panel != HudSetup.Default.Panel,
            HudPiece.Level => hud.Level != hud.Level.Reset(),
            _ => hud.Goal != HudSetup.Default.Goal,
        });
        Can(AllReset, hud != hud.Reset());

        static void Can(StepButton button, bool something)
        {
            button.IsEnabled = something;
            button.AtEnd = !something;
        }
    }

    static int IndexOf(IReadOnlyList<int> steps, int value)
    {
        for (var i = 0; i < steps.Count; i++)
            if (steps[i] == value) return i;
        return 0;
    }

    static string NameOf(HudPiece piece) => piece switch
    {
        HudPiece.Island => WindowText.LayoutIsland,
        HudPiece.Panel => WindowText.LayoutPanel,
        HudPiece.Level => WindowText.LayoutLevel,
        _ => WindowText.LevelCounter,
    };

    // The options' texts in the active language; a line's own text comes with its value (ShowPiece).
    void TextPiece()
    {
        var culture = Strings.Current.Culture;
        PieceRow.SetLabels([.. Enum.GetValues<HudPiece>().Select(NameOf)]);
        ShowRow.SetLabels([.. Enum.GetValues<HudShow>().Select(WindowText.HudShowName)]);
        SecondsRow.SetLabels([.. HudWhen.Times.Select(Plain)]);
        SideRow.SetLabels([.. Enum.GetValues<HudSide>().Select(WindowText.HudSideName)]);
        MapRow.SetLabels([.. Enum.GetValues<HudSide>().Select(WindowText.HudSideName)]);
        SizeRow.SetLabels([.. AppSettings.Sizes.Select(size => HudSize.Text(size, culture))]);
        OpacityRow.SetLabels([.. HudSize.Opacities.Select(percent => HudSize.Text(percent, culture))]);
        PerRowRow.SetLabels([.. Enumerable.Range(PanelGrid.PerRowLeast, PanelGrid.PerRowMost - PanelGrid.PerRowLeast + 1).Select(Plain)]);
        FlowRow.SetLabels([WindowText.PanelFlowRows, WindowText.PanelFlowColumns]);
        for (var i = 0; i < IslandChips.Count; i++) IslandChips[i].SetLabel(IslandSays[i].Name());
        for (var i = 0; i < LevelChips.Count; i++) LevelChips[i].SetLabel(LevelSays[i].Name());
        NamesChip.SetLabel(WindowText.HudNames);
        secondsLine.Say(WindowText.HudSeconds);
        goalLine.Say(WindowText.ProgressGoal);
        lookLine.Say(WindowText.HudLook);
        sizeLine.Say(WindowText.PanelSizeSetting);
        opacityLine.Say(WindowText.HudOpacity);
        perRowLine.Say(WindowText.PanelPerRowSetting);
        partsLine.Say(WindowText.HudParts);
        PieceReset.ToolTip = WindowText.LayoutReset;
        AllReset.ToolTip = WindowText.LayoutResetAll;
        AutomationProperties.SetName(AllReset, WindowText.LayoutResetAll);
        PieceName.Text = NameOf(Piece);
        goalPicker.Show();
        samplePill?.ApplyLanguage();

        static string Plain(int number) => number.ToString(CultureInfo.InvariantCulture);
    }

    // Whose a shared row is stands in its accessible name.
    void NameRows()
    {
        var piece = NameOf(Piece);
        AutomationProperties.SetName(PieceRow, WindowText.SettingsLayout);
        AutomationProperties.SetName(PieceReset, piece + ", " + WindowText.LayoutReset);
        foreach (var (row, label) in new (DependencyObject, string)[]
        {
            (ShowRow, WindowText.HudVisible), (SecondsRow, WindowText.HudSeconds), (SideRow, WindowText.HudPosition), (MapRow, WindowText.HudMapSide), (SizeRow, WindowText.PanelSizeSetting),
            (OpacityRow, WindowText.HudOpacity), (PerRowRow, WindowText.PanelPerRowSetting), (FlowRow, WindowText.PanelFlowSetting), (parts, WindowText.HudParts),
        })
            AutomationProperties.SetName(row, piece + ", " + label);
    }

    // The picked piece by itself at its own size and opacity, smaller only when the card has no room for it.
    void DrawSample()
    {
        if (!bound || Visibility != Visibility.Visible) return;
        var (off, opacity) = Piece switch
        {
            HudPiece.Island => (hud.Island.When.IsOff, hud.Island.Opacity),
            HudPiece.Panel => (hud.Panel.When.IsOff, hud.Panel.Opacity),
            HudPiece.Level => (hud.Level.When.IsOff, hud.Level.Opacity),
            _ => (hud.Goal.When.IsOff, hud.Goal.IsFree ? hud.Goal.Opacity : hud.Level.Opacity),
        };
        sample.Opacity = off ? Dimmed : opacity / 100.0;
        var level = HudSamples.Level(progress?.State, true);
        switch (Piece)
        {
            case HudPiece.Island:
                samplePill ??= new IslandPill();
                samplePill.Design = hud.Island.Design;
                samplePill.MapSide = hud.Island.MapSide;
                SizeIsland(samplePill);
                samplePill.Show(HudSamples.Island(hud.Island), false);
                sample.Child = samplePill;
                break;
            case HudPiece.Panel:
                samplePanel ??= new ModifierPanel();
                // Two lines of it say the shape; more would only draw it smaller.
                samplePanel.Show([.. PreviewData.PanelSample().Take(2 * hud.Panel.Shape.PerRow)], HudAnchor.Start, HudAnchor.Start, hud.Panel.Shape, room, hud.Panel.Names);
                sample.Child = samplePanel;
                break;
            case HudPiece.Level:
                sampleLevel ??= new LevelPanel();
                sampleLevel.Show(level with { Goal = null }, hud.Level.Design, hud.Level.Factor, room, parts: hud.Level.Parts);
                sample.Child = sampleLevel;
                break;
            case HudPiece.Goal when level.Goal is { } goal:
                sampleGoal ??= new GoalPanel();
                sampleGoal.Show(goal, hud.Level.Design, hud.Goal.IsFree ? hud.Goal.Factor : hud.Level.Factor, room);
                sample.Child = sampleGoal;
                break;
        }
    }
}
