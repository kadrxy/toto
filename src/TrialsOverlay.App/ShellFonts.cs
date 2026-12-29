using System.Windows;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The shell's four font resources for a theme and a UI font (spec section 10): UiFont is the choice in both themes; Outlast keeps
/// its Special Elite titles and Courier Prime digits, Modern draws both in the choice; SignFont is Oswald in both. Only the shell's
/// own resources change: the island, the modifier panel and the application's resources (popups) keep their fonts;
/// a tooltip takes the shell's (<see cref="TipFace"/>).
/// </summary>
public static class ShellFonts
{
    /// <summary>Writes TitleFont, UiFont, MonoFont and SignFont for <paramref name="theme"/> and <paramref name="choice"/> into <paramref name="target"/>.</summary>
    public static void Apply(ResourceDictionary target, AppTheme theme, FontChoice choice)
    {
        var face = Art.ChoiceFont(choice);
        var outlast = theme == AppTheme.Outlast;
        target["UiFont"] = face;
        target["TitleFont"] = outlast ? Art.TitleFont : face;
        target["MonoFont"] = outlast ? Art.MonoFont : face;
        target["SignFont"] = Art.SignFont;
    }
}
