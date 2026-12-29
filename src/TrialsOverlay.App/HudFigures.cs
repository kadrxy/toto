using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>Düzen's line icons (24 x 24, stroked): the four pieces, when a piece shows, the side a part hangs on, the panel's direction.</summary>
internal static class HudFigures
{
    public static readonly Geometry Island = F("M7,7.5 h10 a4.5,4.5 0 0 1 0,9 h-10 a4.5,4.5 0 0 1 0,-9 Z", "M7.5,12 h.01", "M11,12 h6");
    public static readonly Geometry Panel = F("M4,4 h6 v6 h-6 Z", "M14,4 h6 v6 h-6 Z", "M4,14 h6 v6 h-6 Z", "M14,14 h6 v6 h-6 Z");
    public static readonly Geometry Level = F("m17 11-5-5-5 5", "m17 18-5-5-5 5");

    public static readonly Geometry Reset = F("M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8", "M3 3v5h5");
    public static readonly Geometry ResetAll = F("M21 5H3", "M7 12H3", "M7 19H3", "M12 18a5 5 0 0 0 9-3 4.5 4.5 0 0 0-4.5-4.5c-1.33 0-2.54.54-3.41 1.41L11 14", "M11 10v4h4");
    public static readonly Geometry Before = F("M15,18 l-6,-6 l6,-6");
    public static readonly Geometry Next = F("M9,18 l6,-6 l-6,-6");

    static readonly Geometry Eye = F("M2.06 12.35a1 1 0 0 1 0-.7 10.75 10.75 0 0 1 19.88 0 1 1 0 0 1 0 .7 10.75 10.75 0 0 1-19.88 0", "M9,12 a3,3 0 1 0 6,0 a3,3 0 1 0 -6,0 Z");
    static readonly Geometry EyeOff = F("M10.733 5.076a10.744 10.744 0 0 1 11.205 6.575 1 1 0 0 1 0 .696 10.747 10.747 0 0 1-1.444 2.49",
        "M14.084 14.158a3 3 0 0 1-4.242-4.242", "M17.479 17.499a10.75 10.75 0 0 1-15.417-5.151 1 1 0 0 1 0-.696 10.75 10.75 0 0 1 4.446-5.143", "m2 2 20 20");
    static readonly Geometry Skull = F("M15 22a1 1 0 0 0 1-1v-1a2 2 0 0 0 1.56-3.25 8 8 0 1 0-11.12 0A2 2 0 0 0 8 20v1a1 1 0 0 0 1 1z", "m12.5 17-.5-1-.5 1h1z",
        "M8.2,12 a0.8,0.8 0 1 0 1.6,0 a0.8,0.8 0 1 0 -1.6,0 Z", "M14.2,12 a0.8,0.8 0 1 0 1.6,0 a0.8,0.8 0 1 0 -1.6,0 Z");
    static readonly Geometry House = F("M15 21v-8a1 1 0 0 0-1-1h-4a1 1 0 0 0-1 1v8",
        "M3 10a2 2 0 0 1 .709-1.528l7-5.999a2 2 0 0 1 2.582 0l7 5.999A2 2 0 0 1 21 10v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z");
    static readonly Geometry Timer = F("M10,2 h4", "M12,14 l3,-3", "M4,14 a8,8 0 1 0 16,0 a8,8 0 1 0 -16,0 Z");

    static readonly Geometry Below = F("M4,4 h16 v9 h-16 Z", "M7,19 h10");
    static readonly Geometry Above = F("M4,11 h16 v9 h-16 Z", "M7,5 h10");
    static readonly Geometry Left = F("M11,4 h9 v16 h-9 Z", "M5,8 v8");
    static readonly Geometry Right = F("M4,4 h9 v16 h-9 Z", "M19,8 v8");
    static readonly Geometry Free = F("M12 2v20", "m15 19-3 3-3-3", "m19 9 3 3-3 3", "M2 12h20", "m5 9-3 3 3 3", "m9 5 3-3 3 3");

    static readonly Geometry Rows = F("M2,9.5 h5 v5 h-5 Z", "M9.5,9.5 h5 v5 h-5 Z", "M17,9.5 h5 v5 h-5 Z");
    static readonly Geometry Columns = F("M9.5,2 h5 v5 h-5 Z", "M9.5,9.5 h5 v5 h-5 Z", "M9.5,17 h5 v5 h-5 Z");

    /// <summary>The four pieces, in <see cref="HudPiece"/>'s order.</summary>
    public static IReadOnlyList<Geometry> Pieces { get; } = [Island, Panel, Level, LevelPanel.TargetFigure];

    /// <summary>In <see cref="HudShow"/>'s order.</summary>
    public static IReadOnlyList<Geometry> Shows { get; } = [Eye, Skull, House, Timer, EyeOff];

    /// <summary>In <see cref="HudSide"/>'s order.</summary>
    public static IReadOnlyList<Geometry> Sides { get; } = [Below, Above, Left, Right, Free];

    /// <summary>In <see cref="PanelFlow"/>'s order.</summary>
    public static IReadOnlyList<Geometry> Flows { get; } = [Rows, Columns];

    /// <summary>A part that is said, and one that is left out.</summary>
    public static Geometry Said(bool on) => on ? Eye : EyeOff;

    static Geometry F(params string[] paths) => ProgressParts.Figure(paths);
}
