using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// PROFILE-FIT: Ayarlar > Genel signed in, with the outlasttrialsstats profile row, in all ten languages and four states (empty, a 64-character
// link, the invalid error, the offline error), at the default 1184 x 720 window, on an Outlast shell and
// again on a Modern one (<state>-m). Writes only settings-profile-[m-]<lang>-<state>.png into the <outDir> it is given.

/// <summary>The profile row's scene and its fit checks.</summary>
static class ProfileChecks
{
    static readonly string[] States = { "empty", "long", "invalid", "offline" };

    const string Site = "https://outlasttrialsstats.com/";

    /// <summary>Draws every language in every state and prints one PROFILE-FIT line each; returns the number of BAD lines.</summary>
    public static int Run(string outDir, string localesFolder)
    {
        var bad = 0;
        Art.LocalesFolder = localesFolder;
        foreach (var theme in new[] { AppTheme.Outlast, AppTheme.Modern })
        {
            var m = theme == AppTheme.Modern ? "-m" : "";
            var file = theme == AppTheme.Modern ? "m-" : "";
            foreach (var language in Locales.All)
            {
                foreach (var state in States)
                {
                    UiLanguage.Use(language);
                    var shell = Shells.New(theme);
                    Scene(shell, state);
                    var size = new Size(ShellFrame.DesignWidth, ShellFrame.DesignHeight);
                    LayoutChecks.LayOut(shell, size);
                    File.WriteAllBytes(Path.Combine(outDir, $"settings-profile-{file}{language[..2]}-{state}.png"), Png(shell, size));
                    var problems = Check(shell, language, state);
                    Shells.LetGo();
                    if (problems.Count == 0)
                    {
                        Console.WriteLine($"PROFILE-FIT ok {state}{m} {language}");
                        continue;
                    }
                    bad++;
                    Console.WriteLine($"PROFILE-FIT BAD {state}{m} {language}: {string.Join("; ", problems)}");
                }
            }
        }
        // What runs next reads the Outlast theme.
        Shells.New();
        UiLanguage.Use(Locales.Turkish);
        return bad;
    }

    // Ayarlar on Genel, signed in, bound in memory (nothing is saved) as SettingsScene binds it (the interface size row on Otomatik, the
    // font row on Inter), with the row in the state.
    static void Scene(ShellView shell, string state)
    {
        shell.Settings.BindGeneral(Strings.Current.Language, CursorChoice.Game, false, _ => null, _ => null, _ => null);
        shell.Settings.BindScale(UiScale.Auto, _ => null);
        shell.Settings.BindFont(FontChoice.Inter, _ => null);
        shell.Settings.SetAccount("Kadrxy");
        shell.Settings.ShowPage(SettingsPage.General);
        shell.ShowTab(ShellTab.Settings);
        switch (state)
        {
            case "long":
                shell.Settings.ShowProfile(Site + "@" + new string('w', 64));
                break;
            case "invalid":
                shell.Settings.ShowProfile("outlasttrialsstats");
                shell.Settings.ShowProfileError(ProfileProblem.Invalid);
                break;
            case "offline":
                shell.Settings.ShowProfile(Site + "@Kadrxy");
                shell.Settings.ShowProfileError(ProfileProblem.Offline);
                break;
            default:
                shell.Settings.ShowProfile(null);
                break;
        }
    }

