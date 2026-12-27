using System.Windows.Media;

namespace TrialsOverlay.App;

/// <summary>
/// The Modern Canlı durum's own line figures (Ruling: ours, the live pill's from the approved mockup), frozen, as WPF path data: the
/// live pill's broadcast sign, a dot (<see cref="BroadcastDot"/>, filled) and two arcs on each side of it (<see cref="BroadcastArcs"/>,
/// stroked), the Süre tile's <see cref="Stopwatch"/>, the match summary's rigs, Imposter tools and Hunt roles (Lucide, the steel trap ours) on the 24 x 24 grid, and <see cref="Check"/>
/// on the 16 x 16 grid. The stroked figures are drawn with round caps and joins and no fill.
/// </summary>
public static class LiveGlyphs
{
    /// <summary>The broadcast sign's dot, 4.8 across at the 24 grid's centre (filled).</summary>
    public static readonly Geometry BroadcastDot = Figure("M9.6,12 A2.4,2.4 0 1 0 14.4,12 A2.4,2.4 0 1 0 9.6,12 Z");

    /// <summary>The broadcast sign's two arcs on each side of the dot (stroked).</summary>
    public static readonly Geometry BroadcastArcs = Figure(
        "M7.8,7.8 A6,6 0 0 0 7.8,16.2 M16.2,7.8 A6,6 0 0 1 16.2,16.2 M4.5,4.5 A10.5,10.5 0 0 0 4.5,19.5 M19.5,4.5 A10.5,10.5 0 0 1 19.5,19.5");

    /// <summary>A stopwatch: its dial, the hand, the crown and the side button.</summary>
    public static readonly Geometry Stopwatch = Figure(
        "M4.5,13.5 A7.5,7.5 0 1 0 19.5,13.5 A7.5,7.5 0 1 0 4.5,13.5 Z M12,13.5 L12,9.5 M10,2.5 L14,2.5 M18.5,6.5 L20,5");


    /// <summary>A check mark on the 16 grid.</summary>
    public static readonly Geometry Check = Figure("M2.5,8.5 L6.5,12.5 L13.5,3.5");

    /// <summary>Stun rig (Lucide zap).</summary>
    public static readonly Geometry RigStun = Figure(
        "M15.914,4 a1.5,1.5 0 0 0 -2.474,-1.561 l-9,9 A1.5,1.5 0 0 0 5.5,14 h4.002 a0.5,0.5 0 0 1 0.471,0.666 L8.086,20 a1.5,1.5 0 0 0 2.475,1.56 l9,-9 A1.5,1.5 0 0 0 18.5,10 h-3.997 a0.5,0.5 0 0 1 -0.472,-0.667 Z");

    /// <summary>Blind rig (Lucide eye-off).</summary>
    public static readonly Geometry RigBlind = Figure(
        "M10.733,5.076 a10.744,10.744 0 0 1 11.205,6.575 a1,1 0 0 1 0,0.696 a10.747,10.747 0 0 1 -1.444,2.49 M14.084,14.158 a3,3 0 0 1 -4.242,-4.242 M17.479,17.499 a10.75,10.75 0 0 1 -15.417,-5.151 a1,1 0 0 1 0,-0.696 a10.75,10.75 0 0 1 4.446,-5.143 M2,2 L22,22");

    /// <summary>Barricade rig (Lucide door-closed).</summary>
    public static readonly Geometry RigBarricade = Figure(
        "M19,21 V5 a2,2 0 0 0 -2,-2 H7 a2,2 0 0 0 -2,2 v16 M2,21 h20 M9,12 h0.01");

    /// <summary>Jammer rig (Lucide radio-tower).</summary>
    public static readonly Geometry RigJammer = Figure(
        "M4.9,16.1 C1,12.2 1,5.8 4.9,1.9 M7.8,4.7 a6.14,6.14 0 0 0 -0.8,7.5 M10,9 a2,2 0 1 0 4,0 a2,2 0 1 0 -4,0 Z M16.2,4.8 c2,2 2.26,5.11 0.8,7.47 M19.1,1.9 a9.96,9.96 0 0 1 0,14.1 M9.5,18 h5 M8,22 l4,-11 l4,11");

    /// <summary>Heal rig (Lucide heart-pulse).</summary>
    public static readonly Geometry RigHeal = Figure(
        "M2,9.5 a5.5,5.5 0 0 1 9.591,-3.676 a0.56,0.56 0 0 0 0.818,0 A5.49,5.49 0 0 1 22,9.5 c0,2.29 -1.5,4 -3,5.5 l-5.492,5.313 a2,2 0 0 1 -3,0.019 L5,15 c-1.5,-1.5 -3,-3.2 -3,-5.5 M3.22,13 H9.5 l0.5,-1 l2,4.5 l2,-7 l1.5,3.5 h5.27");

    /// <summary>X-Ray rig (Lucide scan-eye).</summary>
    public static readonly Geometry RigXRay = Figure(
        "M3,7 V5 a2,2 0 0 1 2,-2 h2 M17,3 h2 a2,2 0 0 1 2,2 v2 M21,17 v2 a2,2 0 0 1 -2,2 h-2 M7,21 H5 a2,2 0 0 1 -2,-2 v-2 M11,12 a1,1 0 1 0 2,0 a1,1 0 1 0 -2,0 Z M18.944,12.33 a1,1 0 0 0 0,-0.66 a7.5,7.5 0 0 0 -13.888,0 a1,1 0 0 0 0,0.66 a7.5,7.5 0 0 0 13.888,0");

