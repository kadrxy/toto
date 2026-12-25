using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// AMBIENT-CHECK ok|BAD <name>: the Modern shell's ambient light (spec 2026-12-23, section 6; plan 2026-12-24-modern-live, Task 2). Every
// shell is a Modern Shells.New unless the line names another; the trial is PreviewData.Cycle(Clock.Started)[2] (RES_MT01, its photo) through
// PageScenes.ShowTrial, the lobby PageScenes.Lobby with PreviewData.Last("978978"); each shell laid out at 1184 x 720 (KeysChecks.LayOut).
//   no-effect: the layer and every element under it have no Effect and no OpacityMask (a trial shown).
//   no-automation: the light is invisible to UI Automation: neither the layer nor its picture creates a peer, and the shell's whole
//   automation tree (walked from its peer, with the rail's Canlı durum item as the control that the walk sees anything) reaches no element
//   under the layer; on the trial and again during a fade.
//   one-picture: the layer draws one Image and nothing else, Stretch.Fill, scaled linearly, its source 128 x 80 Bgr32 and frozen; the centres
//   of its outermost pixels lie on the edges of the shell's box; for a photo and for the glow.
//   lobby-glow: no photo; the picture is AmbientLight.ComposeGlow's.
//   trial-photo: the card's photo; the picture is Art.Ambient(photo) (the same instance), and that is AmbientLight.Compose of the photo's
//   Make picture, which the harness makes itself.
//   cached: Art.Ambient twice gives one instance; after Art.ClearImages another.
//   same-look-<picture>: four photos and the glow at 1184 x 720 and on the owner's maximized window (AMBIENT-LOOK <picture> <size>: the
//   largest and the mean difference): the shell differs from itself over the layers the light replaced (LayeredLight: the photo over the
//   shell with 12 % of its size beyond every edge, or the glow, under the shade) by at most 3 levels a channel. The light with no shell over
//   it is opaque to its last pixel; its own difference is printed for information (-alone): it is largest over a sharp crease of the photo's
//   picture, which another grid of 128 x 80 cannot follow exactly.
//   off-plain: UseAmbient(false) collapses the layer with no picture and the rail (32, 400) and the title bar (700, 18) draw the
//   window colour #060607 (within 1; the rail's pixel is lit while the light is on); UseAmbient(true) shows the photo again.
//   outlast-none: an Outlast shell showing the trial has the layer collapsed with no picture, AmbientShown false, also after UseAmbient(true).
//   no-photo-glow: a trial with no photo (AET_MT02) shows the glow; Show of a photo that is not in the assets shows the glow.
//   last-trial-view: the lobby glows; Son imtihanı gör shows that trial's photo; Geri the glow again.
//   pages-follow: the trial, then İstatistik and Ayarlar: the same picture stays.
//   The fade lines read what the layer shows at every frame of CompositionTarget.Rendering while the dispatcher's message loop runs (Pump).
//   fade-to-photo, fade-to-glow: Show(..., animate) starts from the picture shown before; every frame is the mix of the two at an ease-out
//   cubic of its time over AmbientLayer.FadeTime, 500 ms (within 1 level); it ends on the new picture itself and nothing of the layer is
//   left on CompositionTarget.Rendering (during the fade it is there: the control).
//   interrupted-fade: a second photo during that fade starts from the very mix on screen and ends on the second photo.
//   quick-changes: two photos in a row, with no frame between, end on the last; a change without animation, and EndFade, end a fade at once.
//   switch-off-ends-fade: UseAmbient(false) during a fade leaves no fade, no picture and nothing hooked.
//   switch-keeps-photo: an Outlast shell built by ShellSetup.Build (NullPicks, PreviewBind) showing the trial, rebuilt in Modern
//   (ShellSetup.Rebuild): the new shell's light is the trial's photo, one content layer.
//   rebuild-then-lobby: the same switch, then the new Canlı durum renders the lobby once: the glow, not the carried photo (LiveView raises
//   PhotoChanged at its first check).
//   maximized-<75|auto|ultra|portrait>: the trial on a maximized Modern shell (the owner's area at 75 % and Otomatik, the ultrawide and the
//   portrait area at Otomatik), laid out as PageChecks lays a maximized window out: the picture lies on the shell's box as one-picture says
//   and the shell looks as it did over the old layers (within 3 levels; ambient-maximized-<name>.png).
//   window-*: the layer in a real window (AmbientChecks.Window.cs).
//   card-<lang>: in ten languages a Modern shell from ShellSetup.Build on Ayarlar > Tasarım: the Ambiyans ışığı card shown under the theme row
//   and above the island heading, its label whole and the setting's text, the switch inside the card and clear of the label, the card inside
//   the settings view, the label flowing right to left in Arabic only and the switch left to right (settings-design-ambient-<tr|ar>.png).
//   card-outlast-hidden: an Outlast shell's Tasarım has no such card.
//   card-pick: a toggle off calls the pick once with false and the light goes at once; a pick answering "disk dolu" shows SaveFailed under
//   the card; ClearSaveErrors hides it.
//   card-bound-off: saved off, the switch is off and the layer collapsed and empty while a trial shows; no pick is called.
// Pictures: ambient-lobby.png, ambient-trial.png, ambient-off.png, ambient-maximized-<name>.png, settings-design-ambient-<tr|ar>.png. Writes
// only into the <outDir> it is given.

/// <summary>The ambient light's checks.</summary>
static partial class AmbientChecks
{
    const string Full = "disk dolu";
    // The most the light may differ from the layers it replaced, and its scaled copy from itself, in levels a channel.
    const int Levels = 3;

