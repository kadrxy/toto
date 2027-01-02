namespace TrialsOverlay.Core;

/// <summary>When a piece shows over the game: always, only in a trial, only outside one, for a while after what it says changed, or never.</summary>
public enum HudShow
{
    Always,
    Trial,
    Lobby,
    Change,
    Off,
}

/// <summary>A piece's <see cref="HudShow"/>, and how many seconds it stays after a change.</summary>
public sealed record HudWhen(HudShow Show, int Seconds = HudWhen.DefaultSeconds)
{
    public const int DefaultSeconds = 10;

    /// <summary>How long a piece may stay after a change, in seconds.</summary>
    public static IReadOnlyList<int> Times { get; } = Array.AsReadOnly([5, 10, 20, 30, 60]);

    public static HudWhen Always { get; } = new(HudShow.Always);
    public static HudWhen Never { get; } = new(HudShow.Off);

    public bool IsOff => Show == HudShow.Off;

    /// <summary>The same with an unknown show or time put back to its default.</summary>
    public HudWhen Valid() => new(Enum.IsDefined(Show) ? Show : HudShow.Always, Times.Contains(Seconds) ? Seconds : DefaultSeconds);
}

/// <summary>
/// One piece's clock for <see cref="HudShow.Change"/>: what the piece said last and since when. Asked only while the pieces could show, so what
/// changed behind another window shows once the game is back in front.
/// </summary>
public sealed class HudMoment
{
    bool any;
    object? said;
    DateTime since;

    /// <summary>Whether the piece shows now; <paramref name="says"/> is what it draws, compared by value.</summary>
    public bool Shows(HudWhen when, bool inTrial, object? says, DateTime now)
    {
        // A clock set back must not hold the piece on screen.
        if (!any || !Equals(says, said) || now < since) (any, said, since) = (true, says, now);
        return when.Show switch
        {
            HudShow.Always => true,
            HudShow.Trial => inTrial,
            HudShow.Lobby => !inTrial,
            HudShow.Change => now - since < TimeSpan.FromSeconds(when.Seconds),
            _ => false,
        };
    }
}

/// <summary>Where a part hangs on its piece, or on its own place of the screen (<see cref="Free"/>).</summary>
public enum HudSide
{
    Below,
    Above,
    Left,
    Right,
    Free,
}

/// <summary>What the island says besides the trial's name.</summary>
[Flags]
public enum IslandParts
{
    None = 0,
    Time = 1,
    Map = 2,
    Difficulty = 4,
    Result = 8,
    All = Time | Map | Difficulty | Result,
}

/// <summary>What the level panel says besides the level and its bar: the prestige, the XP numbers, the gain or the way to the next level.</summary>
[Flags]
public enum LevelParts
{
    None = 0,
    Prestige = 1,
    Numbers = 2,
    Next = 4,
    All = Prestige | Numbers | Next,
}

/// <summary>The island's settings. <see cref="Info"/>: its info row is on (the info key); <see cref="MapSide"/>: where the Kapsül look hangs the map and the difficulty.</summary>
public sealed record IslandSetup(IslandDesign Design, HudPlace Place, int Size, int Opacity, HudWhen When, bool Info, IslandParts Parts, HudSide MapSide)
{
    /// <summary>What it does say: without the info row neither the map, the difficulty nor the result.</summary>
    public IslandParts Says => Info ? Parts : Parts & IslandParts.Time;

    public double Factor => HudSize.Factor(Size);

    /// <summary>
    /// The settings after a part's chip was pressed. A part of the info row that is asked for while the row is off turns the row on with that part
    /// alone; the row goes off with its last part, and comes back with all of them.
    /// </summary>
    public IslandSetup Toggle(IslandParts part)
    {
        if (part == IslandParts.Time) return this with { Parts = Parts ^ IslandParts.Time };
        var says = Says ^ part;
        var time = Parts & IslandParts.Time;
        return (says & ~IslandParts.Time) == IslandParts.None ? this with { Info = false, Parts = time | (IslandParts.All & ~IslandParts.Time) }
            : this with { Info = true, Parts = says };
    }

    /// <summary>The defaults; its look (picked by its picture) and the info row (the info key's) stay.</summary>
    public IslandSetup Reset() => HudSetup.Default.Island with { Design = Design, Info = Info };

    /// <summary>The model without what the settings leave out.</summary>
    public IslandModel Cut(IslandModel model)
    {
        if (Parts == IslandParts.All) return model;
        var next = Parts.HasFlag(IslandParts.Time) || model.Time is null ? model : model with { Time = null };
        if (next.Info is not { } info) return next;
        var result = Parts.HasFlag(IslandParts.Result);
        var cut = new IslandInfo(Parts.HasFlag(IslandParts.Map) ? info.MapName : null, Parts.HasFlag(IslandParts.Difficulty) ? info.Difficulty : null,
            result ? info.Result : null, result ? info.NewLevel : null) { Stage = Parts.HasFlag(IslandParts.Map) ? info.Stage : null };
        return next with { Info = cut == new IslandInfo(null, null) ? null : cut };
    }
}

