using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// İlerleme's Calculator tab, 1000 x 604: the level and the goal (or the form that takes them, CalculatorView.Form.cs), the trial it counts
/// with (CalculatorView.Trial.cs), the way to the goal and the trials up to each level (CalculatorView.Plan.cs). The parts are built once and
/// follow the store in <see cref="Refresh"/>, so a control keeps the keyboard and a field what is typed in it.
/// </summary>
public sealed partial class CalculatorView : UserControl
{
    /// <summary>The width inside a card of the left column.</summary>
    const double Inner = 314;
    const double BarHeight = 10;
    const double FormFade = 0.35;
    static readonly TimeSpan GrowTime = TimeSpan.FromMilliseconds(350);
    static readonly Thickness CardPadding = new(18, 16, 18, 16);

    static readonly Geometry PenFigure = ProgressParts.Figure(
        "M21.2,6.8 a2.8,2.8 0 0 0 -4,-4 L4,16 l-2,6 6,-2 z", "M15,5 l4,4");
    static readonly Geometry BoltFigure = ProgressParts.Figure("M13,2 L4,14 h7 l-1,8 9,-12 h-7 z");
    static readonly Geometry PlusFigure = ProgressParts.Figure("M5,12 h14", "M12,5 v14");
    static readonly Geometry DownFigure = ProgressParts.Figure("M6,9 l6,6 6,-6");
    static readonly Geometry AlertFigure = ProgressParts.Figure("M12,4 L21,20 H3 z", "M12,10 v4", "M12,17 v0.2");
    static readonly Geometry CheckFigure = ProgressParts.Figure("M20,6 L9,17 l-5,-5");
    static readonly Geometry ClockFigure = ProgressParts.Figure("M4,13 A8,8 0 1 0 20,13 A8,8 0 1 0 4,13 Z", "M12,9 v4 l2,2", "M10,2 h4");
    static readonly Geometry ShieldFigure = Geometry.Parse("M4,5 h38 v28 L23,48 4,33 z").Frozen();

    static readonly Brush ShieldFill = SpacedText.Hex("#17120A");
    static readonly Brush ShieldEdge = SpacedText.Hex("#D98A14");
    static readonly Brush ShieldInk = SpacedText.Hex("#FFB02E");
    static readonly Brush TokenEdge = SpacedText.Hex("#8FC0EE");
    static readonly Brush EventEdge = SpacedText.Hex("#FFADAD");
    static readonly Brush ChipFill = SpacedText.Hex("#59000000");
    static readonly Brush ChipEdge = SpacedText.Hex("#24FFFFFF");

    // The level.
    readonly Grid levelCard;
    readonly Grid badge;
    readonly TextBlock badgeNumber = Oswald(new TextBlock { TextAlignment = TextAlignment.Center });
    readonly TextBlock levelNumber = ProgressParts.Figures("", 44, FontWeights.ExtraBold);
    readonly TextBlock autoText = ChipText(ProgressParts.Good);
    readonly TextBlock checkText = ChipText(ShieldInk);
    readonly Border autoChip, checkChip;
    readonly Button editButton = new();
    readonly Border earlierBar = new() { Background = ProgressParts.Earlier };
    readonly Border gainBar = new() { Background = ProgressParts.Gain };
    readonly ScaleTransform barScale = new(1, 1);
    readonly TextBlock xpText = ProgressParts.Figures("", 13, FontWeights.SemiBold);
    readonly TextBlock gainText = ProgressParts.Figures("", 13, FontWeights.Bold, ProgressParts.Gain);

    // The goal and the tokens.
    readonly Grid goalCard;
    readonly StackPanel goalLabel = LabelHost();
    readonly GoalPicker goalPicker = new();
    readonly StackPanel tokensLabel = LabelHost();
    readonly TextBlock tokensNumber = ProgressParts.Figures("", 22, FontWeights.Bold);
    readonly TextBlock eventNumber = ProgressParts.Figures("", 22, FontWeights.Bold);
    readonly StackPanel tokensRow, eventRow, tokensPart;

    readonly Grid formCard, trialCard, planCard, stepsCard;

    ProgressStore? store;

