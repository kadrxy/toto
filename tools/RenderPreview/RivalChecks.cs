using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// RIVAL-CHECK: the rival panel (RivalPanel) by its own tree: one to four rivals, long, CJK and Arabic names, both roles and none, the ten
// languages, the nine anchors on three screens, the three default places and the size steps. Part of --panel (PanelChecks.Run calls it
// under its per-monitor scope and locales folder). Pictures: rivals-<tr|ar|long|none>.png, the panel at its default place on 1440p150.

/// <summary>The rival panel's checks.</summary>
static class RivalChecks
{
    static readonly (string Name, int Width, int Height, double Scale)[] Screens =
    {
        ("1440p150", 2560, 1440, 1.5), ("720p100", 1280, 720, 1.0), ("4k150", 3840, 2160, 1.5),
    };

    /// <summary>Runs every check (one RIVAL-CHECK line each); returns the number of BAD lines.</summary>
    public static int Run(string outDir)
    {
        var bad = 0;
        void Case(string name, Action check)
        {
            try
            {
                UiLanguage.Use(Locales.Turkish);
                check();
                Console.WriteLine("RIVAL-CHECK ok " + name);
            }
            catch (Exception e)
            {
                bad++;
                Console.WriteLine("RIVAL-CHECK BAD " + name + " " + e.Message);
            }
        }

        var names = new[] { "Player5", "Player6", "Player7", "Player8" };
        for (var n = 1; n <= names.Length; n++)
        {
            var count = n;
            Case("rivals-" + count, () => Rows(Model(names.Take(count).ToArray())));
        }
        Case("name-64", () => Rows(Model(new string('W', 64))));
        Case("name-cjk", () => Rows(Model("玩家玩家玩家玩家玩家玩家玩家玩家玩家玩家玩家玩家玩家玩家玩家玩家")));
        Case("name-arabic", () => Rows(Model("لاعب لاعب لاعب لاعب لاعب لاعب لاعب لاعب")));
        Case("name-width", () =>
        {
            var typeface = new Typeface(Art.MonoFont, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
            var width = new FormattedText(new string('0', 22), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface,
                RivalPanel.NameSize, Brushes.White, 1.0).Width;
            Need(Math.Abs(width - RivalPanel.NameWidth) <= 0.5, "22 zeros are " + width + " DIP, NameWidth is " + RivalPanel.NameWidth);
        });
        Case("role-reagent", () => Head(new RivalPanelModel(names, 2, HuntRole.Reagent), "2/2", WindowText.RoleReagent));
        Case("role-imposter", () => Head(new RivalPanelModel(names, 1, HuntRole.Imposter), "1/2", WindowText.RoleImposter));
        Case("role-none", () => Head(new RivalPanelModel(names, null, null)));
        foreach (var language in Locales.All)
            Case("language-" + language[..2], () =>
            {
                UiLanguage.Use(language);
                var model = new RivalPanelModel(names, 1, HuntRole.Imposter);
                Head(model, "1/2", WindowText.RoleImposter);
                var panel = Shown(model, 100);
                var want = Strings.Current.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
                Need(((Border)panel.Body).FlowDirection == want, "the plate flows " + ((Border)panel.Body).FlowDirection);
            });
        foreach (var screen in Screens)
            Case("anchors-" + screen.Name, () =>
            {
                var panel = Shown(Model(names), 100);
                var (width, height) = (screen.Width / screen.Scale, screen.Height / screen.Scale);
                foreach (var x in new[] { 0, 0.5, 1 })
                    foreach (var y in new[] { 0, 0.5, 1 })
                    {
                        var frame = Frame(screen, new HudPlace(x, y), panel.Body.DesiredSize);
                        Need(frame.Left >= HudFit.Edge - 1e-6 && frame.Top >= HudFit.Edge - 1e-6 && frame.Right <= width - HudFit.Edge + 1e-6
                            && frame.Bottom <= height - HudFit.Edge + 1e-6, "at (" + x + ", " + y + ") the window " + frame + " leaves the inset");
                    }
            });
        Case("defaults-720p100", Defaults);
        foreach (var size in AppSettings.Sizes)
            Case("size-" + size, () =>
            {
                var panel = Shown(Model(names), size);
                Need(panel.Scale == HudSize.Factor(size), "drawn at " + panel.Scale);
                Need(Math.Abs(panel.Body.DesiredSize.Width - panel.Natural.Width * panel.Scale) <= 2
                    && Math.Abs(panel.Body.DesiredSize.Height - panel.Natural.Height * panel.Scale) <= 2,
                    "the drawn size " + panel.Body.DesiredSize + " is not " + panel.Natural + " at " + panel.Scale);
            });
        Case("pictures", () =>
        {
            Picture(outDir, "rivals-tr", Model(names));
            Picture(outDir, "rivals-long", new RivalPanelModel(new[] { new string('W', 64), "玩家玩家玩家", "لاعب لاعب", "i" }, 2, HuntRole.Reagent));
            Picture(outDir, "rivals-none", new RivalPanelModel(names.Take(3).ToArray(), null, null));
            UiLanguage.Use(Locales.All.First(l => l.StartsWith("ar", StringComparison.Ordinal)));
            Picture(outDir, "rivals-ar", Model(names));
        });
        UiLanguage.Use(Locales.Turkish);
        return bad;
    }

    // The panel on a dark screen at the default place, as its window sits on 1440p150.
    static void Picture(string outDir, string name, RivalPanelModel model)
    {
        var screen = Screens[0];
        var panel = Shown(model, 100);
        var frame = Frame(screen, HudPlace.RivalDefault, panel.Body.DesiredSize);
        var host = new Grid { Width = screen.Width / screen.Scale, Height = screen.Height / screen.Scale, Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x2E, 0x33)) };
        host.Children.Add(new Border
        {
            Child = panel, Width = frame.Width, Height = frame.Height, Margin = new Thickness(frame.Left, frame.Top, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        });
        File.WriteAllBytes(Path.Combine(outDir, name + ".png"), PanelChecks.Bytes(host, screen.Scale));
        Console.WriteLine(name + ".png");
    }

