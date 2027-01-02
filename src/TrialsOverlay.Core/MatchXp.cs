namespace TrialsOverlay.Core;

/// <summary>
/// The XP one finished trial gave the local player, in the parts of the game's own Progress page: completing it, the grade, the actions
/// (at most <see cref="XpRules.MaxPerformance"/>), the secondary objective and the Escalation stage.
/// </summary>
public sealed record MatchXp(int Completion, int Grade, int Performance, int Secondary, int Stage)
{
    public int Total => Completion + Grade + Performance + Secondary + Stage;
}

/// <summary>
/// The game's XP rules, read off the scoring blocks of the log and checked against its Progress page (2026-12-28). Whatever is not known
/// for sure gives null: no number is shown rather than a wrong one.
/// </summary>
public static class XpRules
{
    public const int MaxLevel = 99;
    public const int MaxPerformance = 3000;
    public const int SecondaryXp = 500;

    /// <summary>What a Rebirth gives, always, and what it costs.</summary>
    public const int RebirthXp = 10000;
    public const int RebirthTokens = 100;
    public const int MaxTokens = 1000;

    /// <summary>What the game gives for event tokens, as often as there are enough of them (the owner, 2026-12-29).</summary>
    public const int EventPack = 30;
    public const int EventPackXp = 500;
    public const int MaxEventTokens = 9999;

    /// <summary>The program of a Rebirth's own trial, which has no scoring block. The other kind: <see cref="IsRebirthTrial"/>.</summary>
    public const string RebirthProgram = "programReborn";

    /// <summary>The lobby and the loading between two trials (the median of the owner's log), and a whole Rebirth until one was timed.</summary>
    public const double LobbyMinutes = 5.2;
    public const double RebirthMinutes = 21;

    // MK challenge, main trial.
    static readonly Dictionary<string, (int Mk, int Main)> Grades = new(StringComparer.Ordinal)
    {
        ["APlus"] = (1000, 1500), ["A"] = (900, 1125), ["AMinus"] = (825, 1050),
        ["BPlus"] = (750, 975), ["B"] = (675, 900), ["BMinus"] = (600, 825),
        ["CPlus"] = (525, 750), ["C"] = (450, 675), ["CMinus"] = (375, 600),
        ["DPlus"] = (300, 525), ["D"] = (225, 450), ["F"] = (150, 225),
    };

    /// <summary>
    /// The XP a level needs to reach the next one: 1000 and 30 more each level (40 from level 90 on), to the nearest 25. Read off the
    /// game's bar: 1 (1000), 2, 3 (1050), 12 (1325), 85, 86, 87 (3575), 96 (3900), 97 and 98 (4000); 1 to 11 also as a sum (12650).
    /// </summary>
    public static int Need(int level) => (1000 + 30 * (level - 1) + 10 * Math.Max(0, level - 90) + 12) / 25 * 25;

    /// <summary>True for a main trial (<c>SM_Trial</c>), false for an MK challenge (<c>RES_MT01</c>), null for any other id.</summary>
    public static bool? IsMain(string trialId)
    {
        if (trialId.EndsWith("_Trial", StringComparison.OrdinalIgnoreCase)) return true;
        var n = trialId.Length;
        return n > 5 && trialId.AsSpan(n - 5, 3).Equals("_MT", StringComparison.OrdinalIgnoreCase)
            && char.IsAsciiDigit(trialId[n - 2]) && char.IsAsciiDigit(trialId[n - 1]) ? false : null;
    }

    /// <summary>The Release Tokens a completed trial gives.</summary>
    public static int Tokens(string trialId) => IsMain(trialId) switch { true => 10, false => 5, null => 0 };