    /// <summary>Runs every check (one <c>AMBIENT-CHECK ok|BAD &lt;name&gt;</c> line each) and draws the pictures; returns the number of BAD lines.</summary>
    public static int Run(string outDir, string localesFolder)
    {
        var checks = new List<(string Name, Action Check)>
        {
            ("no-effect", NoEffect),
            ("no-automation", NoAutomation),
            ("one-picture", OnePicture),
            ("lobby-glow", () => LobbyGlow(outDir)),
            ("trial-photo", () => TrialPhoto(outDir)),
            ("cached", Cached),
            ("off-plain", () => OffPlain(outDir)),
            ("outlast-none", OutlastNone),
            ("no-photo-glow", NoPhotoGlow),
            ("last-trial-view", LastTrialView),
            ("pages-follow", PagesFollow),
            ("fade-to-photo", () => Fades(null, TrialPhotoName())),
            ("fade-to-glow", () => Fades(TrialPhotoName(), null)),
            ("interrupted-fade", InterruptedFade),
            ("quick-changes", QuickChanges),
            ("switch-off-ends-fade", SwitchOffEndsFade),
            ("switch-keeps-photo", SwitchKeepsPhoto),
            ("rebuild-then-lobby", RebuildThenLobby),
        };
        foreach (var picture in Pictures) checks.Add(("same-look-" + (picture ?? "glow"), () => SameLook(picture)));
        checks.AddRange(WindowChecks);
        foreach (var area in Areas) checks.Add(("maximized-" + area.Name, () => Maximized(outDir, area)));
        foreach (var language in Locales.All) checks.Add(("card-" + language[..2], () => Card(outDir, language)));
        checks.Add(("card-outlast-hidden", CardOutlastHidden));
        checks.Add(("card-pick", CardPick));
        checks.Add(("card-bound-off", CardBoundOff));

        var bad = 0;
        var previousLocales = Art.LocalesFolder;
        foreach (var (name, check) in checks)
        {
            Art.LocalesFolder = localesFolder;
            UiLanguage.Use(Locales.Turkish);
            try
            {
                check();
                Console.WriteLine("AMBIENT-CHECK ok " + name);
            }
            catch (Exception e)
            {
                bad++;
                Console.WriteLine("AMBIENT-CHECK BAD " + name + " " + (e is InvalidOperationException ? e.Message : e.GetType().Name + ": " + e.Message));
            }
            finally
            {
                // A check may build a shell in another theme (ShellSetup.Build installs it): the next one starts on Outlast again.
                UiLanguage.Use(Locales.Turkish);
                Shells.Start();
            }
        }
        Art.LocalesFolder = previousLocales;
        return bad;
    }

    // --- the checks ---

    static void NoEffect()
    {
        var shell = TrialShell();
        var layer = shell.Ambient;
        NeedPhoto(layer, TrialPhotoName(), "to read");
        foreach (var element in new DependencyObject[] { layer }.Concat(VisualReading.Descendants(layer)).OfType<UIElement>())
            Need(element.Effect is null && element.OpacityMask is null, element.GetType().Name + " has an Effect or an OpacityMask");
    }

    static void NoAutomation()
    {
        var shell = TrialShell();
        NoPeers(shell, "on the trial");
        shell.Ambient.Show(null, true);
        KeysChecks.LayOut(shell);
        Need(shell.Ambient.Fading, "no fade to walk");
        NoPeers(shell, "during a fade");
        shell.Ambient.EndFade();
    }

    // Neither the layer nor its picture creates an automation peer, and the walk of the shell's automation tree meets no element under
    // the layer; the walk must see the rail's Canlı durum item (the control that it reads anything).
    static void NoPeers(ShellView shell, string when)
    {
        var layer = shell.Ambient;
        Need(UIElementAutomationPeer.CreatePeerForElement(layer) is null, when + ": the layer has an automation peer");
        foreach (var child in VisualReading.Descendants(layer).OfType<UIElement>())
            Need(UIElementAutomationPeer.CreatePeerForElement(child) is null, when + ": the layer's " + child.GetType().Name + " has an automation peer");
        var root = UIElementAutomationPeer.CreatePeerForElement(shell) ?? throw new InvalidOperationException("the shell has no automation peer");
        var live = (UIElement)shell.FindName("TabLive");
        var (seen, rail) = (0, false);
        void Walk(AutomationPeer peer)
        {
            foreach (var child in peer.GetChildren() ?? new List<AutomationPeer>())
            {
                seen++;
                if (child is UIElementAutomationPeer { Owner: var owner })
                {
                    Need(!ReferenceEquals(owner, layer) && !layer.IsAncestorOf(owner),
                        when + ": the automation tree reaches " + owner.GetType().Name + " under the ambient layer");
                    rail |= ReferenceEquals(owner, live);
                }
                Walk(child);
            }
        }
        Walk(root);
        Need(rail && seen > 10, when + ": the walk saw " + seen + " peers and " + (rail ? "" : "not ") + "the rail's Canlı durum item");
    }

    static void OnePicture()
    {
        var shell = TrialShell();
        foreach (var photo in new[] { TrialPhotoName(), null })
        {
            shell.Ambient.Show(photo, false);
            KeysChecks.LayOut(shell);
            var what = photo ?? "the glow";
            var image = Picture(shell.Ambient);
            Need(VisualTreeHelper.GetChildrenCount(image) == 0, what + ": the picture has children");
            NeedEdges(shell, shell, what);
            Need(image.Stretch == Stretch.Fill, what + ": the picture stretches " + image.Stretch);
            Need(RenderOptions.GetBitmapScalingMode(image) == BitmapScalingMode.Linear, what + ": the picture scales " + RenderOptions.GetBitmapScalingMode(image));
            var source = image.Source as BitmapSource ?? throw new InvalidOperationException(what + ": no picture");
            Need(source.PixelWidth == 128 && source.PixelHeight == 80 && source.Format == PixelFormats.Bgr32 && source.IsFrozen,
                what + " is " + source.PixelWidth + " x " + source.PixelHeight + " " + source.Format + ", frozen " + source.IsFrozen);
        }
    }