    /// <summary>Stim, an Imposter's (Lucide syringe).</summary>
    public static readonly Geometry RigStim = Figure(
        "M18,2 l4,4 M17,7 l3,-3 M19,9 L8.7,19.3 c-1,1 -2.5,1 -3.4,0 l-0.6,-0.6 c-1,-1 -1,-2.5 0,-3.4 L15,5 M9,11 l4,4 M5,19 l-3,3 M14,4 l6,6");

    /// <summary>Steel trap (ours: the two jaws with their teeth).</summary>
    public static readonly Geometry RigSteelTrap = Figure(
        "M2.5,11 A9.5,8.5 0 0 1 21.5,11 L16.75,7 L12,11 L7.25,7 Z M2.5,14 A9.5,8 0 0 0 21.5,14 L16.75,17.6 L12,14 L7.25,17.6 Z");

    /// <summary>Motion sensor (Lucide rss).</summary>
    public static readonly Geometry RigMotionSensor = Figure(
        "M4,11 a9,9 0 0 1 9,9 M4,4 a16,16 0 0 1 16,16 M4,19 a1,1 0 1 0 2,0 a1,1 0 1 0 -2,0 Z");

    /// <summary>Disguise (Lucide users).</summary>
    public static readonly Geometry RigDisguise = Figure(
        "M16,21 v-2 a4,4 0 0 0 -4,-4 H6 a4,4 0 0 0 -4,4 v2 M5,7 a4,4 0 1 0 8,0 a4,4 0 1 0 -8,0 Z M22,21 v-2 a4,4 0 0 0 -3,-3.87 M16,3.13 a4,4 0 0 1 0,7.75");

    /// <summary>Ex-Pop lure (Lucide magnet).</summary>
    public static readonly Geometry RigLure = Figure(
        "M6,15 l-4,-4 l6.75,-6.77 a7.79,7.79 0 0 1 11,11 L13,22 l-4,-4 l6.39,-6.36 a2.14,2.14 0 0 0 -3,-3 L6,15 M5,8 l4,4 M12,15 l4,4");

    /// <summary>The Reagent role (Lucide user).</summary>
    public static readonly Geometry RoleReagent = Figure(
        "M19,21 v-2 a4,4 0 0 0 -4,-4 H9 a4,4 0 0 0 -4,4 v2 M8,7 a4,4 0 1 0 8,0 a4,4 0 1 0 -8,0 Z");

    /// <summary>The players of the online line (Lucide users).</summary>
    public static readonly Geometry Players = Figure(
        "M16,21 v-2 a4,4 0 0 0 -4,-4 H6 a4,4 0 0 0 -4,4 v2 M16,3.128 a4,4 0 0 1 0,7.744 M22,21 v-2 a4,4 0 0 0 -3,-3.87 M5,7 a4,4 0 1 0 8,0 a4,4 0 1 0 -8,0 Z");

    /// <summary>The Imposter role (Lucide venetian-mask).</summary>
    public static readonly Geometry RoleImposter = Figure(
        "M18,11 c-1.5,0 -2.5,0.5 -3,2 M4,6 a2,2 0 0 0 -2,2 v4 a5,5 0 0 0 5,5 a8,8 0 0 1 5,2 a8,8 0 0 1 5,-2 a5,5 0 0 0 5,-5 V8 a2,2 0 0 0 -2,-2 h-3 a8,8 0 0 0 -5,2 a8,8 0 0 0 -5,-2 Z M6,11 c1.5,0 2.5,0.5 3,2");

    /// <summary>Every figure by its name (the harness checks each one).</summary>
    public static IReadOnlyDictionary<string, Geometry> All { get; } = new Dictionary<string, Geometry>(StringComparer.Ordinal)
    {
        [nameof(BroadcastDot)] = BroadcastDot,
        [nameof(BroadcastArcs)] = BroadcastArcs,
        [nameof(Stopwatch)] = Stopwatch,
        [nameof(Check)] = Check,
        [nameof(RigStun)] = RigStun,
        [nameof(RigBlind)] = RigBlind,
        [nameof(RigBarricade)] = RigBarricade,
        [nameof(RigJammer)] = RigJammer,
        [nameof(RigHeal)] = RigHeal,
        [nameof(RigXRay)] = RigXRay,
        [nameof(RigStim)] = RigStim,
        [nameof(RigSteelTrap)] = RigSteelTrap,
        [nameof(RigMotionSensor)] = RigMotionSensor,
        [nameof(RigDisguise)] = RigDisguise,
        [nameof(RigLure)] = RigLure,
        [nameof(RoleReagent)] = RoleReagent,
        [nameof(RoleImposter)] = RoleImposter,
        [nameof(Players)] = Players,
    };

    static Geometry Figure(string data)
    {
        var figure = Geometry.Parse(data);
        if (figure.CanFreeze) figure.Freeze();
        return figure;
    }
}
