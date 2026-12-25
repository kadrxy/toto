using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using TrialsOverlay.App;
using TrialsOverlay.Core;
using Path = System.IO.Path;

// --memory art [assetsDir]: every picture is held once, at the size it is drawn. One line a case, ART-WIDTH ok|BAD <case>; exit 1 on BAD.
//   native: the grain asked for as it is is 1920 x 1080, and asked for at 5000 px it is the same object (an image is never made larger).
//   width: the grain at 300 px is 300 x 169 (+-1). key: each width asked again gives its own first object. missing: null, twice.
//   modern: a Modern shell through every tab and settings page, then every trial of the preview cycle (saved, unsaved, two quick keys):
//   nothing held is wider than 640 px, and nothing but the photos of the trials shown is wider than 256.
//   outlast: the same walk on designs 5, 6 and 7: after the pages no photo is wider than 200 px; after the trials the plate is held once
//   (design 7 may do without it) and 990 px wide, the grain at its own size by design 7's desk alone, and every other art at its one width.
//   miniatures: Tasarım opened under Outlast: three different pictures of 512 px, no LiveView under the cards, and the images held are
//   those held before.
//   miniature-page: after that visit designs 5, 6 and 7 with a trial draw no image at a miniature's width, in the page's size and larger
//   (design 7's desk goes across a larger page).
//   miniature-language: German draws three new pictures; back to Turkish while Genel shows draws none until Tasarım shows, then the first
//   ones again. miniature-font: another font draws three new ones (Dosya's has its own faces only).
//   drawn: every image is in a format WPF draws from (of any other it keeps a second copy); at 100 % none is held smaller than it is
//   drawn, in any of the walks. For the reader, ART-DRAWN <name> <px held> <px drawn at
//   100 %> <the scale in % up to which it is sharp>, for each art that is held smaller than its file.
// It writes no file and shows no window.

/// <summary>The checks of the pictures' decoded sizes and of Tasarım's miniatures.</summary>
static class ArtChecks
{
    // The app's widths (ArtWidths, internal to it).
    const int Plate = 990, Stamp = 174, Tile = 720, ListPhoto = 200, Icon = 128;
    static readonly DateTime Now = new(2026, 12, 23, 12, 0, 0);

    // The file's own width per art (a PNG's: 256 at most), and the widest each held image was drawn, in px at 100 %.
    static readonly Dictionary<string, int> Natives = new(StringComparer.Ordinal);
    static readonly Dictionary<(string Name, int Width), double> Drawn = new();
    static readonly SortedSet<string> Doubled = new(StringComparer.Ordinal);