    static void LobbyGlow(string outDir)
    {
        var shell = LobbyShell();
        var layer = shell.Ambient;
        Need(layer.Photo is null, "the lobby asks for the photo " + layer.Photo);
        NeedGlow(layer, "in the lobby");
        KeysChecks.Save(shell, outDir, "ambient-lobby");
    }

    static void TrialPhoto(string outDir)
    {
        var shell = TrialShell();
        var layer = shell.Ambient;
        var photo = TrialPhotoName();
        Need(layer.Photo == photo, "the light asks for " + Show(layer.Photo) + ", not the card's " + photo);
        NeedPhoto(layer, photo, "for the trial");
        var made = Bytes(LayeredLight.Made(photo));
        Need(made[3] == 255 && made[(79 * 128) * 4 + 3] is >= 114 and <= 116, "the photo's own picture is not Make's: alpha " + made[3] + " and " + made[(79 * 128) * 4 + 3]);
        Need(Shown(layer).SequenceEqual(AmbientLight.Compose(made)), "the picture is not AmbientLight.Compose of the photo's");
        KeysChecks.Save(shell, outDir, "ambient-trial");
    }

    static void Cached()
    {
        var photo = TrialPhotoName();
        var first = Art.Ambient(photo) ?? throw new InvalidOperationException("Art.Ambient(" + photo + ") is null");
        Need(ReferenceEquals(first, Art.Ambient(photo)), "a second Art.Ambient gives another instance");
        Art.ClearImages();
        var again = Art.Ambient(photo) ?? throw new InvalidOperationException("Art.Ambient(" + photo + ") is null after ClearImages");
        Need(!ReferenceEquals(first, again), "after ClearImages Art.Ambient gives the same instance");
    }

    static void OffPlain(string outDir)
    {
        var shell = TrialShell();
        var photo = TrialPhotoName();
        var lit = Pixels(shell);
        Need(!Plain(lit, 32, 400), "the rail at (32, 400) draws the window colour while the light is on: " + Pixel(lit, 32, 400));
        shell.UseAmbient(false);
        KeysChecks.LayOut(shell);
        NeedNone(shell, "off");
        var off = Pixels(shell);
        foreach (var (x, y, where) in new[] { (32, 400, "the rail"), (700, 18, "the title bar") })
            Need(Plain(off, x, y), "off: " + where + " at (" + x + ", " + y + ") draws " + Pixel(off, x, y) + ", not #060607");
        KeysChecks.Save(shell, outDir, "ambient-off");
        shell.UseAmbient(true);
        KeysChecks.LayOut(shell);
        Need(shell.Ambient.Visibility == Visibility.Visible && shell.AmbientShown, "on again: the layer is " + shell.Ambient.Visibility);
        NeedPhoto(shell.Ambient, photo, "on again");
    }

    static void OutlastNone()
    {
        var shell = Shells.New(AppTheme.Outlast);
        PageScenes.ShowTrial(shell, KnownTrial());
        KeysChecks.LayOut(shell);
        NeedNone(shell, "built");
        shell.UseAmbient(true);
        KeysChecks.LayOut(shell);
        NeedNone(shell, "after UseAmbient(true)");
    }

    static void NoPhotoGlow()
    {
        var shell = Shells.New(AppTheme.Modern);
        PageScenes.ShowTrial(shell, PreviewData.Trial("AET_MT02", "Normal", "396396", Clock.Started));
        KeysChecks.LayOut(shell);
        Need(shell.Live.Photo is null && shell.Ambient.Photo is null, "AET_MT02 asks for " + Show(shell.Ambient.Photo) + " (the card's " + Show(shell.Live.Photo) + ")");
        NeedGlow(shell.Ambient, "for AET_MT02");
        PageScenes.ShowTrial(shell, KnownTrial());
        KeysChecks.LayOut(shell);
        NeedPhoto(shell.Ambient, TrialPhotoName(), "for the trial after AET_MT02");
        shell.Ambient.Show("photo_missing", false);
        KeysChecks.LayOut(shell);
        Need(shell.Ambient.Photo == "photo_missing", "photo_missing: asks for " + Show(shell.Ambient.Photo));
        NeedGlow(shell.Ambient, "for photo_missing");
    }

    static void LastTrialView()
    {
        var shell = LobbyShell();
        NeedGlow(shell.Ambient, "in the lobby");
        Click(shell, WindowText.ShowLastTrial);
        KeysChecks.LayOut(shell);
        var photo = ArtNames.Photo(PreviewData.Last("978978").State.TrialId!) ?? throw new InvalidOperationException("the last trial has no photo");
        Need(shell.Live.Photo == photo && shell.Ambient.Photo == photo, "the last trial view asks for " + Show(shell.Ambient.Photo) + " (the card's "
            + Show(shell.Live.Photo) + "), not " + photo);
        NeedPhoto(shell.Ambient, photo, "in the last trial view");
        Click(shell, WindowText.Back);
        KeysChecks.LayOut(shell);
        Need(shell.Live.Photo is null && shell.Ambient.Photo is null, "after Geri the light asks for " + Show(shell.Ambient.Photo));
        NeedGlow(shell.Ambient, "after Geri");
    }

    static void PagesFollow()
    {
        var shell = TrialShell();
        NeedPhoto(shell.Ambient, TrialPhotoName(), "on Canlı durum");
        foreach (var tab in new[] { ShellTab.Stats, ShellTab.Settings })
        {
            shell.ShowTab(tab);
            KeysChecks.LayOut(shell);
            NeedPhoto(shell.Ambient, TrialPhotoName(), "on " + tab);
        }
    }

