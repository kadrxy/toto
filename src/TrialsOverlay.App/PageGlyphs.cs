using System.Windows;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The pages' line icons, used where the theme draws no page art (<see cref="DrawsArt"/>): frozen figures on the 24 x 24 grid, stroked as
/// <see cref="RailGlyphs"/>' are. They are lucide-static 1.85.0's palette, layout-dashboard, sliders-horizontal, database, hourglass,
/// file-text, info, download, save, import, trash-2 and check written as WPF path data (ISC; see THIRD-PARTY-NOTICES.txt).
/// </summary>
public static class PageGlyphs
{
    /// <summary>The active theme draws the game's art on its pages.</summary>
    public static bool DrawsArt => Application.Current.FindResource("ShellPageArt") is true;

    public static readonly Geometry Palette = RailGlyphs.Group(new[]
    {
        "M12 22a1 1 0 0 1 0-20 10 9 0 0 1 10 9 5 5 0 0 1-5 5h-2.25a1.75 1.75 0 0 0-1.4 2.8l.3.4a1.75 1.75 0 0 1-1.4 2.8z",
        "M 13,6.5 A 0.5,0.5 0 1 0 14,6.5 A 0.5,0.5 0 1 0 13,6.5 Z",
        "M 17,10.5 A 0.5,0.5 0 1 0 18,10.5 A 0.5,0.5 0 1 0 17,10.5 Z",
        "M 6,12.5 A 0.5,0.5 0 1 0 7,12.5 A 0.5,0.5 0 1 0 6,12.5 Z",
        "M 8,7.5 A 0.5,0.5 0 1 0 9,7.5 A 0.5,0.5 0 1 0 8,7.5 Z",
    });

    public static readonly Geometry Dashboard = RailGlyphs.Group(new[]
    {
        "M 4,3 H 9 A 1,1 0 0 1 10,4 V 11 A 1,1 0 0 1 9,12 H 4 A 1,1 0 0 1 3,11 V 4 A 1,1 0 0 1 4,3 Z",
        "M 15,3 H 20 A 1,1 0 0 1 21,4 V 7 A 1,1 0 0 1 20,8 H 15 A 1,1 0 0 1 14,7 V 4 A 1,1 0 0 1 15,3 Z",
        "M 15,12 H 20 A 1,1 0 0 1 21,13 V 20 A 1,1 0 0 1 20,21 H 15 A 1,1 0 0 1 14,20 V 13 A 1,1 0 0 1 15,12 Z",
        "M 4,16 H 9 A 1,1 0 0 1 10,17 V 20 A 1,1 0 0 1 9,21 H 4 A 1,1 0 0 1 3,20 V 17 A 1,1 0 0 1 4,16 Z",
    });

    public static readonly Geometry Sliders = RailGlyphs.Group(new[]
    {
        "M10 5H3", "M12 19H3", "M14 3v4", "M16 17v4", "M21 12h-9", "M21 19h-5", "M21 5h-7", "M8 10v4", "M8 12H3",
    });

    public static readonly Geometry Database = RailGlyphs.Group(new[]
    {
        "M 3,5 A 9,3 0 1 0 21,5 A 9,3 0 1 0 3,5 Z",
        "M3 5V19A9 3 0 0 0 21 19V5",
        "M3 12A9 3 0 0 0 21 12",
    });

    public static readonly Geometry Hourglass = RailGlyphs.Group(new[]
    {
        "M5 22h14",
        "M5 2h14",
        "M17 22v-4.172a2 2 0 0 0-.586-1.414L12 12l-4.414 4.414A2 2 0 0 0 7 17.828V22",
        "M7 2v4.172a2 2 0 0 0 .586 1.414L12 12l4.414-4.414A2 2 0 0 0 17 6.172V2",
    });

    public static readonly Geometry FileText = RailGlyphs.Group(new[]
    {
        "M6 22a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h8a2.4 2.4 0 0 1 1.704.706l3.588 3.588A2.4 2.4 0 0 1 20 8v12a2 2 0 0 1-2 2z",
        "M14 2v5a1 1 0 0 0 1 1h5",
        "M10 9H8",
        "M16 13H8",
        "M16 17H8",
    });

    public static readonly Geometry Info = RailGlyphs.Group(new[]
    {
        "M 2,12 A 10,10 0 1 0 22,12 A 10,10 0 1 0 2,12 Z", "M12 16v-4", "M12 8h.01",
    });

    public static readonly Geometry Download = RailGlyphs.Group(new[]
    {
        "M12 15V3", "M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4", "m7 10 5 5 5-5",
    });

    public static readonly Geometry Save = RailGlyphs.Group(new[]
    {
        "M15.2 3a2 2 0 0 1 1.4.6l3.8 3.8a2 2 0 0 1 .6 1.4V19a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z",
        "M17 21v-7a1 1 0 0 0-1-1H8a1 1 0 0 0-1 1v7",
        "M7 3v4a1 1 0 0 0 1 1h7",
    });

    public static readonly Geometry Import = RailGlyphs.Group(new[]
    {
        "M12 3v12", "m8 11 4 4 4-4", "M8 5H4a2 2 0 0 0-2 2v10a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2V7a2 2 0 0 0-2-2h-4",
    });

    public static readonly Geometry Trash = RailGlyphs.Group(new[]
    {
        "M10 11v6", "M14 11v6", "M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6", "M3 6h18", "M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2",
    });

    public static readonly Geometry Check = RailGlyphs.Group(new[] { "M20 6 9 17l-5-5" });

    /// <summary>Every page icon by its name (the harness checks each one).</summary>
    public static IReadOnlyDictionary<string, Geometry> All { get; } = new Dictionary<string, Geometry>(StringComparer.Ordinal)
    {
        [nameof(Palette)] = Palette,
        [nameof(Dashboard)] = Dashboard,
        [nameof(Sliders)] = Sliders,
        [nameof(Database)] = Database,
        [nameof(Hourglass)] = Hourglass,
        [nameof(FileText)] = FileText,
        [nameof(Info)] = Info,
        [nameof(Download)] = Download,
        [nameof(Save)] = Save,
        [nameof(Import)] = Import,
        [nameof(Trash)] = Trash,
        [nameof(Check)] = Check,
    };

    /// <summary>
    /// A page icon: the game art <paramref name="art"/> where the theme draws art (null when the file is missing), else
    /// <paramref name="line"/> as a line image at <paramref name="stroke"/>, and no art is loaded.
    /// </summary>
    public static ImageSource? Icon(string art, Geometry line, double stroke = 2) => DrawsArt ? Art.Image(art) : RailGlyphs.Icon(line, stroke);

    /// <summary>One of the modifier table's Lucide figures as a frozen geometry.</summary>
    public static Geometry Bundled(string glyph) => RailGlyphs.Group(ModifierGlyphs.Figures(glyph));
}