    /// <summary>0 = every case holds, 1 = a BAD case or an exception.</summary>
    public static int Run(string assets)
    {
        var exit = 0;
        var thread = new Thread(() =>
        {
            try
            {
                exit = Cases(Path.GetFullPath(assets));
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                exit = 1;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return exit;
    }

    /// <summary>The picture's px in Pbgra32, empty for none.</summary>
    public static byte[] Pixels(ImageSource? picture)
    {
        if (picture is not BitmapSource source) return Array.Empty<byte>();
        var plain = new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0);
        var pixels = new byte[plain.PixelWidth * plain.PixelHeight * 4];
        plain.CopyPixels(pixels, plain.PixelWidth * 4, 0);
        return pixels;
    }

    static int Cases(string assets)
    {
        Shells.Start();
        Art.Folder = assets;
        Art.LocalesFolder = Path.Combine(MemoryChecks.RepoRoot(), "locales");
        UiLanguage.Use(Locales.Turkish);
        Art.Apply(Application.Current.Resources);
        var bad = 0;
        void Line(string name, Action check)
        {
            try
            {
                check();
                Console.WriteLine("ART-WIDTH ok " + name);
            }
            catch (Exception e)
            {
                bad++;
                Console.WriteLine("ART-WIDTH BAD " + name + " " + (e is InvalidOperationException ? e.Message : e.ToString()));
            }
            UiLanguage.Use(Locales.Turkish);
            Shells.LetGo();
        }
        Line("native", Native);
        Line("width", Width);
        Line("key", Key);
        Line("missing", Missing);
        Line("modern", Modern);
        Line("outlast", Outlast);
        Line("miniatures", Miniatures);
        Line("miniature-page", MiniaturePage);
        Line("miniature-language", MiniatureLanguage);
        Line("miniature-font", MiniatureFont);
        Line("drawn", DrawnWhole);
        return bad == 0 ? 0 : 1;
    }

    static void Native()
    {
        Art.ClearImages();
        var grain = Image(ArtNames.Grain, 0);
        Need(grain.PixelWidth == 1920 && grain.PixelHeight == 1080, "the grain is " + Size(grain));
        Need(ReferenceEquals(grain, Art.Image(ArtNames.Grain, 5000)), "the grain at 5000 px is another object");
        // The other way round: the larger ask comes first.
        Art.ClearImages();
        var large = Image(ArtNames.Grain, 5000);
        Need(large.PixelWidth == 1920 && ReferenceEquals(large, Art.Image(ArtNames.Grain)), "asked for at 5000 px first, the grain is " + Size(large) + " or held twice");
        Need(Art.Loaded.Count == 1, Art.Loaded.Count + " images are held for one");
    }

    static void Width()
    {
        Art.ClearImages();
        var small = Image(ArtNames.Grain, 300);
        Need(small.PixelWidth == 300 && small.PixelHeight is >= 168 and <= 170, "the grain at 300 px is " + Size(small));
        Need(Art.Loaded.SequenceEqual(new[] { (ArtNames.Grain, small.PixelWidth, small.PixelHeight) }), "held: " + List(Art.Loaded));
        // A sign keeps its cap: 256 px as it is, smaller when asked, never larger.
        var sign = DecoderCode.Symbols.Select(ArtNames.DecoderSymbol).First(name => File.Exists(Path.Combine(Art.Folder, "art", name + ".png")));
        Need(Image(sign, 0).PixelWidth == 256, sign + " is " + Size(Image(sign, 0)));
        Need(ReferenceEquals(Art.Image(sign, 512), Art.Image(sign)), sign + " at 512 px is another object");
    }

    static void Key()
    {
        Art.ClearImages();
        var widths = new[] { 0, 300, Tile };
        var first = widths.Select(width => Image(ArtNames.Grain, width)).ToList();
        for (var i = 0; i < widths.Length; i++)
            Need(ReferenceEquals(first[i], Art.Image(ArtNames.Grain, widths[i])), "the grain at " + widths[i] + " px, asked again, is another object");
        Need(first.Distinct().Count() == widths.Length, "two widths share an object");
        Need(Art.AskedImages.SequenceEqual(new[] { ArtNames.Grain }), "asked: " + string.Join(", ", Art.AskedImages));
        Need(Art.Loaded.Select(image => image.Width).SequenceEqual(new[] { 1920, Tile, 300 }), "held, the largest first: " + List(Art.Loaded));
    }

    static void Missing()
    {
        Art.ClearImages();
        for (var i = 0; i < 2; i++)
            Need(Art.Image("no_such_art") is null && Art.Image("no_such_art", 300) is null, "an art that is not there gives an image");
        Need(Art.Loaded.Count == 0, "held: " + List(Art.Loaded));
    }

    static void Modern()
    {
        var shell = Build(AppTheme.Modern, DesignId.Design5);
        Pages(shell);
        Trials(shell);
        var heroes = Heroes();
        Need(Art.Loaded.Any(image => heroes.Contains(image.Name)), "no trial showed its photo");
        NeedNone(Art.Loaded.Where(image => image.Width > 640 || (image.Width > 256 && !heroes.Contains(image.Name))), "too wide for Modern");
        NeedNone(Misfits(), "not at the art's width");
    }

    static void Outlast()
    {
        foreach (var design in new[] { DesignId.Design5, DesignId.Design6, DesignId.Design7 })
        {
            var shell = Build(AppTheme.Outlast, design);
            Pages(shell);
            var photos = Art.Loaded.Where(image => IsPhoto(image.Name)).ToList();
            Need(photos.Count > 0, design + ": İstatistik showed no photo");
            NeedNone(photos.Where(photo => photo.Width > ListPhoto), design + ": a list's photo is wider than " + ListPhoto + " px");
            Trials(shell);
            var plates = Art.Loaded.Where(image => image.Name == ArtNames.ListBackgroundDouble).ToList();
            Need(plates.Count == 1 || (plates.Count == 0 && design == DesignId.Design7), design + ": the plate is held " + plates.Count + " times: " + List(plates));
            NeedNone(plates.Where(plate => plate.Width != Plate), design + ": the plate is not " + Plate + " px wide");
            if (design != DesignId.Design7) NeedNone(Art.Loaded.Where(image => image.Name == ArtNames.Grain && image.Width > Tile), design + ": design 7's desk is held");
            NeedNone(Misfits(), design + ": not at the art's width");
        }
    }

    static void Miniatures()
    {
        var shell = OnTasarim(out var before);
        var page = shell.Settings.Design;
        var pictures = page.DesignPictures.OfType<BitmapSource>().ToList();
        Need(pictures.Count == 3, pictures.Count + " pictures in the cards");
        Need(pictures.All(picture => picture.PixelWidth == 512 && picture.IsFrozen), "the pictures are " + string.Join(", ", pictures.Select(Size)));
        NeedDifferent(pictures, pictures.Skip(1).Append(pictures[0]).ToList(), "two cards show the same picture");
        Need(!pictures.Any(IsBlank), "a picture is one plain colour");
        var live = VisualReading.Descendants(page).OfType<LiveView>().Count();
        Need(live == 0, live + " live views under the cards");
        var after = Art.Loaded;
        Need(after.SequenceEqual(before), "the visit left " + List(after.Except(before)) + " and took " + List(before.Except(after)));
        // The pictures are drawn once: another visit shows the same ones.
        shell.Settings.ShowPage(SettingsPage.General);
        shell.Settings.ShowPage(SettingsPage.Design);
        Need(page.DesignPictures.SequenceEqual(pictures), "a second visit drew the pictures again");
    }

    static void MiniaturePage()
    {
        var shell = OnTasarim(out _);
        shell.ShowTab(ShellTab.Live);
        foreach (var design in new[] { DesignId.Design5, DesignId.Design6, DesignId.Design7 })
        {
            shell.Live.SetDesign(design);
            foreach (var extra in new[] { 0.0, 300.0 })
            {
                ShowTrial(shell, PreviewData.Cycle(Now)[2]);
                Settle(shell, extra);
                var images = Images(shell).ToList();
                Need(images.Count > 0, design + " draws no image");
                var wrong = images.Where(image => !Fits(image.Name, image.Source.PixelWidth)).Select(image => image.Name + " " + image.Source.PixelWidth + " px").Distinct().ToList();
                Need(wrong.Count == 0, design + (extra > 0 ? " in a larger page" : "") + " draws " + string.Join(", ", wrong));
            }
        }
        NeedNone(Misfits(), "held");
    }

    static void MiniatureLanguage()
    {
        var shell = OnTasarim(out _);
        var page = shell.Settings.Design;
        var turkish = page.DesignPictures;
        UiLanguage.Use("de-DE");
        shell.ApplyLanguage();
        Settle(shell);
        var german = page.DesignPictures;
        NeedDifferent(turkish, german, "German left a picture as it was");
        // Picked on Genel, as a player picks it: drawn when Tasarım shows again.
        shell.Settings.ShowPage(SettingsPage.General);
        UiLanguage.Use(Locales.Turkish);
        shell.ApplyLanguage();
        Settle(shell);
        Need(page.DesignPictures.SequenceEqual(german), "a language picked on Genel drew the pictures nobody sees");
        shell.Settings.ShowPage(SettingsPage.Design);
        Settle(shell);
        var again = page.DesignPictures;
        Need(again.Count == 3 && again.Zip(turkish).All(pair => Pixels(pair.First).SequenceEqual(Pixels(pair.Second))), "back in Turkish the pictures are not the first ones");
    }

    static void MiniatureFont()
    {
        var shell = OnTasarim(out _);
        var before = shell.Settings.Design.DesignPictures;
        // As the font pick does it (ShellSetup.Build).
        ShellFonts.Apply(shell.Resources, AppTheme.Outlast, FontChoice.CourierPrime);
        shell.ApplyLanguage();
        Settle(shell);
        var after = shell.Settings.Design.DesignPictures;
        Need(before.Count == 3 && after.Count == 3 && !after.Intersect(before).Any(), "another font did not draw the three pictures again");
        // Dosya, the third card, writes everything in its own two typewriter faces: its new picture looks like the old one.
        for (var i = 0; i < 2; i++) Need(!Pixels(before[i]).SequenceEqual(Pixels(after[i])), "another font left a picture as it was (card " + (i + 1) + ")");
    }

    static void DrawnWhole()
    {
        Need(Drawn.Count > 0, "no walk drew an image");
        Need(Doubled.Count == 0, "WPF holds a second copy of " + string.Join(", ", Doubled));
        foreach (var ((name, width), drawn) in Drawn.Where(image => image.Key.Width < NativeWidth(image.Key.Name)).OrderBy(image => image.Key.Name, StringComparer.Ordinal))
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"ART-DRAWN {name} {width} px held {drawn:0} px drawn sharp up to {width / drawn * 100:0} %"));
        var soft = Drawn.Where(image => image.Key.Width < NativeWidth(image.Key.Name) && image.Value > image.Key.Width + 0.5).ToList();
        Need(soft.Count == 0, "soft at 100 %: " + string.Join(", ", soft.Select(image => image.Key.Name + " " + image.Key.Width + " px drawn " + Math.Ceiling(image.Value))));
    }