    static List<string> Check(ShellView shell, string language, string state)
    {
        var problems = new List<string>();
        var page = shell.Settings.General;
        T Named<T>(string name) where T : class => page.FindName(name) as T ?? throw new InvalidOperationException("no " + name + " on the Genel page");
        var card = Named<Border>("AccountCard");
        var box = Named<TextBox>("ProfileBox");
        var hint = Named<TextBlock>("ProfileHint");
        var save = Named<Button>("ProfileSaveButton");
        var clear = Named<Button>("ProfileClearButton");
        var error = Named<TextBlock>("ProfileError");

        // The page fits: the account card ends inside the area the page is given (the pages are not scrolled).
        var host = (FrameworkElement)VisualTreeHelper.GetParent(page);
        var cardBounds = Bounds(card, page);
        if (cardBounds.Bottom > host.ActualHeight + 0.5)
            problems.Add($"page too tall: card bottom {cardBounds.Bottom:0.#} of {host.ActualHeight:0.#}");

        // The field and both buttons are laid out, do not overlap and stay inside the card.
        var field = Ancestor<Border>(box);
        var fieldBounds = Bounds(field, page);
        var saveBounds = Bounds(save, page);
        var clearBounds = Bounds(clear, page);
        if (fieldBounds.Width < 120) problems.Add($"field only {fieldBounds.Width:0.#} wide");
        if (box.ActualWidth > field.ActualWidth + 0.5) problems.Add("the text box is wider than its frame");
        var ordered = new[] { fieldBounds, saveBounds, clearBounds }.OrderBy(r => r.Left).ToArray();
        for (var i = 1; i < ordered.Length; i++)
            if (ordered[i].Left < ordered[i - 1].Right - 0.5) problems.Add("field and buttons overlap");
        foreach (var (name, rect) in new[] { ("field", fieldBounds), ("save", saveBounds), ("clear", clearBounds) })
            if (rect.Left < cardBounds.Left - 0.5 || rect.Right > cardBounds.Right + 0.5 || rect.Top < cardBounds.Top - 0.5 || rect.Bottom > cardBounds.Bottom + 0.5)
                problems.Add(name + " leaves the card");
        if (Math.Abs(saveBounds.Top - clearBounds.Top) > 1) problems.Add("the buttons are not on one line");

        // The error line: shown exactly in the error states, whole (inside the card, one line, not wider than its box).
        var wantsError = state is "invalid" or "offline";
        if (wantsError != (error.Visibility == Visibility.Visible)) problems.Add("error line visibility");
        if (wantsError && error.Visibility == Visibility.Visible)
        {
            var errorBounds = Bounds(error, page);
            if (errorBounds.Left < cardBounds.Left - 0.5 || errorBounds.Right > cardBounds.Right + 0.5 || errorBounds.Bottom > cardBounds.Bottom + 0.5)
                problems.Add("the error leaves the card");
            if (error.ActualHeight > 1.6 * error.FontSize * 1.4) problems.Add($"the error takes {error.ActualHeight:0.#} px (more than one line)");
            if (error.Text.Length == 0) problems.Add("the error is empty");
        }

        // The hint shows only in the empty state, and the text of the language reads in its direction (ar-SA mirrored).
        if ((hint.Visibility == Visibility.Visible) != (state == "empty")) problems.Add("hint visibility");
        var want = Strings.Current.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        if (hint.FlowDirection != want || error.FlowDirection != want) problems.Add("text direction of the hint or the error is not " + want);
        if (language == "ar-SA" && want != FlowDirection.RightToLeft) problems.Add("ar-SA is not mirrored");
        if (string.IsNullOrWhiteSpace(WindowText.ProfileLabel) || WindowText.ProfileLabel == nameof(WindowText.ProfileLabel)) problems.Add("no label text");
        return problems;
    }

    // An element's rectangle in the coordinates of <ancestor>.
    static Rect Bounds(FrameworkElement element, FrameworkElement ancestor) =>
        element.TransformToAncestor(ancestor).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));

    static T Ancestor<T>(DependencyObject node) where T : DependencyObject
    {
        for (var current = VisualTreeHelper.GetParent(node); current is not null; current = VisualTreeHelper.GetParent(current))
            if (current is T found) return found;
        throw new InvalidOperationException("no " + typeof(T).Name + " above the node");
    }

    static byte[] Png(FrameworkElement root, Size size)
    {
        var bmp = new RenderTargetBitmap((int)Math.Round(size.Width * 2), (int)Math.Round(size.Height * 2), 192, 192, PixelFormats.Pbgra32);
        bmp.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
