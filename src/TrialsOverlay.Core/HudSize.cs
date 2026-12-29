using System.Globalization;

namespace TrialsOverlay.Core;

/// <summary>The island's and the panel's size steps (spec 2026-12-23-ui-redesign-design.md, section 11): percentages of the 100 % design.</summary>
public static class HudSize
{
    /// <summary>The default size, in percent.</summary>
    public const int Default = 100;

    /// <summary>A piece that hides nothing of the game behind it lets nothing through, in percent.</summary>
    public const int Opaque = 100;

    /// <summary>The opacity steps, in percent.</summary>
    public static IReadOnlyList<int> Opacities { get; } = Array.AsReadOnly([40, 55, 70, 85, 100]);

    public static bool IsOpacity(int percent) => Opacities.Contains(percent);

    /// <summary>The scale factor of a size step (50 gives 0.5); anything that is not one of <see cref="AppSettings.Sizes"/> gives 1.</summary>
    public static double Factor(int percent) => AppSettings.IsSize(percent) ? percent / 100.0 : 1;

    /// <summary>The step as the culture writes a percentage (<c>%50</c>, <c>150%</c>), without format characters.</summary>
    public static string Text(int percent, CultureInfo culture) =>
        Locales.WithoutFormatCharacters((percent / 100.0).ToString("P0", culture));
}

/// <summary>How the modifier panel is shaped: its size step, how many modifiers sit in a line and which way it fills.</summary>
public sealed record PanelShape(int Size, int PerRow, PanelFlow Flow)
{
    /// <summary>100 %, four per row, filled by rows.</summary>
    public static PanelShape Default { get; } = new(HudSize.Default, 4, PanelFlow.Rows);

    /// <summary>The shape the settings ask for.</summary>
    public static PanelShape Of(AppSettings settings) => new(settings.PanelSize, settings.PanelPerRow, settings.PanelFlow);

    /// <summary>The size step as a scale factor.</summary>
    public double Factor => HudSize.Factor(Size);
}
