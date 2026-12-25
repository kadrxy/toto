using System.Windows;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The app's side of each pick on a shell's settings pages (<see cref="ShellSetup.Build"/> does the shell's own part first): apply the
/// pick outside the shell (the window, the island and the panel), keep it and save it, and return the save error or null.
/// <see cref="LayoutArea"/> is the game area in DIPs whose aspect the Düzen page's miniature takes. <see cref="Theme"/> keeps and saves the
/// theme only: the app replaces the shell after the click (<see cref="ShellSetup.Rebuild"/>). <see cref="KeyProbe"/> gives the hotkeys a
/// chord captured on Kısayollar is tried on, <see cref="PauseKeys"/> pauses the island's keys while one is captured (true) and ends it (false).
/// <see cref="Rivals"/>, <see cref="RivalPlace"/> and <see cref="RivalSize"/> are Düzen's rival panel.
/// <see cref="Background"/> keeps and saves Genel's background switch and shows or drops the tray icon. <see cref="Startup"/> keeps and saves
/// Genel's start with Windows switch and writes or removes the Run value (never in <c>--preview</c>); its answer is the save error, else the
/// Run value's. <see cref="Ambient"/> keeps and saves Tasarım's Ambiyans ışığı switch (the shell has shown or taken away its light).
/// </summary>
public sealed record ShellPicks(
    Func<DesignId, string?> Design,
    Func<IslandDesign, string?> IslandDesign,
    Func<string, string?> Language,
    Func<CursorChoice, string?> Cursor,
    Func<bool, string?> Island,
    Func<(double Width, double Height)> LayoutArea,
    Func<HudPlace, HudPlace, string?> Places,
    Func<bool, string?> Panel,
    Func<AppTheme, string?> Theme,
    Func<UiScale, string?> Scale,
    Func<FontChoice, string?> Font,
    Func<int, string?> IslandSize,
    Func<PanelShape, string?> PanelShape,
    Func<KeyBindings, string?> Keys,
    Func<IHotkeys> KeyProbe,
    Action<bool> PauseKeys,
    Func<bool, string?> Background,
    Func<bool, string?> Startup,
    Func<bool, string?> Ambient,
    Func<bool, string?> Rivals,
    Func<HudPlace, string?> RivalPlace,
    Func<int, string?> RivalSize);

/// <summary>
/// The one place a shell is built and bound, for the app and the render harness alike: the theme in the application's resources,
/// the shell, its fonts, the live design and every settings row on its saved value, each row's pick wired through
/// <see cref="ShellPicks"/>.
/// </summary>
public static class ShellSetup
{
    /// <summary>
    /// Installs <paramref name="settings"/>' theme in the application's resources (every view reads its StaticResources there), builds
    /// a shell with the theme's fonts for the UI font, shows the design and binds Tasarım, Genel, Düzen (its places and its sizes), the
    /// interface size row, the font row, the background and startup switches, Kısayollar (the three chords, the probe and the pause), the theme cards and
    /// the ambient switch in <paramref name="language"/>; the shell's ambient light is on or off as saved. Each pick does the shell's own part first (a
    /// design shows in Canlı durum, an island design in Düzen's miniature, a language or a font re-texts the shell, the ambient switch shows or takes away
    /// the light), then calls the app's pick, and
    /// hides every save-error line when that returns null: settings are saved whole, so a save that worked persisted every field.
    /// </summary>
    public static ShellView Build(AppSettings settings, string language, ShellPicks picks)
    {
        var app = Application.Current
            ?? throw new InvalidOperationException("ShellSetup.Build needs an Application: the theme goes into its resources.");
        AppThemes.Install(app.Resources, settings.Theme);
        var shell = new ShellView();
        ShellFonts.Apply(shell.Resources, settings.Theme, settings.Font);
        shell.UseAmbient(settings.Ambient);
        shell.Live.SetDesign(settings.Design);
        var view = shell.Settings;
        view.BindDesign(settings.Design, Pick(shell, picks.Design, shell.Live.SetDesign));
        view.BindIslandDesign(settings.IslandDesign, Pick(shell, picks.IslandDesign, view.SetLayoutDesign));
        view.BindGeneral(language, settings.Cursor, settings.Island,
            Pick(shell, picks.Language, id =>
            {
                UiLanguage.Use(id);
                shell.ApplyLanguage();
            }),
            Pick(shell, picks.Cursor), Pick(shell, picks.Island));
        view.BindLayout(settings.IslandAt, settings.PanelAt, settings.Panel, settings.IslandDesign, picks.LayoutArea,
            (island, panel) => Saved(shell, picks.Places(island, panel)), Pick(shell, picks.Panel));
        view.Layout.BindSizes(settings.IslandSize, PanelShape.Of(settings), Pick(shell, picks.IslandSize), Pick(shell, picks.PanelShape));
        view.Layout.BindRivals(settings.RivalAt, settings.Rivals, settings.RivalSize,
            Pick(shell, picks.RivalPlace), Pick(shell, picks.Rivals), Pick(shell, picks.RivalSize));
        view.BindScale(settings.Scale, Pick(shell, picks.Scale));
        // The shell's fonts are rewritten and the shell re-texted (the letter-spaced labels are rebuilt), so it looks as a shell built
        // with that font does; the island and the panel keep their own fonts.
        view.BindFont(settings.Font, Pick(shell, picks.Font, font =>
        {
            ShellFonts.Apply(shell.Resources, settings.Theme, font);
            shell.ApplyLanguage();
        }));
        // Genel's last two cards: Kapatınca arka planda çalışsın, then Windows açılınca başlasın.
        view.General.BindBackground(settings.Background, Pick(shell, picks.Background));
        view.General.BindStartup(settings.StartWithWindows, Pick(shell, picks.Startup));
        view.BindKeys(settings.BoundKeys, Pick(shell, picks.Keys), picks.KeyProbe, picks.PauseKeys);
        view.BindTheme(settings.Theme, Pick(shell, picks.Theme));
        view.BindAmbient(settings.Ambient, Pick(shell, picks.Ambient, shell.UseAmbient));
        return shell;
    }

    /// <summary>
    /// Gives <paramref name="to"/> what <paramref name="from"/> shows that no setting holds: first the ambient light of the photo its Canlı
    /// durum shows, at once (Ruling: no glow between a theme switch's two shells; the new Canlı durum's own photo follows at its first
    /// render), then the lock and its state, the extra rail item (moved: <paramref name="from"/> loses it), the update bar and whether the
    /// consent is due. A throw puts the extra item back in <paramref name="from"/> (and takes it out of <paramref name="to"/>) before it goes on.
    /// </summary>
    public static void Carry(ShellView from, ShellView to)
    {
        var (label, icon, page) = from.ExtraTab;
        var moved = false;
        try
        {
            to.Ambient.Show(from.Live.Photo, false);
            if (from.IsLocked) to.Lock(from.Access.State);
            if (label is not null)
            {
                // The page leaves the old host before the new one takes it (an element has one parent).
                from.SetExtraTab(null, null, null);
                moved = true;
                to.SetExtraTab(label, icon, page);
            }
            from.Update.CopyTo(to.Update);
            from.Consent.CopyTo(to.Consent);
            to.Live.ShowSummary(from.Live.Summary);
        }
        catch
        {
            if (moved)
            {
                try { to.SetExtraTab(null, null, null); } catch { }
                from.SetExtraTab(label, icon, page);
            }
            throw;
        }
    }

    /// <summary>
    /// Replaces <paramref name="old"/> with a shell built in <paramref name="settings"/>' theme (a theme pick): the image cache is
    /// emptied so the old shell's textures go with it, the new shell is built (<see cref="Build"/>) and bound to the window's data by
    /// <paramref name="bindData"/>, opens on Ayarlar &gt; Tasarım (behind the access view when <paramref name="old"/> is locked), takes over
    /// what <paramref name="old"/> showed (<see cref="Carry"/>) and, last, the old one lets go of the shared stores
    /// (<see cref="ShellView.Release"/>). The caller puts the new shell into the window. Anything before the release may throw: the new
    /// shell is then released (it may already follow the shared stores), <paramref name="old"/> is as it was and the exception goes on.
    /// A release never throws (each step runs on its own); a failure in the old shell's comes after the new shell is complete, so it is
    /// ignored (the switch happened).
    /// </summary>
    public static ShellView Rebuild(ShellView old, AppSettings settings, string language, ShellPicks picks, Action<ShellView> bindData)
    {
        Art.ClearImages();
        var next = Build(settings, language, picks);
        try
        {
            bindData(next);
            next.Settings.ShowPage(SettingsPage.Design);
            if (!old.IsLocked) next.ShowTab(ShellTab.Settings);
            Carry(old, next);
        }
        catch
        {
            next.Release();
            throw;
        }
        old.Release();
        return next;
    }

    /// <summary>
    /// <see cref="Rebuild"/> that does not throw: when it fails (the new shell, its binding or the takeover) the old shell stays in place
    /// and <paramref name="error"/> is the failure's message (null on success); the application's resources get the theme the old shell
    /// was built in back (<see cref="AppThemes.Active"/> before the call) and its Tasarım shows that theme's card picked again. The
    /// caller shows the error on the theme row (<see cref="DesignPage.ShowThemeError"/>) and puts its settings back to that theme.
    /// </summary>
    public static ShellView? TryRebuild(ShellView old, AppSettings settings, string language, ShellPicks picks, Action<ShellView> bindData, out string? error)
    {
        var shown = AppThemes.Active;
        try
        {
            var next = Rebuild(old, settings, language, picks, bindData);
            error = null;
            return next;
        }
        catch (Exception e)
        {
            if (Application.Current is { } app) AppThemes.Install(app.Resources, shown);
            old.Settings.Design.ShowPickedTheme(shown);
            error = Steps.Reason(e);
            return null;
        }
    }

    // A row's pick: the shell's own part (if any), then the app's.
    static Func<T, string?> Pick<T>(ShellView shell, Func<T, string?> app, Action<T>? own = null) => value =>
    {
        own?.Invoke(value);
        return Saved(shell, app(value));
    };

    // The app's answer to a pick, after every save-error line went down for a save that worked.
    static string? Saved(ShellView shell, string? error)
    {
        if (error is null) shell.Settings.ClearSaveErrors();
        return error;
    }
}