    // A shell as the app builds it (ShellSetup.Build, the preview's codes, contributors and drafts), with an empty image cache before it.
    static ShellView Build(AppTheme theme, DesignId design)
    {
        Art.ClearImages();
        var shell = ShellSetup.Build(new AppSettings(design, Theme: theme), Locales.Turkish, Shells.NullPicks);
        var store = PreviewData.CreateStore();
        store.SetCommunity(PreviewData.Community());
        Shells.PreviewBind(shell, store, PreviewData.CreateDrafts());
        return shell;
    }

    // An Outlast shell that showed Canlı durum with a trial and every settings page but Tasarım, then Tasarım; <before>: the images held
    // before that.
    static ShellView OnTasarim(out IReadOnlyList<(string Name, int Width, int Height)> before)
    {
        var shell = Build(AppTheme.Outlast, DesignId.Design5);
        ShowTrial(shell, PreviewData.Cycle(Now)[2]);
        Settle(shell);
        shell.Settings.ShowPage(SettingsPage.General);
        shell.ShowTab(ShellTab.Settings);
        foreach (var page in Enum.GetValues<SettingsPage>().Where(page => page != SettingsPage.Design))
        {
            shell.Settings.ShowPage(page);
            Settle(shell);
        }
        Need(shell.Settings.Design.DesignPictures.Count == 0, "the miniatures were drawn before Tasarım showed");
        before = Art.Loaded;
        shell.Settings.ShowPage(SettingsPage.Design);
        Settle(shell);
        return shell;
    }