    public static bool IsEscalation(string program) => program.StartsWith("programCHAIN", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A Rebirth played alone in the mansion (the owner, 2026-12-28: every id that starts with release is one). The log names it by its
    /// level (<c>release2_morphogenic_hard</c>) and gives it no program; its scoring block says nothing about what it pays.
    /// </summary>
    public static bool IsRebirthTrial(string trialId) => trialId.StartsWith("release2_", StringComparison.OrdinalIgnoreCase);

    static bool IsCore(string program) => program.StartsWith("programCore", StringComparison.OrdinalIgnoreCase);

    /// <summary>The winter event's trials pay what the same trial pays outside of it (the owner's level after them, 2026-12-29).</summary>
    static bool IsEvent(string program) => program.StartsWith("programChristmas", StringComparison.OrdinalIgnoreCase);

    static int? Completion(string? difficulty, bool main) => difficulty switch
    {
        "Easy" or "Normal" => main ? 500 : 250,
        "Hard" => main ? 1500 : 750,
        "Insane" => main ? 3000 : 1500,
        _ => null,
    };

    /// <summary>What completing a trial gives, null for one these rules do not cover.</summary>
    public static int? Completion(string trialId, string difficulty) => IsMain(trialId) is { } main ? Completion(difficulty, main) : null;

    /// <summary>A trial of this program pays by these rules.</summary>
    public static bool Pays(string program) => IsEscalation(program) || IsCore(program) || IsEvent(program);

    static int StageXp(int stage) => stage switch { >= 10 => 1000, >= 7 => 750, >= 4 => 500, >= 2 => 250, _ => 0 };

    /// <summary>
    /// The XP of a completed trial; null for a program, trial, difficulty or grade these rules do not cover, and for an Escalation trial
    /// whose <paramref name="stage"/> the log did not tell. <paramref name="performance"/> is the sum of the player's own items.
    /// </summary>
    public static MatchXp? For(string program, string trialId, string? difficulty, string gradeId, int performance, bool secondary, int? stage)
    {
        if (!Pays(program)) return null;
        var escalation = IsEscalation(program);
        if (escalation && stage is null) return null;
        if (IsMain(trialId) is not { } main || Completion(difficulty, main) is not { } done || !Grades.TryGetValue(gradeId, out var grade)) return null;
        return new MatchXp(done, main ? grade.Main : grade.Mk, Math.Clamp(performance, 0, MaxPerformance), secondary ? SecondaryXp : 0,
            escalation ? StageXp(stage!.Value) : 0);
    }

    /// <summary>A level and its XP after a gain; at <see cref="MaxLevel"/> the rest is lost, as in the game (the next prestige starts at 1 with none).</summary>
    public static (int Level, int Xp) Advance(int level, int xp, int gain)
    {
        xp += Math.Max(0, gain);
        while (level < MaxLevel && xp >= Need(level)) xp -= Need(level++);
        return level >= MaxLevel ? (MaxLevel, 0) : (level, xp);
    }

    /// <summary>The XP from a level and its XP to the start of <paramref name="goal"/>; 0 once it is reached.</summary>
    public static int Remaining(int level, int xp, int goal)
    {
        if (goal <= level) return 0;
        var sum = -xp;
        for (var l = level; l < goal; l++) sum += Need(l);
        return Math.Max(0, sum);
    }

    /// <summary>The XP event tokens give on the way to a sum: no more packs than it needs.</summary>
    public static int EventXp(int tokens, int remaining) => Math.Min(tokens / EventPack, Trials(remaining, EventPackXp)) * EventPackXp;

    /// <summary>How many trials of <paramref name="each"/> XP a sum takes.</summary>
    public static int Trials(int remaining, int each) => remaining <= 0 ? 0 : (remaining + Math.Max(1, each) - 1) / Math.Max(1, each);

    /// <summary>
    /// The way to a sum with the fewest trials when Rebirths are bought as soon as there are tokens for them, those the trials on the way
    /// give included; no more Rebirths than the sum still needs.
    /// </summary>
    public static (int Trials, int Rebirths) WithRebirths(int remaining, int each, int tokens, int tokensEach)
    {
        if (remaining <= 0) return (0, 0);
        each = Math.Max(1, each);
        for (var trials = 0; ; trials++)
        {
            var left = remaining - (long)trials * each;
            if (left <= 0) return (trials, 0);
            var needed = (left + RebirthXp - 1) / RebirthXp;
            if ((tokens + (long)trials * tokensEach) / RebirthTokens >= needed) return (trials, (int)needed);
        }
    }
}