    // From the picture of <from> to the one of <to> (null: the glow), the whole fade read frame by frame.
    static void Fades(string? from, string? to)
    {
        Need(AmbientLayer.FadeTime == new Duration(TimeSpan.FromMilliseconds(500)), "FadeTime is " + AmbientLayer.FadeTime);
        var layer = TrialShell().Ambient;
        layer.Show(from, false);
        var (before, after) = (Shown(layer), Bytes(Light(to)));
        Need(Hooked(layer) == 0, "at rest the layer is on CompositionTarget.Rendering");
        NeedFade(before, after, Frames(layer, () =>
        {
            layer.Show(to, true);
            Need(layer.Fading && layer.Photo == to && Hooked(layer) == 1, "Show(" + Show(to) + ", animate) runs no fade");
            Need(Shown(layer).SequenceEqual(before), "right after Show the picture is not the one shown before");
        }), "the fade to " + (to ?? "the glow"));
        NeedEnded(layer, to, "after the fade");
    }

    static void InterruptedFade()
    {
        var layer = LobbyShell().Ambient;
        var (photo, other) = (TrialPhotoName(), OtherPhoto());
        layer.Show(photo, true);
        var (glow, first) = (Bytes(Art.AmbientGlow), Bytes(Light(photo)));
        // Some frames into the first fade, so its photo is partly shown when the second comes.
        Pump(() => !Shown(layer).SequenceEqual(glow), 2000);
        var shown = Shown(layer);
        Need(layer.Fading && !shown.SequenceEqual(glow) && !shown.SequenceEqual(first), "the first photo is not partly shown");
        NeedFade(shown, Bytes(Light(other)), Frames(layer, () =>
        {
            layer.Show(other, true);
            Need(layer.Fading && layer.Photo == other && Hooked(layer) == 1, "the second photo runs no fade, or one of its own beside the first");
            Need(Shown(layer).SequenceEqual(shown), "right after the second Show the picture is not the mix that was on screen");
        }), "the fade to the second photo");
        NeedEnded(layer, other, "after the second fade");
    }

    static void QuickChanges()
    {
        var layer = LobbyShell().Ambient;
        var (photo, other) = (TrialPhotoName(), OtherPhoto());
        layer.Show(photo, true);
        layer.Show(other, true);
        Need(layer.Fading && Hooked(layer) == 1, "two photos in a row: " + Hooked(layer) + " fades");
        Pump(() => !layer.Fading, 3000);
        NeedEnded(layer, other, "after two photos in a row");
        layer.Show(photo, true);
        layer.Show(null, false);
        NeedEnded(layer, null, "after a change without animation during a fade");
        layer.Show(photo, true);
        layer.EndFade();
        NeedEnded(layer, photo, "after EndFade");
        layer.Show(photo, true);
        Need(!layer.Fading, "the photo shown already fades again");
    }

    static void SwitchOffEndsFade()
    {
        var shell = LobbyShell();
        shell.Ambient.Show(TrialPhotoName(), true);
        Need(shell.Ambient.Fading, "no fade to switch off");
        shell.UseAmbient(false);
        NeedNone(shell, "off during a fade");
        Need(!shell.Ambient.Fading && Hooked(shell.Ambient) == 0, "off during a fade: it runs on");
    }