/// <summary>The modifier panel's settings. <see cref="Names"/>: each icon has its name under it.</summary>
public sealed record PanelSetup(HudPlace Place, PanelShape Shape, int Opacity, HudWhen When, bool Names);

/// <summary>The level panel's settings.</summary>
public sealed record LevelSetup(LevelDesign Design, HudPlace Place, int Size, int Opacity, HudWhen When, LevelParts Parts)
{
    public static LevelSetup Default => HudSetup.Default.Level;

    /// <summary>The defaults; its look stays.</summary>
    public LevelSetup Reset() => Default with { Design = Design };

    /// <summary>The size step as a scale factor.</summary>
    public double Factor => HudSize.Factor(Size);
}

/// <summary>
/// The goal counter's settings. On a side of the level panel it is a part of it, at that panel's size and opacity; <see cref="HudSide.Free"/>: on
/// its own <see cref="Place"/>, at its own.
/// </summary>
public sealed record GoalSetup(HudSide Side, HudPlace Place, int Size, int Opacity, HudWhen When)
{
    public bool IsFree => Side == HudSide.Free;

    public double Factor => HudSize.Factor(Size);
}

/// <summary>Everything Düzen sets: the pieces over the game.</summary>
public sealed record HudSetup(IslandSetup Island, PanelSetup Panel, LevelSetup Level, GoalSetup Goal)
{
    public static HudSetup Default { get; } = new(
        new IslandSetup(IslandDesign.Classic, HudPlace.IslandDefault, HudSize.Default, HudSize.Opaque, HudWhen.Always, false, IslandParts.All, HudSide.Below),
        new PanelSetup(HudPlace.PanelDefault, PanelShape.Default, HudSize.Opaque, HudWhen.Always, true),
        new LevelSetup(LevelDesign.Plate, HudPlace.LevelDefault, HudSize.Default, HudSize.Opaque, HudWhen.Always, LevelParts.All),
        new GoalSetup(HudSide.Below, HudPlace.GoalDefault, HudSize.Default, HudSize.Opaque, HudWhen.Always));

    /// <summary>Every piece at its defaults, the looks and the info row as they are.</summary>
    public HudSetup Reset() => Default with { Island = Island.Reset(), Level = Level.Reset() };

    /// <summary>The same with every value that is not a valid one put back to its default: a bad setting never breaks a window.</summary>
    public HudSetup Valid() => new(
        Island with
        {
            Design = Enum.IsDefined(Island.Design) ? Island.Design : Default.Island.Design, Place = At(Island.Place, Default.Island.Place), Size = SizeOf(Island.Size),
            Opacity = OpacityOf(Island.Opacity), When = Island.When.Valid(), Parts = Island.Parts & IslandParts.All,
            MapSide = Enum.IsDefined(Island.MapSide) && Island.MapSide != HudSide.Free ? Island.MapSide : HudSide.Below,
        },
        Panel with
        {
            Place = At(Panel.Place, Default.Panel.Place), Opacity = OpacityOf(Panel.Opacity), When = Panel.When.Valid(),
            Shape = new PanelShape(SizeOf(Panel.Shape.Size), Math.Clamp(Panel.Shape.PerRow, PanelGrid.PerRowLeast, PanelGrid.PerRowMost),
                Enum.IsDefined(Panel.Shape.Flow) ? Panel.Shape.Flow : PanelFlow.Rows),
        },
        Level with
        {
            Design = Enum.IsDefined(Level.Design) ? Level.Design : Default.Level.Design, Place = At(Level.Place, Default.Level.Place), Size = SizeOf(Level.Size),
            Opacity = OpacityOf(Level.Opacity), When = Level.When.Valid(), Parts = Level.Parts & LevelParts.All,
        },
        Goal with
        {
            Side = Enum.IsDefined(Goal.Side) ? Goal.Side : HudSide.Below, Place = At(Goal.Place, Default.Goal.Place), Size = SizeOf(Goal.Size),
            Opacity = OpacityOf(Goal.Opacity), When = Goal.When.Valid(),
        })
    ;

    static HudPlace At(HudPlace place, HudPlace fallback) => place.IsValid ? place : fallback;

    static int SizeOf(int size) => AppSettings.IsSize(size) ? size : HudSize.Default;

    static int OpacityOf(int percent) => HudSize.IsOpacity(percent) ? percent : HudSize.Opaque;
}
