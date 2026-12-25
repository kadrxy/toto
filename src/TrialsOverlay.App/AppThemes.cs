using System.Windows;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The two theme dictionaries, <c>Themes/Outlast.xaml</c> and <c>Themes/Modern.xaml</c>: the same keys, each the same type,
/// with each theme's values. The app installs one in its resources before it builds the shell, so every view's
/// <c>StaticResource</c> reads the active theme (no view merges a theme of its own).
/// </summary>
public static class AppThemes
{
    const string OutlastSource = "/TrialsOverlay;component/Themes/Outlast.xaml";
    const string ModernSource = "/TrialsOverlay;component/Themes/Modern.xaml";

    /// <summary>
    /// The theme last installed in the application's resources (<see cref="Install"/>). Before the first install it is
    /// <c>default(AppTheme)</c>, Modern, though no theme is installed yet.
    /// </summary>
    public static AppTheme Active { get; private set; }

    /// <summary>A new copy of <paramref name="theme"/>'s dictionary.</summary>
    public static ResourceDictionary Load(AppTheme theme) =>
        new() { Source = new Uri(theme == AppTheme.Outlast ? OutlastSource : ModernSource, UriKind.Relative) };

    /// <summary>
    /// Makes <paramref name="theme"/> the one theme dictionary in <paramref name="target"/>'s merged dictionaries: any theme
    /// dictionary installed there before is removed and a new copy of this one added. When it is already the one installed,
    /// it stays as it is.
    /// </summary>
    public static void Install(ResourceDictionary target, AppTheme theme)
    {
        var installed = target.MergedDictionaries.Where(d => ThemeOf(d) is not null).ToList();
        if (installed.Count != 1 || ThemeOf(installed[0]) != theme)
        {
            foreach (var old in installed) target.MergedDictionaries.Remove(old);
            target.MergedDictionaries.Add(Load(theme));
        }
        if (Application.Current is { } app && ReferenceEquals(app.Resources, target)) Active = theme;
    }

    // The theme a dictionary of Load is, or null for any other dictionary.
    static AppTheme? ThemeOf(ResourceDictionary dictionary) => dictionary.Source?.OriginalString switch
    {
        OutlastSource => AppTheme.Outlast,
        ModernSource => AppTheme.Modern,
        _ => null,
    };
}