    static void Need(bool ok, string problem)
    {
        if (!ok) throw new InvalidOperationException(problem);
    }

    static RivalPanelModel Model(params string[] names) => new(names, 1, HuntRole.Imposter);

    static RivalPanel Shown(RivalPanelModel model, int size)
    {
        var panel = new RivalPanel();
        Size? raised = null;
        panel.ExtentChanged += s => raised = s;
        panel.Show(model, size, new Size(1920, 1080));
        Need(raised == panel.Body.DesiredSize, "ExtentChanged gave " + raised + ", the body is " + panel.Body.DesiredSize);
        return panel;
    }

    static StackPanel Lines(RivalPanel panel) => (StackPanel)((Border)panel.Body).Child;

    // One row of 18 per name, in the given order, never wider than a name's room.
    static void Rows(RivalPanelModel model)
    {
        var panel = Shown(model, 100);
        var rows = Lines(panel).Children.OfType<TextBlock>().ToArray();
        Need(rows.Select(r => r.Text).SequenceEqual(model.Names), "the rows are " + string.Join(", ", rows.Select(r => r.Text)));
        foreach (var row in rows)
        {
            Need(Math.Abs(row.DesiredSize.Height - RivalPanel.RowHeight) <= 0.5, "a row is " + row.DesiredSize.Height + " tall");
            Need(row.DesiredSize.Width <= RivalPanel.NameWidth + 0.5 && row.TextTrimming == TextTrimming.CharacterEllipsis,
                "a name takes " + row.DesiredSize.Width);
            Need(row.FlowDirection == ModifierPanel.FlowOf(row.Text), "'" + row.Text + "' flows " + row.FlowDirection);
        }
    }

    // The head's texts: the team's title, then the round and the role's name when there are any.
    static void Head(RivalPanelModel model, params string[] right)
    {
        var panel = Shown(model, 100);
        var head = (DockPanel)Lines(panel).Children[0];
        var side = (StackPanel)head.Children[0];
        var title = (TextBlock)head.Children[1];
        Need(title.Text == WindowText.RivalTeam, "the head says '" + title.Text + "'");
        var texts = side.Children.OfType<TextBlock>().Select(t => t.Text).ToArray();
        Need(texts.SequenceEqual(right), "at its right: " + string.Join(", ", texts));
        Need(side.Children.OfType<Viewbox>().Count() == (model.Role is null ? 0 : 1), "the role icon is wrong");
    }

    static Rect Frame((string Name, int Width, int Height, double Scale) screen, HudPlace place, Size extent) =>
        OverlayWindow.FrameOf(new ScreenRect(0, 0, screen.Width, screen.Height), screen.Scale, place, extent);

    // The island, a three-row modifier panel and four rivals at their default places on 720p do not overlap.
    static void Defaults()
    {
        var screen = Screens[1];
        var area = new Size(screen.Width / screen.Scale, screen.Height / screen.Scale);
        var pill = new IslandPill();
        Size island = default;
        pill.ExtentChanged += s => island = s;
        pill.SetSize(1, IslandFit.Cap(area.Width, 1));
        pill.Show(PreviewData.IslandSample(), false);
        var modifiers = new ModifierPanel();
        modifiers.Show(PreviewData.PanelSample(), HudAnchor.Start, HudAnchor.End, new PanelShape(100, 2, PanelFlow.Rows), area);
        Need(modifiers.Arrangement!.Lines.Count == 3, "the modifier panel has " + modifiers.Arrangement.Lines.Count + " rows");
        var rivals = Shown(Model("Player5", "Player6", "Player7", "Player8"), 100);
        var frames = new[]
        {
            Frame(screen, HudPlace.IslandDefault, island),
            Frame(screen, HudPlace.PanelDefault, modifiers.Body.DesiredSize),
            Frame(screen, HudPlace.RivalDefault, rivals.Body.DesiredSize),
        };
        for (var i = 0; i < frames.Length; i++)
        {
            Need(frames[i].Width > 0 && frames[i].Height > 0, "an element has no size");
            for (var j = i + 1; j < frames.Length; j++)
                Need(!frames[i].IntersectsWith(frames[j]), frames[i] + " overlaps " + frames[j]);
        }
    }
}