    public CalculatorView()
    {
        badge = Badge(badgeNumber, out _);
        autoChip = Chip(BoltFigure, autoText, ProgressParts.Good);
        checkChip = Chip(AlertFigure, checkText, ShieldInk);
        levelCard = BuildLevel();
        tokensRow = TokenRow(TokenKind.Rebirth, tokensNumber);
        eventRow = TokenRow(TokenKind.Event, eventNumber);
        tokensPart = Middle(tokensLabel, tokensRow, eventRow);
        goalCard = BuildGoal();
        levelField = Field(levelBox, false);
        xpField = Field(xpBox, true, needText);
        tokensField = Field(tokensBox, true);
        eventField = Field(eventBox, true);
        formCard = BuildForm();
        trialCard = BuildTrial();
        planCard = BuildPlan(out planPhoto);
        stepsCard = BuildSteps();

        var page = new Grid { FlowDirection = FlowDirection.LeftToRight };
        foreach (var width in new[] { 352.0, 14, 634 }) page.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width) });
        foreach (var height in new[] { 140.0, 14, 92, 14, 344 }) page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(height) });
        Place(page, levelCard, 0, 0);
        Place(page, goalCard, 0, 2);
        Place(page, formCard, 0, 0, 3);
        Place(page, trialCard, 0, 4);
        Place(page, planCard, 2, 0, 3);
        Place(page, stepsCard, 2, 4);
        page.Children.Add(picker);
        page.Children.Add(adder);
        picker.Closed += OnPickerClosed;
        adder.Closed += OnAddClosed;
        Content = page;

        // What was typed is kept when the page goes, and its list never stays open behind it.
        Unloaded += (_, _) => LeavePage();
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) LeavePage();
        };
        ApplyLanguage();
    }

    ProgressState State => store?.State ?? ProgressState.Empty;

    /// <summary>The fields of the level show: the player has none yet, or changes it.</summary>
    bool ShowsForm => editing || !State.HasLevel;

    public void Bind(ProgressStore next)
    {
        store = next;
        goalPicker.Bind(next);
        editing = false;
        typed.Clear();
    }

    public void ApplyLanguage()
    {
        autoText.Text = WindowText.ProgressAuto;
        autoChip.ToolTip = WindowText.ProgressAuto;
        checkText.Text = WindowText.ProgressCheck;
        checkChip.ToolTip = WindowText.ProgressCheckHint;
        AutomationProperties.SetHelpText(checkText, WindowText.ProgressCheckHint);
        Caption(editButton, WindowText.Edit);
        Caption(addButton, WindowText.ProgressAddXp);
        SettingsView.SetLabel(goalLabel, WindowText.ProgressGoal);
        SettingsView.SetLabel(tokensLabel, WindowText.ProgressTokens);
        tokensRow.ToolTip = WindowText.ProgressTokens;
        eventRow.ToolTip = WindowText.ProgressEventTokens;
        NameForm();
        NameTrial();
        SettingsView.SetLabel(stepsLabel, WindowText.PlanPerLevel);
        Refresh(false);
    }

    /// <summary>Draws the store's state; <paramref name="animate"/> lets the bars grow. What is being typed stays.</summary>
    public void Refresh(bool animate)
    {
        if (store is null) return;
        animate &= Motion.Animates;
        var state = State;
        var form = ShowsForm;
        levelCard.Visibility = goalCard.Visibility = form ? Visibility.Collapsed : Visibility.Visible;
        formCard.Visibility = form ? Visibility.Visible : Visibility.Collapsed;
        if (form) ShowForm();
        else
        {
            ShowLevel(state, animate);
            ShowGoal(state);
        }
        trialCard.IsEnabled = state.HasLevel;
        trialCard.Opacity = state.HasLevel ? 1 : FormFade;
        ShowTrial(state);
        ShowPlan(state);
        ShowSteps(state, animate);
    }

    void LeavePage()
    {
        CommitManual();
        goalPicker.Commit();
        store?.Keep();
        picker.IsOpen = adder.IsOpen = false;
    }

    // --- The level card ---

    Grid BuildLevel()
    {
        foreach (var (button, figure) in new[] { (editButton, PenFigure), (addButton, PlusFigure) })
        {
            button.SetResourceReference(StyleProperty, "SecondaryButton");
            button.MinHeight = 0;
            button.Width = button.Height = 32;
            button.Padding = default;
            button.Content = ProgressParts.Icon(figure, 15, Strong);
        }
        addButton.Margin = new Thickness(0, 0, 6, 0);
        addButton.Click += (_, _) => OpenAdd();
        editButton.Click += (_, _) => BeginEdit();
        levelNumber.Margin = new Thickness(0, -4, 0, -4);
        badge.Margin = new Thickness(0, 0, 12, 0);

        var head = Columns(GridLength.Auto, GridLength.Auto, Star, GridLength.Auto, GridLength.Auto, GridLength.Auto);
        head.Height = 52;
        Place(head, badge, 0);
        Place(head, levelNumber, 1);
        var chips = new ChipSlot((autoChip, autoText), (checkChip, checkText)) { Margin = new Thickness(8, 0, 8, 0) };
        Place(head, chips, 2);
        Place(head, addButton, 4);
        Place(head, editButton, 5);

        var fill = new StackPanel { Orientation = Orientation.Horizontal, RenderTransform = barScale, Children = { earlierBar, gainBar } };
        var bar = new Grid
        {
            Width = Inner, Height = BarHeight, Margin = new Thickness(0, 16, 0, 0), HorizontalAlignment = HorizontalAlignment.Left,
            Clip = new RectangleGeometry(new Rect(0, 0, Inner, BarHeight), BarHeight / 2, BarHeight / 2).Frozen(),
            Children = { new Border { Background = ProgressParts.Track }, fill },
        };
        var foot = Columns(Star, GridLength.Auto);
        foot.Margin = new Thickness(0, 9, 0, 0);
        Place(foot, xpText, 0);
        Place(foot, gainText, 1);
        return ProgressParts.Card(new StackPanel { Children = { head, bar, foot } }, CardPadding);
    }

    void ShowLevel(ProgressState state, bool animate)
    {
        badge.Visibility = state.Prestige > 0 ? Visibility.Visible : Visibility.Collapsed;
        badgeNumber.Text = Plain(state.Prestige);
        badgeNumber.FontSize = BadgeSize(badgeNumber.Text);
        levelNumber.Text = Plain(state.Level);
        AutomationProperties.SetName(badgeNumber, $"{WindowText.ProgressPrestige} {badgeNumber.Text}");
        AutomationProperties.SetName(levelNumber, $"{WindowText.ProgressLevel} {levelNumber.Text}");
        autoChip.Visibility = state.Unsure ? Visibility.Collapsed : Visibility.Visible;
        checkChip.Visibility = state.Unsure ? Visibility.Visible : Visibility.Collapsed;

        var top = state.Level >= XpRules.MaxLevel;
        addButton.Visibility = top ? Visibility.Collapsed : Visibility.Visible;
        double need = XpRules.Need(state.Level);
        var share = top ? 1 : Math.Clamp(state.Xp / need, 0, 1);
        var gained = top ? 0 : Math.Clamp(state.LastGain, 0, state.Xp) / need;
        var earlier = Inner * (share - gained);
        // A dark line of 2 parts the gain from what was there before.
        var gap = earlier > 0.5 && gained > 0 ? 2 : 0;
        earlierBar.Width = Math.Max(0, earlier);
        gainBar.Margin = new Thickness(gap, 0, 0, 0);
        gainBar.Width = Math.Max(0, Inner * gained - gap);
        Grow(barScale, ScaleTransform.ScaleXProperty, 0, 1, animate);

        xpText.Inlines.Clear();
        if (!top)
        {
            xpText.Inlines.Add(Part(ProgressParts.Number(state.Xp), 13, FontWeights.SemiBold));
            xpText.Inlines.Add(Part($" / {ProgressParts.Number((int)need)} {WindowText.ProgressXp}", 13, FontWeights.SemiBold, Faint));
        }
        gainText.Text = top || state.LastGain <= 0 ? "" : "+" + ProgressParts.Number(state.LastGain);
    }

    // --- The goal and the tokens ---

    Grid BuildGoal()
    {
        var pick = goalPicker.Row();
        pick.Margin = new Thickness(0, 7, 0, 0);

        var row = Columns(GridLength.Auto, Star, GridLength.Auto, Star, GridLength.Auto);
        // Both labels start on one line, whatever stands under them.
        var goal = Middle(goalLabel, pick);
        goal.VerticalAlignment = tokensPart.VerticalAlignment = VerticalAlignment.Top;
        goal.Margin = new Thickness(0, 4, 0, 0);
        Place(row, goal, 0);
        Place(row, new Border { Width = 1, Height = 44, Background = ProgressParts.Line }, 2);
        Place(row, tokensPart, 4);
        return ProgressParts.Card(row, CardPadding);
    }

    static StackPanel TokenRow(TokenKind kind, TextBlock number)
    {
        number.Margin = new Thickness(8, 0, 0, 0);
        // Both tokens stand on one middle line. Without a fill the gap between the token and its number has no tooltip.
        return new StackPanel
        {
            Orientation = Orientation.Horizontal, Height = 27, Margin = new Thickness(0, 3, 0, 0), Background = Brushes.Transparent,
            Children = { new Border { Width = 24, Child = new TokenIcon(kind, 20) }, number },
        };
    }

    void ShowGoal(ProgressState state)
    {
        goalPicker.Show();
        tokensNumber.Text = ProgressParts.Number(state.Tokens);
        eventNumber.Text = ProgressParts.Number(state.EventTokens);
        AutomationProperties.SetName(tokensNumber, $"{WindowText.ProgressTokens} {tokensNumber.Text}");
        AutomationProperties.SetName(eventNumber, $"{WindowText.ProgressEventTokens} {eventNumber.Text}");
        // Event tokens take the label's place: two kinds are told apart by their shapes.
        var events = state.EventTokens > 0;
        tokensLabel.Visibility = events ? Visibility.Collapsed : Visibility.Visible;
        eventRow.Visibility = events ? Visibility.Visible : Visibility.Collapsed;
        tokensPart.Margin = new Thickness(0, events ? 0 : 4, 0, 0);
    }

    // --- What the parts share ---

    static readonly GridLength Star = new(1, GridUnitType.Star);

    static Brush Strong => InkScale.Active.At(0xFF);
    static Brush Soft => InkScale.Active.At(0xB8);
    static Brush Faint => InkScale.Active.At(0x8C);

    static string Plain(int value) => value.ToString(CultureInfo.InvariantCulture);

    static void Caption(FrameworkElement control, string name)
    {
        AutomationProperties.SetName(control, name);
        control.ToolTip = name;
    }

    static void Place(Grid host, UIElement part, int column, int row = 0, int rows = 1)
    {
        Grid.SetColumn(part, column);
        Grid.SetRow(part, row);
        Grid.SetRowSpan(part, rows);
        host.Children.Add(part);
    }

    static Grid Columns(params GridLength[] widths)
    {
        var grid = new Grid();
        foreach (var width in widths) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        return grid;
    }

    static Grid Rows(params GridLength[] heights)
    {
        var grid = new Grid();
        foreach (var height in heights) grid.RowDefinitions.Add(new RowDefinition { Height = height });
        return grid;
    }

    static StackPanel Middle(params UIElement[] parts)
    {
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var part in parts) stack.Children.Add(part);
        return stack;
    }

    static StackPanel LabelHost() => new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

    /// <summary>A part that shrinks when it has less room than it needs.</summary>
    static Viewbox Shrink(UIElement part, HorizontalAlignment side = HorizontalAlignment.Left) => new()
    {
        Child = part, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = side, VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>A piece of a line of text; <paramref name="word"/>: in the language's own direction, else left to right.</summary>
    static System.Windows.Documents.Run Part(string text, double size, FontWeight weight, Brush? ink = null, bool word = false) => new(text)
    {
        FontSize = size, FontWeight = weight, Foreground = ink ?? Strong,
        FlowDirection = word && Strings.Current.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
    };

    static T Oswald<T>(T part) where T : FrameworkElement
    {
        part.SetResourceReference(System.Windows.Documents.TextElement.FontFamilyProperty, "SignFont");
        part.SetValue(System.Windows.Documents.TextElement.ForegroundProperty, ShieldInk);
        part.SetValue(System.Windows.Documents.TextElement.FontWeightProperty, FontWeights.SemiBold);
        part.VerticalAlignment = VerticalAlignment.Center;
        return part;
    }

    /// <summary>A trial's small photo in the look of the lists, without the dark sides the pictures have.</summary>
    static Border Thumb(string trial, double width, double height, int pixels)
    {
        var box = ProgressParts.Thumb("", width, height);
        if (Photo(trial, pixels, new Rect(0.08, 0.08, 0.84, 0.84)) is { } photo) box.Background = photo;
        return box;
    }

    /// <summary>The <paramref name="part"/> (in shares) of a trial's photo that fills a box, null when there is no photo.</summary>
    static ImageBrush? Photo(string trial, int pixels, Rect part, bool passing = false)
    {
        if (ProgressParts.PhotoBrush(trial, pixels, passing) is not { } whole) return null;
        var brush = whole.Clone();
        brush.Viewbox = part;
        return brush.Frozen();
    }

    static double BadgeSize(string number) => number.Length > 2 ? 16 : 21;

    /// <summary>The prestige shield, 46 x 52, around <paramref name="number"/>.</summary>
    static Grid Badge(FrameworkElement number, out Path edge)
    {
        edge = new Path { Data = ShieldFigure, Fill = ShieldFill, Stroke = ShieldEdge, StrokeThickness = 3, StrokeLineJoin = PenLineJoin.Round };
        number.Margin = new Thickness(0, 0, 0, 5);
        return new Grid { Width = 46, Height = 52, Children = { edge, number } };
    }

    static TextBlock ChipText(Brush ink) => ProgressParts.Text("", 12, FontWeights.SemiBold, ink);

    // The gap before a chip's word, and what the chip is besides the word: the icon, the padding, the edge.
    const double ChipWord = 6, ChipRest = 12 + 17 + 2;

    static Border Chip(Geometry figure, TextBlock text, Brush ink)
    {
        text.Margin = new Thickness(ChipWord, 0, 0, 0);
        return new Border
        {
            Height = 24, CornerRadius = new CornerRadius(12), Padding = new Thickness(8, 0, 9, 0), Background = ChipFill, BorderBrush = ChipEdge,
            BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center,
            Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { ProgressParts.Icon(figure, 12, ink), text } },
        };
    }

    /// <summary>
    /// The place of the level card's chips: a chip shrinks a little when it has less room than it needs; a word that would get too small to read
    /// leaves its icon alone (the word stays for a screen reader, the tooltip says it).
    /// </summary>
    sealed class ChipSlot : Decorator
    {
        const double Least = 0.78;

        readonly (Border Chip, TextBlock Word)[] chips;

        public ChipSlot(params (Border Chip, TextBlock Word)[] chips)
        {
            this.chips = chips;
            var both = new Grid();
            foreach (var (chip, _) in chips) both.Children.Add(chip);
            Child = Shrink(both, HorizontalAlignment.Right);
        }

        protected override Size MeasureOverride(Size room)
        {
            foreach (var (chip, word) in chips)
            {
                // Measured on a copy: a word changed here would ask for the next measure, and so on.
                var copy = ChipText(word.Foreground);
                copy.Text = word.Text;
                copy.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                var fits = (copy.DesiredSize.Width + ChipWord + ChipRest) * Least <= room.Width;
                word.Margin = new Thickness(fits ? ChipWord : 0, 0, 0, 0);
                word.Width = fits ? double.NaN : 0;
            }
            return base.MeasureOverride(room);
        }
    }

    /// <summary>Lets a transform go from one value to another once; without <paramref name="animate"/> it is there at once.</summary>
    static void Grow(Animatable target, DependencyProperty property, double from, double to, bool animate)
    {
        target.BeginAnimation(property, null);
        target.SetValue(property, to);
        if (!animate) return;
        target.BeginAnimation(property,
            new DoubleAnimation(from, to, GrowTime) { EasingFunction = Motion.OutCurve, FillBehavior = FillBehavior.Stop });
    }
}