    static void SwitchKeepsPhoto()
    {
        var store = PreviewData.CreateStore();
        var drafts = PreviewData.CreateDrafts();
        var old = ShellSetup.Build(new AppSettings(DesignId.Design5, Theme: AppTheme.Outlast), Strings.Current.Language, Shells.NullPicks);
        Shells.PreviewBind(old, store, drafts);
        var state = KnownTrial();
        old.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, state), state, PreviewData.Network, Clock.Now);
        KeysChecks.LayOut(old);
        var next = ShellSetup.Rebuild(old, new AppSettings(DesignId.Design5, Theme: AppTheme.Modern), Strings.Current.Language, Shells.NullPicks,
            s => Shells.PreviewBind(s, store, drafts));
        KeysChecks.LayOut(next);
        var photo = TrialPhotoName();
        Need(next.Ambient.Photo == photo, "the new shell asks for " + Show(next.Ambient.Photo));
        NeedPhoto(next.Ambient, photo, "on the new shell");
    }

    static void RebuildThenLobby()
    {
        var store = PreviewData.CreateStore();
        var drafts = PreviewData.CreateDrafts();
        var old = ShellSetup.Build(new AppSettings(DesignId.Design5, Theme: AppTheme.Outlast), Strings.Current.Language, Shells.NullPicks);
        Shells.PreviewBind(old, store, drafts);
        var state = KnownTrial();
        old.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, state), state, PreviewData.Network, Clock.Now);
        KeysChecks.LayOut(old);
        var next = ShellSetup.Rebuild(old, new AppSettings(DesignId.Design5, Theme: AppTheme.Modern), Strings.Current.Language, Shells.NullPicks,
            s => Shells.PreviewBind(s, store, drafts));
        KeysChecks.LayOut(next);
        NeedPhoto(next.Ambient, TrialPhotoName(), "carried to the new shell");
        next.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive), null, null, Clock.Now, PreviewData.Last("978978"));
        KeysChecks.LayOut(next);
        Need(next.Live.Photo is null && next.Ambient.Photo is null, "after the new view's first render, a lobby: the light asks for " + Show(next.Ambient.Photo));
        NeedGlow(next.Ambient, "after the new view's first render, a lobby,");
    }

    // The maximized areas: the owner's (1706.67 x 912 DIP drawn at 144 DPI) at 75 % and Otomatik, the ultrawide and the portrait area at
    // Otomatik (96 DPI).
    static readonly (string Name, double Width, double Height, double Dpi, UiScale Choice)[] Areas =
    [
        ("75", 2560 / 1.5, 1368 / 1.5, 144, UiScale.Percent75),
        ("auto", 2560 / 1.5, 1368 / 1.5, 144, UiScale.Auto),
        ("ultra", 3440, 1392, 96, UiScale.Auto),
        ("portrait", 1080, 1872, 96, UiScale.Auto),
    ];

    // As PageChecks.Maximized and Draw lay a maximized window out: the frame for the area (no inset) through ShellFit.Maximize, the shell
    // in a top-aligned Uniform Viewbox on the theme's Bg.
    static (ShellView Shell, Grid Root) MaximizedShell((string Name, double Width, double Height, double Dpi, UiScale Choice) area)
    {
        var shell = Shells.New(AppTheme.Modern);
        ShellFit.Maximize(shell, ShellFrame.Maximized(new Edges(0, 0, 0, 0), area.Width, area.Height, area.Choice));
        PageScenes.ShowTrial(shell, KnownTrial());
        var root = new Grid { Background = (Brush)shell.FindResource("Bg") };
        root.Children.Add(new Viewbox { Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, Child = shell });
        return (shell, root);
    }

    static void Maximized(string outDir, (string Name, double Width, double Height, double Dpi, UiScale Choice) area)
    {
        var (shell, root) = MaximizedShell(area);
        var picture = Draw(root, area.Width, area.Height, area.Dpi);
        SavePng(picture, outDir, "ambient-maximized-" + area.Name);
        NeedEdges(shell, root, "maximized");
        NeedSame(picture, OverLayers(shell, TrialPhotoName(), () => Draw(root, area.Width, area.Height, area.Dpi)), TrialPhotoName() + " maximized-" + area.Name);
    }

    // The four photos and the glow (null) the light is compared with the old layers for: bright, dark, warm and cold ones.
    static readonly string?[] Pictures = { "photo_RES_MT01", "photo_FPI_MT01", "photo_TFW_MT01", "photo_ORI_MT01", null };

    static void SameLook(string? photo)
    {
        var name = photo ?? "glow";
        var shell = TrialShell();
        shell.Ambient.Show(photo, false);
        var (w, h) = (ShellFrame.DesignWidth, ShellFrame.DesignHeight);
        NeedSame(Draw(shell, w, h, 96), OverLayers(shell, photo, () => Draw(shell, w, h, 96)), name + " normal");
        Alone(photo, w, h, 96, name + " normal-alone");
        var area = Areas.Single(a => a.Name == "auto");
        var (wide, root) = MaximizedShell(area);
        wide.Ambient.Show(photo, false);
        NeedSame(Draw(root, area.Width, area.Height, area.Dpi), OverLayers(wide, photo, () => Draw(root, area.Width, area.Height, area.Dpi)), name + " maximized");
        Alone(photo, area.Width, area.Height, area.Dpi, name + " maximized-alone");
    }

    // The light with nothing over it, on nothing: opaque to its last pixel; its difference from the old layers on the window colour is printed.
    static void Alone(string? photo, double width, double height, double dpi, string what)
    {
        var layer = new AmbientLayer { Enabled = true };
        layer.Show(photo, false);
        var light = Draw(layer, width, height, dpi);
        NeedOpaque(light, what);
        Look(light, Draw(new Border { Background = (Brush)Application.Current.FindResource("Bg"), Child = new LayeredLight(photo) }, width, height, dpi), what);
    }

    // <draw> with the old layers of <photo> in the shell in place of its light.
    static BitmapSource OverLayers(ShellView shell, string? photo, Func<BitmapSource> draw)
    {
        var host = (Grid)VisualTreeHelper.GetParent(shell.Ambient);
        var old = new LayeredLight(photo);
        Grid.SetColumnSpan(old, 2);
        Grid.SetRowSpan(old, 2);
        host.Children.Insert(host.Children.IndexOf(shell.Ambient), old);
        shell.Ambient.Visibility = Visibility.Hidden;
        try
        {
            return draw();
        }
        finally
        {
            shell.Ambient.Visibility = Visibility.Visible;
            host.Children.Remove(old);
        }
    }

    static void Card(string outDir, string language)
    {
        UiLanguage.Use(language);
        var shell = ShellSetup.Build(new AppSettings(DesignId.Design5, Theme: AppTheme.Modern), language, Shells.NullPicks);
        var page = OnDesign(shell);
        var card = page.AmbientCard;
        Need(VisualReading.Shown(card, shell), "the card is not shown");
        var label = Part(page, "AmbientLabel");
        Need(label.Text == WindowText.AmbientSetting && !VisualReading.Trimmed(label), "the label '" + label.Text + "' is not the setting's text or is trimmed");
        var cardBox = VisualReading.Bounds(card, page);
        var themeRow = VisualReading.Bounds((FrameworkElement)page.FindName("ThemeCards"), page);
        var island = VisualReading.Bounds((FrameworkElement)page.FindName("IslandLabel"), page);
        Need(cardBox.Top >= themeRow.Bottom - 0.5 && cardBox.Bottom <= island.Top + 0.5,
            "the card " + cardBox + " is not between the theme row " + themeRow + " and the island heading " + island);
        var toggle = page.AmbientSwitch;
        KeysChecks.Inside(label, card, "the label '" + label.Text + "'");
        KeysChecks.Inside(toggle, card, "the switch");
        var labelBox = VisualReading.Bounds(label, card);
        var switchBox = VisualReading.Bounds(toggle, card);
        Need(labelBox.Right <= switchBox.Left + 0.5 || switchBox.Right <= labelBox.Left + 0.5, "the switch " + switchBox + " covers the label " + labelBox);
        KeysChecks.Inside(card, shell.Settings, "the card");
        var rightToLeft = language == "ar-SA";
        Need(label.FlowDirection == (rightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight), "the label flows " + label.FlowDirection);
        Need(toggle.FlowDirection == FlowDirection.LeftToRight, "the switch flows " + toggle.FlowDirection);
        Need(AutomationProperties.GetName(toggle) == WindowText.AmbientSetting, "the switch is named '" + AutomationProperties.GetName(toggle) + "'");
        if (language is Locales.Turkish or "ar-SA") KeysChecks.Save(shell, outDir, "settings-design-ambient-" + language[..2]);
    }

    static void CardOutlastHidden()
    {
        var shell = ShellSetup.Build(new AppSettings(DesignId.Design5, Theme: AppTheme.Outlast), Locales.Turkish, Shells.NullPicks);
        var page = OnDesign(shell);
        Need(page.AmbientCard.Visibility == Visibility.Collapsed && !VisualReading.Shown(page.AmbientCard, shell), "the Outlast shell shows the card");
    }

    static void CardPick()
    {
        var calls = new List<bool>();
        string? answer = null;
        var shell = ShellSetup.Build(new AppSettings(DesignId.Design5, Theme: AppTheme.Modern), Locales.Turkish,
            Shells.NullPicks with { Ambient = on => { calls.Add(on); return answer; } });
        PageScenes.ShowTrial(shell, KnownTrial());
        var page = OnDesign(shell);
        var toggle = page.AmbientSwitch;
        var error = Part(page, "AmbientError");
        Need(toggle.IsChecked == true && calls.Count == 0 && shell.AmbientShown, "bound on: the switch is " + toggle.IsChecked + ", picks " + Picks(calls));
        Toggle(toggle);
        Need(calls.SequenceEqual(new[] { false }), "a toggle off: picks " + Picks(calls));
        NeedNone(shell, "a toggle off");
        Need(error.Visibility == Visibility.Collapsed, "a pick that saved shows '" + error.Text + "'");
        answer = Full;
        Toggle(toggle);
        KeysChecks.LayOut(shell);
        Need(calls.SequenceEqual(new[] { false, true }) && shell.AmbientShown, "a toggle on: picks " + Picks(calls) + ", shown " + shell.AmbientShown);
        Need(error.Visibility == Visibility.Visible && error.Text == WindowText.SaveFailed(Full), "a failed save: the error line is " + error.Visibility + " '" + error.Text + "'");
        var cardBox = VisualReading.Bounds(page.AmbientCard, page);
        var errorBox = VisualReading.Bounds(error, page);
        Need(errorBox.Top >= cardBox.Bottom - 0.5, "the error line " + errorBox + " is not under the card " + cardBox);
        shell.Settings.ClearSaveErrors();
        Need(error.Visibility == Visibility.Collapsed, "ClearSaveErrors left '" + error.Text + "' up");
    }

    static void CardBoundOff()
    {
        var calls = new List<bool>();
        var shell = ShellSetup.Build(AppSettings.Default with { Ambient = false }, Locales.Turkish,
            Shells.NullPicks with { Ambient = on => { calls.Add(on); return null; } });
        PageScenes.ShowTrial(shell, KnownTrial());
        KeysChecks.LayOut(shell);
        Need(AppThemes.Active == AppTheme.Modern, "AppSettings.Default builds " + AppThemes.Active);
        NeedNone(shell, "saved off with a trial");
        var page = OnDesign(shell);
        Need(page.AmbientSwitch.IsChecked == false, "saved off: the switch is " + page.AmbientSwitch.IsChecked);
        Need(calls.Count == 0, "saved off: picks " + Picks(calls));
    }

    // --- helpers ---

    static TrialState KnownTrial() => PreviewData.Cycle(Clock.Started)[2];

    static string TrialPhotoName() => ArtNames.Photo(KnownTrial().TrialId!) ?? throw new InvalidOperationException("the trial has no photo");

    static string OtherPhoto()
    {
        var other = ArtNames.Photo("FPI_MT01") ?? throw new InvalidOperationException("FPI_MT01 has no photo");
        Need(Art.Ambient(other) is not null, other + " is not in the assets");
        return other;
    }

    static ShellView TrialShell()
    {
        var shell = Shells.New(AppTheme.Modern);
        PageScenes.ShowTrial(shell, KnownTrial());
        KeysChecks.LayOut(shell);
        return shell;
    }

    static ShellView LobbyShell()
    {
        var shell = Shells.New(AppTheme.Modern);
        PageScenes.Lobby(shell, PreviewData.Last("978978"));
        KeysChecks.LayOut(shell);
        return shell;
    }

    // Ayarlar > Tasarım shown and laid out.
    static DesignPage OnDesign(ShellView shell)
    {
        shell.Settings.ShowPage(SettingsPage.Design);
        shell.ShowTab(ShellTab.Settings);
        KeysChecks.LayOut(shell);
        return shell.Settings.Design;
    }

    // What the layer draws: its one child, an Image.
    static Image Picture(AmbientLayer layer)
    {
        var count = VisualTreeHelper.GetChildrenCount(layer);
        var child = count == 1 ? VisualTreeHelper.GetChild(layer, 0) : null;
        return child as Image ?? throw new InvalidOperationException("the layer draws " + count + " children, not one Image (" + (child?.GetType().Name ?? "none") + ")");
    }

    // The small picture lies on the shell's box with the centres of its outermost pixels on the edges: half a pixel of it beyond each.
    static void NeedEdges(ShellView shell, Visual root, string what)
    {
        var (box, of) = (VisualReading.Bounds(Picture(shell.Ambient), root), VisualReading.Bounds(shell, root));
        var (x, y) = (of.Width / 127, of.Height / 79);
        bool At(double a, double b) => Math.Abs(a - b) < 0.01;
        Need(At(box.Left, of.Left - x / 2) && At(box.Top, of.Top - y / 2) && At(box.Right, of.Right + x / 2) && At(box.Bottom, of.Bottom + y / 2),
            what + ": the picture's box is " + box + " on the shell's " + of);
    }

    // The picture the layer shows now, 4 bytes a pixel.
    static byte[] Shown(AmbientLayer layer) => Bytes(Picture(layer).Source as BitmapSource ?? throw new InvalidOperationException("the layer shows no picture"));

    static byte[] Bytes(BitmapSource picture)
    {
        var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
        picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
        return pixels;
    }

    // The light's picture of <photo>, null: the glow.
    static BitmapSource Light(string? photo) =>
        photo is null ? Art.AmbientGlow : Art.Ambient(photo) ?? throw new InvalidOperationException("Art.Ambient(" + photo + ") is null");

    static void NeedGlow(AmbientLayer layer, string when) =>
        Need(Shown(layer).SequenceEqual(AmbientLight.ComposeGlow()), when + " the light is not the glow");

    // The layer shows Art.Ambient(photo), that very instance.
    static void NeedPhoto(AmbientLayer layer, string photo, string when) =>
        Need(ReferenceEquals(Picture(layer).Source, Light(photo)), when + " the light is " + (Picture(layer).Source?.ToString() ?? "nothing") + ", not Art.Ambient(" + photo + ")");

    // No light: the layer collapsed, its picture gone.
    static void NeedNone(ShellView shell, string when) =>
        Need(shell.Ambient.Visibility == Visibility.Collapsed && Picture(shell.Ambient).Source is null && !shell.AmbientShown,
            when + ": the layer is " + shell.Ambient.Visibility + ", shown " + shell.AmbientShown + ", its picture " + (Picture(shell.Ambient).Source?.ToString() ?? "gone"));

    // The fade is over: the picture of <photo> (null: the glow) itself, nothing hooked.
    static void NeedEnded(AmbientLayer layer, string? photo, string when)
    {
        Need(!layer.Fading, when + ": still fading");
        Need(Hooked(layer) == 0, when + ": the layer is still on CompositionTarget.Rendering");
        Need(ReferenceEquals(Picture(layer).Source, Light(photo)), when + ": the light is not the picture of " + (photo ?? "the glow"));
    }

    // How many handlers of <layer> (its own methods or ones that close over it) CompositionTarget.Rendering holds on this thread, read from
    // WPF's MediaContext: the event has no public count.
    static int Hooked(AmbientLayer layer) => Hooks().Count(hook => ReferenceEquals(hook.Target, layer)
        || hook.Target is { } target && target.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Any(f => ReferenceEquals(f.GetValue(target), layer)));

    static Delegate[] Hooks()
    {
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
        var media = typeof(CompositionTarget).Assembly.GetType("System.Windows.Media.MediaContext", true)!;
        var context = media.GetMethod("From", hidden, new[] { typeof(Dispatcher) })!.Invoke(null, new object[] { Dispatcher.CurrentDispatcher });
        var rendering = media.GetFields(hidden).Single(f => f.FieldType == typeof(EventHandler) && f.Name.Contains("rendering", StringComparison.OrdinalIgnoreCase));
        return (rendering.GetValue(context) as Delegate)?.GetInvocationList() ?? Array.Empty<Delegate>();
    }

    // The frames of the fade <start> begins: each rendering time and the picture shown then, up to the first one after its end.
    static List<(TimeSpan At, byte[] Shown)> Frames(AmbientLayer layer, Action start)
    {
        start();
        var frames = new List<(TimeSpan At, byte[] Shown)>();
        // Hooked after the layer's own handler, so it reads the frame's picture. The frame that ends the fade is the last one read: on a
        // busy machine more frames come before the pump looks again, and they can already show the copy at rest (window-*), another size.
        var ended = false;
        EventHandler note = (_, e) =>
        {
            if (ended) return;
            var at = ((RenderingEventArgs)e).RenderingTime;
            if (frames.Count == 0 || frames[^1].At != at) frames.Add((at, Shown(layer)));
            ended = !layer.Fading;
        };
        CompositionTarget.Rendering += note;
        try
        {
            Pump(() => !layer.Fading, 3000);
        }
        finally
        {
            CompositionTarget.Rendering -= note;
        }
        return frames;
    }

    // Every frame is the mix of the two pictures at 1 - (1 - p)^3, p the frame's time since the first one over 500 ms (within 1 level); the
    // last one comes at the end of that time and is <to> itself.
    static void NeedFade(byte[] from, byte[] to, List<(TimeSpan At, byte[] Shown)> frames, string what)
    {
        Need(frames.Count >= 5, what + " has " + frames.Count + " frames");
        foreach (var (at, shown) in frames)
        {
            var p = Math.Min(1, (at - frames[0].At).TotalMilliseconds / 500);
            var eased = 1 - Math.Pow(1 - p, 3);
            var off = Enumerable.Range(0, shown.Length).Where(i => i % 4 != 3).Max(i => Math.Abs(shown[i] - (from[i] + (to[i] - from[i]) * eased)));
            Need(off <= 1, FormattableString.Invariant($"{what}: {(at - frames[0].At).TotalMilliseconds:0} ms in, the picture is {off:0.0} levels off the mix at {eased:0.000}"));
        }
        var last = (frames[^1].At - frames[0].At).TotalMilliseconds;
        Need(last >= 500 && (frames[^2].At - frames[0].At).TotalMilliseconds < 500, what + " ends " + last + " ms in, not at its first frame past 500 ms");
        Need(frames[^1].Shown.SequenceEqual(to), what + " does not end on the new picture");
    }

    // Runs the dispatcher's message loop in 10 ms frames until <done> or <limit> ms: a frame of CompositionTarget.Rendering comes from a
    // message, also offscreen.
    static void Pump(Func<bool> done, int limit = 500)
    {
        var watch = Stopwatch.StartNew();
        while (!done() && watch.ElapsedMilliseconds < limit)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(10), DispatcherPriority.Background, (_, _) => frame.Continue = false, Dispatcher.CurrentDispatcher);
            timer.Start();
            Dispatcher.PushFrame(frame);
            timer.Stop();
        }
    }

    // <root> laid out at <width> x <height> and drawn at <dpi>, on nothing.
    static BitmapSource Draw(FrameworkElement root, double width, double height, double dpi)
    {
        var size = new Size(width, height);
        root.Measure(size);
        root.Arrange(new Rect(size));
        root.UpdateLayout();
        root.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
        var bmp = new RenderTargetBitmap((int)Math.Round(width * dpi / 96), (int)Math.Round(height * dpi / 96), dpi, dpi, PixelFormats.Pbgra32);
        bmp.Render(root);
        return bmp;
    }

    // At most Levels levels a channel between the two.
    static void NeedSame(BitmapSource now, BitmapSource before, string what)
    {
        var worst = Look(now, before, what);
        Need(worst <= Levels, what + ": " + worst + " levels off, more than " + Levels);
    }

    // Prints the largest and the mean difference of the two; the largest.
    static int Look(BitmapSource now, BitmapSource before, string what)
    {
        Need(now.PixelWidth == before.PixelWidth && now.PixelHeight == before.PixelHeight, what + ": two sizes");
        var (a, b) = (Bytes(now), Bytes(before));
        var (worst, at, sum) = (0, 0, 0L);
        for (var i = 0; i < a.Length; i++)
        {
            var off = Math.Abs(a[i] - b[i]);
            sum += off;
            if (off > worst) (worst, at) = (off, i);
        }
        var (x, y) = (at / 4 % now.PixelWidth, at / 4 / now.PixelWidth);
        Console.WriteLine(FormattableString.Invariant($"AMBIENT-LOOK {what} max {worst} at ({x}, {y}) mean {sum / (double)a.Length:0.00}"));
        return worst;
    }

    static void NeedOpaque(BitmapSource picture, string what)
    {
        var pixels = Bytes(picture);
        for (var i = 3; i < pixels.Length; i += 4)
            Need(pixels[i] == 255, what + ": the pixel (" + i / 4 % picture.PixelWidth + ", " + i / 4 / picture.PixelWidth + ") of "
                + picture.PixelWidth + " x " + picture.PixelHeight + " has alpha " + pixels[i]);
    }

    static TextBlock Part(DesignPage page, string name) =>
        page.FindName(name) as TextBlock ?? throw new InvalidOperationException("the Tasarım page has no " + name);

    // A button the live view placed, by its accessible name (the logical tree), clicked.
    static void Click(ShellView shell, string name)
    {
        static Button? Find(DependencyObject node, string name)
        {
            if (node is Button button && AutomationProperties.GetName(button) == name) return button;
            foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
                if (Find(child, name) is { } found) return found;
            return null;
        }
        var target = Find(shell, name) ?? throw new InvalidOperationException("no placed button named " + name);
        target.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }

    // What a mouse click does: the button's own click handling toggles the switch and raises Click.
    static void Toggle(ToggleButton toggle) =>
        typeof(ButtonBase).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(toggle, null);

    // The shell drawn at 96 DPI (one DIP is one pixel).
    static byte[] Pixels(ShellView shell)
    {
        KeysChecks.LayOut(shell);
        var bmp = new RenderTargetBitmap((int)ShellFrame.DesignWidth, (int)ShellFrame.DesignHeight, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(shell);
        var pixels = new byte[bmp.PixelWidth * bmp.PixelHeight * 4];
        bmp.CopyPixels(pixels, bmp.PixelWidth * 4, 0);
        return pixels;
    }

    static (int R, int G, int B) Pixel(byte[] pixels, int x, int y)
    {
        var i = (y * (int)ShellFrame.DesignWidth + x) * 4;
        return (pixels[i + 2], pixels[i + 1], pixels[i]);
    }

    // The window colour #060607 within one level per channel.
    static bool Plain(byte[] pixels, int x, int y)
    {
        var (r, g, b) = Pixel(pixels, x, y);
        return Math.Abs(r - 6) <= 1 && Math.Abs(g - 6) <= 1 && Math.Abs(b - 7) <= 1;
    }

    static void SavePng(BitmapSource bmp, string outDir, string name)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using (var stream = File.Create(System.IO.Path.Combine(outDir, name + ".png"))) encoder.Save(stream);
        Console.WriteLine(name + ".png");
    }

    static string Show(string? text) => text is null ? "nothing" : text;

    static string Picks(List<bool> picks) => "[" + string.Join(", ", picks) + "]";

    static void Need(bool ok, string message) => KeysChecks.Need(ok, message);

    /// <summary>
    /// The light as it was drawn until 2026-12-25 (the look the composed picture must keep): the photo's 128 x 80 picture stretched over the
    /// shell and 12 % of its size beyond every edge, or the glow, under a full-size shade.
    /// </summary>
    sealed class LayeredLight : Grid
    {
        static Color Colour(string hex) => (Color)ColorConverter.ConvertFromString(hex);

        public LayeredLight(string? photo)
        {
            ClipToBounds = true;
            if (photo is null)
                Children.Add(new Rectangle
                {
                    Fill = new RadialGradientBrush(Colour("#FF3D0B0C"), Colour("#003D0B0C")) { Center = new Point(0.3, 0.35), GradientOrigin = new Point(0.3, 0.35), RadiusX = 0.7, RadiusY = 0.7 },
                });
            else
            {
                var image = new Image { Source = Made(photo), Stretch = Stretch.Fill, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1.24, 1.24) };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.Linear);
                Children.Add(image);
            }
            var stops = new GradientStopCollection { new(Colour("#00060607"), 0), new(Colour("#40060607"), 0.65), new(Colour("#B3060607"), 1) };
            Children.Add(new Rectangle { Fill = new RadialGradientBrush(stops) { Center = new Point(0.5, 0.2), GradientOrigin = new Point(0.5, 0.2), RadiusX = 1.3, RadiusY = 1 } });
        }

        /// <summary>AmbientLight.Make's picture of the photo, decoded 64 px wide.</summary>
        public static BitmapSource Made(string photo)
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 64;
            bmp.UriSource = new Uri(System.IO.Path.Combine(Art.Folder, "art", photo + ".webp"));
            bmp.EndInit();
            var bgra = new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
            return BitmapSource.Create(AmbientLight.Width, AmbientLight.Height, 96, 96, PixelFormats.Pbgra32, null,
                AmbientLight.Make(Bytes(bgra), bgra.PixelWidth, bgra.PixelHeight), AmbientLight.Width * 4);
        }
    }
}