    static void Pages(ShellView shell)
    {
        foreach (var tab in new[] { ShellTab.Stats, ShellTab.Notes, ShellTab.Settings })
        {
            shell.ShowTab(tab);
            Settle(shell);
            Note(shell);
        }
        foreach (var page in Enum.GetValues<SettingsPage>())
        {
            shell.Settings.ShowPage(page);
            Settle(shell);
            Note(shell);
        }
        shell.ShowTab(ShellTab.Live);
        Settle(shell);
    }

    // The lobby, then each trial of the preview cycle: a code of every type saved and unsaved, and the unsaved one after two quick keys.
    static void Trials(ShellView shell)
    {
        var lobby = PreviewData.At(Now, TimeSpan.Zero);
        shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, lobby), lobby, PreviewData.Network, Now, PreviewData.Last(null));
        Settle(shell);
        Note(shell);
        foreach (var trial in PreviewData.Cycle(Now))
        {
            ShowTrial(shell, trial);
            Settle(shell);
            Note(shell);
            foreach (var key in new[] { System.Windows.Input.Key.D1, System.Windows.Input.Key.D2 }) shell.Live.HandleQuickKey(key);
            Settle(shell);
            Note(shell);
        }
    }

    static void ShowTrial(ShellView shell, TrialState trial) =>
        shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, trial), trial, PreviewData.Network, Now);

    // The photos the walk's trials show in their hero.
    static HashSet<string> Heroes() => PreviewData.Cycle(Now).Select(trial => ArtNames.Photo(trial.TrialId!)).OfType<string>().ToHashSet(StringComparer.Ordinal);

    static void Settle(ShellView shell, double extra = 0)
    {
        shell.Width = ShellFrame.DesignWidth + extra;
        shell.Height = ShellFrame.DesignHeight + extra;
        void LayOut()
        {
            var size = new Size(shell.Width, shell.Height);
            shell.Measure(size);
            shell.Arrange(new Rect(size));
            shell.UpdateLayout();
        }
        LayOut();
        shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
        LayOut();
    }

    // The bundled images the shown elements draw, each with the width it is drawn at in the shell, in px at 100 %.
    static IEnumerable<(string Name, BitmapSource Source, double Width)> Images(ShellView shell)
    {
        foreach (var element in VisualReading.Descendants(shell).OfType<FrameworkElement>())
        {
            if (element.ActualWidth <= 0 || !VisualReading.Shown(element, shell)) continue;
            var drawn = new List<(ImageSource? Source, Stretch Stretch)>();
            void Add(Brush? brush)
            {
                if (brush is ImageBrush image) drawn.Add((image.ImageSource, image.Stretch));
            }
            if (element is Image picture) drawn.Add((picture.Source, picture.Stretch));
            Add((element as Border)?.Background);
            Add((element as Panel)?.Background);
            Add((element as Control)?.Background);
            Add((element as Shape)?.Fill);
            Add(element.OpacityMask);
            foreach (var (source, stretch) in drawn)
            {
                if (source is not BitmapSource image || Art.NameOf(image) is not { } name) continue;
                var toShell = element.TransformToAncestor(shell);
                var scale = (toShell.Transform(new Point(1, 0)) - toShell.Transform(new Point(0, 0))).Length;
                var byHeight = element.ActualHeight * image.PixelWidth / image.PixelHeight;
                var width = stretch switch
                {
                    Stretch.Uniform => Math.Min(element.ActualWidth, byHeight),
                    Stretch.UniformToFill => Math.Max(element.ActualWidth, byHeight),
                    _ => element.ActualWidth,
                };
                yield return (name, image, width * scale);
            }
        }
    }

    static void Note(ShellView shell)
    {
        foreach (var (name, source, width) in Images(shell))
        {
            if (source.Format != PixelFormats.Pbgra32 && source.Format != PixelFormats.Bgr32) Doubled.Add(name + " (" + source.Format + ")");
            Drawn[(name, source.PixelWidth)] = Math.Max(Drawn.GetValueOrDefault((name, source.PixelWidth)), width);
        }
    }

    static bool IsPhoto(string name) => name != ArtNames.PhotoFrame && name.StartsWith("photo_", StringComparison.Ordinal);

    // The width the app holds an art at when it is not the file's own.
    static int? Smaller(string name) => name switch
    {
        ArtNames.ListBackgroundDouble => Plate,
        ArtNames.LevekupStamp => Stamp,
        ArtNames.Grain => Tile,
        _ when IsPhoto(name) => ListPhoto,
        _ when name == ArtNames.AvatarGeneric || name.StartsWith("player_icon_", StringComparison.Ordinal) => Icon,
        _ => null,
    };

    // An art is held at its one width; a photo (the hero's) and the grain (design 7's desk) also as they are.
    static bool Fits(string name, int width) =>
        width == (Smaller(name) ?? NativeWidth(name)) || ((IsPhoto(name) || name == ArtNames.Grain) && width == NativeWidth(name));

    static IEnumerable<(string Name, int Width, int Height)> Misfits() => Art.Loaded.Where(image => !Fits(image.Name, image.Width));

    // Read from the file, not through Art: a check must not fill the cache it reads.
    static int NativeWidth(string name)
    {
        if (Natives.TryGetValue(name, out var known)) return known;
        var path = Path.Combine(Art.Folder, "art", name + ".webp");
        var png = !File.Exists(path);
        if (png) path = Path.Combine(Art.Folder, "art", name + ".png");
        using var stream = File.OpenRead(path);
        var width = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0].PixelWidth;
        return Natives[name] = png ? Math.Min(width, 256) : width;
    }

    static BitmapSource Image(string name, int width) =>
        Art.Image(name, width) as BitmapSource ?? throw new InvalidOperationException("no image " + name + " at " + width + " px");

    static bool IsBlank(BitmapSource picture)
    {
        var pixels = Pixels(picture);
        for (var i = 4; i < pixels.Length; i++)
            if (pixels[i] != pixels[i - 4]) return false;
        return true;
    }

    static void NeedDifferent(IReadOnlyList<ImageSource?> before, IReadOnlyList<ImageSource?> after, string message)
    {
        Need(before.Count == 3 && after.Count == 3, before.Count + " pictures, then " + after.Count);
        for (var i = 0; i < before.Count; i++)
            Need(!ReferenceEquals(before[i], after[i]) && !Pixels(before[i]).SequenceEqual(Pixels(after[i])), message + " (card " + (i + 1) + ")");
    }

    static void NeedNone(IEnumerable<(string Name, int Width, int Height)> images, string message)
    {
        var found = images.ToList();
        Need(found.Count == 0, message + ": " + List(found));
    }

    static string List(IEnumerable<(string Name, int Width, int Height)> images)
    {
        var text = string.Join(", ", images.Select(image => image.Name + " " + image.Width + "x" + image.Height));
        return text.Length == 0 ? "nothing" : text;
    }

    static string Size(BitmapSource image) => image.PixelWidth + "x" + image.PixelHeight;

    static void Need(bool holds, string message)
    {
        if (!holds) throw new InvalidOperationException(message);
    }
}
