using System.Globalization;
using System.Text.RegularExpressions;

namespace TrialsOverlay.Core;

/// <summary>Parses single lines of the game's own text log into events. Pure function, no I/O.</summary>
public static partial class LogParser
{
    public static LogEvent? Parse(string line)
    {
        if (string.IsNullOrEmpty(line)) return null;

        // First, and final: a player line holds a stranger's name, which may carry any other line's marker.
        if (line.Contains("Player Init Replicated", StringComparison.Ordinal) && IsPlayerLine(line)) return ParsePlayer(line);
        // Second, and as final: a scoring player line holds a name too. Only a line whose own category says so is a scoring line.
        if (line.Contains("Scoring: ", StringComparison.Ordinal) && ScoringLineRegex().IsMatch(line)) return ParseScoring(line);
        if (line.Contains("\"trialChain\"", StringComparison.Ordinal)) return ParseStage(line);
        if (line.Contains(PageMarker, StringComparison.Ordinal)) return ParsePage(line);
        if (line.Contains("GameStageInfo changed", StringComparison.Ordinal))
        {
            var m = StageInfoRegex().Match(line);
            if (m.Success)
                return new StageInfoEvent(ParseTimestamp(line), m.Groups["p"].Value, m.Groups["t"].Value, m.Groups["d"].Value, PlayersOf(m));
        }
        if (line.Contains("StageReady. ", StringComparison.Ordinal))
        {
            var m = StageReadyRegex().Match(line);
            if (m.Success) return new StageReadyEvent(ParseTimestamp(line), m.Groups["t"].Value, PlayersOf(m));
        }
        if (line.Contains("Server GamePhase changed to ", StringComparison.Ordinal))
        {
            var note = ServerNoteRegex().Match(line);
            if (note.Success) return new ServerPhaseNoteEvent(ParseTimestamp(line), note.Groups["p"].Value);
        }
        if (line.Contains("GamePhase changed to ", StringComparison.Ordinal))
        {
            var m = PhaseRegex().Match(line);
            if (m.Success) return new PhaseChangedEvent(ParseTimestamp(line), m.Groups["p"].Value, m.Groups["f"].Success ? m.Groups["f"].Value : null);
        }
        if (line.Contains("Variator Active: ", StringComparison.Ordinal))
        {
            var m = VariatorRegex().Match(line);
            if (m.Success) return new VariatorEvent(ParseTimestamp(line), m.Groups["n"].Value);
        }
        const string LoadMapMarker = "LogLoad: LoadMap: ";
        var at = line.IndexOf(LoadMapMarker, StringComparison.Ordinal);
        if (at >= 0)
        {
            // Only the map path counts, not the ?Name=/?Source= options after it.
            var path = line[(at + LoadMapMarker.Length)..];
            var q = path.IndexOf('?');
            if (q >= 0) path = path[..q];
            MapKind? kind =
                path.Contains("/Game/Maps/Global/MainMenu", StringComparison.Ordinal) ? MapKind.MainMenu :
                path.Contains("/Game/Maps/Lobby/Lobby_Persistent", StringComparison.Ordinal) ? MapKind.Lobby :
                path.Contains("/Game/Maps/Global/OPP_Persistent", StringComparison.Ordinal) ? MapKind.Trial :
                null;
            if (kind is { } k) return new MapLoadEvent(ParseTimestamp(line), k);
        }
        if (line.Contains("LogExit: Exiting.", StringComparison.Ordinal))
            return new GameExitEvent(ParseTimestamp(line));
        if (line.Contains("LogQos: Display: ", StringComparison.Ordinal))
        {
            var region = QosRegionRegex().Match(line);
            if (region.Success) return new QosRegionEvent(ParseTimestamp(line), region.Groups["id"].Value.ToLowerInvariant());
            var ping = QosDatacenterRegex().Match(line);
            if (ping.Success)
                return new QosPingEvent(ParseTimestamp(line), ping.Groups["id"].Value.ToLowerInvariant(),
                    ping.Groups["res"].Value == "Success" ? int.Parse(ping.Groups["ms"].Value, CultureInfo.InvariantCulture) : null);
        }
        return null;
    }

    const string PageMarker = "RB:  Pushing menu page: ";

    static LogEvent? ParsePage(string line)
    {
        var page = PageName(line, PageMarker);
        return page.StartsWith("RebirthCutscene", StringComparison.Ordinal) ? new RebirthEvent(ParseTimestamp(line)) : new MenuPageEvent(ParseTimestamp(line), page);
    }

    static string PageName(string line, string marker)
    {
        var page = line[(line.IndexOf(marker, StringComparison.Ordinal) + marker.Length)..];
        var end = page.IndexOf("_C_", StringComparison.Ordinal);
        return (end >= 0 ? page[..end] : page).TrimEnd();
    }

    // The game ends every player line with this, after the name.
    static bool IsPlayerLine(string line)
    {
        var end = line.AsSpan().TrimEnd();
        return end.EndsWith("IsLocallyControlled = Yes", StringComparison.Ordinal) || end.EndsWith("IsLocallyControlled = No", StringComparison.Ordinal);
    }

    // The group's status names the trial and the stage of its Escalation run; every other status (another program, no trial) says nothing.
    static EscalationStageEvent? ParseStage(string line)
    {
        if (!line.Contains("\"programId\":\"programCHAIN\"", StringComparison.Ordinal)) return null;
        var trial = StatusTrialRegex().Match(line);
        var stage = StatusStageRegex().Match(line);
        return trial.Success && stage.Success
            ? new EscalationStageEvent(ParseTimestamp(line), trial.Groups["t"].Value, int.Parse(stage.Groups["n"].Value, CultureInfo.InvariantCulture)) : null;
    }

    // Only the local player's own line (spec D), never another player's: "[local]" right after the category and the game's own
    // "IsLocallyControlled = Yes" at the very end, which no name in the line can stand in for. The id is read from the end of the line,
    // which the game writes after the name.
    static LogEvent? ParsePlayer(string line)
    {
        var m = LocalPlayerRegex().Match(line);
        if (!m.Success) return null;
        var id = m.Groups["id"].Value.ToLowerInvariant();
        var name = DisplayName.Clean(m.Groups["name"].Value, LocalPlayer.MaxName);
        return LocalPlayer.IsProfileId(id) && name.Length > 0 ? new LocalPlayerEvent(ParseTimestamp(line), new LocalPlayer(id, name)) : null;
    }

    // The end-of-trial scoring block (after StageEnding): a start line, a line per player (name, profile id, team, grade id and
    // value) and under it a line per scored item (Hunt also has a "Round n" line per round). The player line is tried first: its name
    // may read like any of the others, and its id, team and grade are taken from the end of the line, which the game writes.
    static LogEvent? ParseScoring(string line)
    {
        var player = ScoringPlayerRegex().Match(line);
        if (player.Success)
        {
            if (!double.TryParse(player.Groups["v"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) return null;
            return new ScoringPlayerEvent(ParseTimestamp(line), player.Groups["id"].Value.ToLowerInvariant(), player.Groups["g"].Value, value,
                DisplayName.Clean(player.Groups["name"].Value, LocalPlayer.MaxName), int.Parse(player.Groups["team"].Value, CultureInfo.InvariantCulture));
        }
        var round = ScoringRoundRegex().Match(line);
        if (round.Success)
            return new ScoringRoundEvent(ParseTimestamp(line), int.Parse(round.Groups["n"].Value, CultureInfo.InvariantCulture),
                round.Groups["role"].Value == "Imposter" ? HuntRole.Imposter : HuntRole.Reagent, round.Groups["g"].Value);
        var start = ScoringStartRegex().Match(line);
        if (start.Success) return new ScoringStartEvent(ParseTimestamp(line), start.Groups["t"].Value, start.Groups["m"].Value, start.Groups["p"].Value);
        var item = ScoringItemRegex().Match(line);
        if (item.Success && int.TryParse(item.Groups["s"].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var score))
            return new ScoringItemEvent(ParseTimestamp(line), item.Groups["k"].Value, score,
                int.TryParse(item.Groups["n"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var count) ? count : 1,
                int.TryParse(item.Groups["x"].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var xp) ? xp : 0);
        return null;
    }

    static int? PlayersOf(Match m) =>
        m.Groups["n"].Success ? int.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture) : null;

    /// <summary>Local wall clock of the line's "[yyyy.MM.dd-HH.mm.ss:fff]" prefix, or null when absent.</summary>
    public static DateTime? ParseTimestamp(string line)
    {
        var m = TimestampRegex().Match(line);
        if (!m.Success) return null;
        int G(int i) => int.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
        try { return new DateTime(G(1), G(2), G(3), G(4), G(5), G(6), G(7), DateTimeKind.Unspecified); }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    [GeneratedRegex(@"^\p{Cf}?\[([0-9]{4})\.([0-9]{2})\.([0-9]{2})-([0-9]{2})\.([0-9]{2})\.([0-9]{2}):([0-9]{3})\]")]
    private static partial Regex TimestampRegex();

    // The players part is optional.
    [GeneratedRegex(@"Program ID: (?<p>[^,]+), Trial ID: (?<t>[^,]+), Program difficulty: (?<d>[^,]+)(?:.*?, EffectiveNumberOfPlayers: (?<n>[0-9]{1,2}))?")]
    private static partial Regex StageInfoRegex();

    [GeneratedRegex(@"StageReady\. Trial ID: (?<t>[^,]+)(?:.*?, ENbPlayer: (?<n>[0-9]{1,2}))?")]
    private static partial Regex StageReadyRegex();

    [GeneratedRegex(@"Server GamePhase changed to (?<p>\w+) but forcing populating state")]
    private static partial Regex ServerNoteRegex();

    // "Server GamePhase changed to X but forcing populating state." is the server's note, not this client's phase change.
    [GeneratedRegex(@"(?<!Server )GamePhase changed to (?<p>\w+)(?: from (?<f>\w+))?")]
    private static partial Regex PhaseRegex();

    [GeneratedRegex(@"Current: (?<id>[A-Za-z0-9-]+)\s*$")]
    private static partial Regex QosRegionRegex();

    [GeneratedRegex(@"Datacenter: (?<id>[A-Za-z0-9-]+) (?<ms>[0-9]{1,5})ms \([0-9.]+%\) (?<res>\w+)")]
    private static partial Regex QosDatacenterRegex();

    [GeneratedRegex(@"Variator Active: (?<n>\S+)")]
    private static partial Regex VariatorRegex();

    // Before "RB:" only the time and frame brackets (no letters), so no text inside another line can pass for one.
    [GeneratedRegex(@"^[^A-Za-z]{0,64}RB:\s+Scoring:")]
    private static partial Regex ScoringLineRegex();

    [GeneratedRegex(@"RB:\s+Scoring:\s+Round (?<n>[0-9]{1,2}), (?<role>Reagent|Imposter), grade (?<g>\w+) \(-?[0-9]+(?:\.[0-9]+)?\)\s*\z")]
    private static partial Regex ScoringRoundRegex();

    [GeneratedRegex(@"RB:\s+Scoring: End of trial (?<p>\S+) (?<t>\S+), mode (?<m>\S+)")]
    private static partial Regex ScoringStartRegex();

    [GeneratedRegex(@"RB:\s+Scoring:\s+Player (?<name>.+), profile (?<id>[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}), Team(?<team>[0-9]{1,4}), grade (?<g>\w+) \((?<v>-?[0-9]+(?:\.[0-9]+)?)\)\s*\z")]
    private static partial Regex ScoringPlayerRegex();

    [GeneratedRegex(@"""trialId"":""(?<t>\w{1,64})""")]
    private static partial Regex StatusTrialRegex();

    [GeneratedRegex(@"""trialChain"":(?<n>[0-9]{1,4})(?![0-9])")]
    private static partial Regex StatusStageRegex();

    [GeneratedRegex(@"RB:\s+Scoring:\s+(?<k>\w+) "".*"" x(?<n>[0-9]+), score (?<s>-?[0-9]+) \[(?:[^\]]*\], xp (?<x>-?[0-9]+))?")]
    private static partial Regex ScoringItemRegex();

    // "RB:  [local] Player Init Replicated. Player Id = <name> [<tag>] [<profile id>],  Player Slot = <n>, IsLocallyControlled = Yes".
    // The name is everything before the last " [tag] [id]" (names may hold brackets).
    [GeneratedRegex(@"(?:^|\])RB:\s+\[local\] Player Init Replicated\. Player Id = (?<name>.+) \[[A-Za-z0-9]{1,16}\] \[(?<id>[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12})\],\s*Player Slot = [0-9]{1,4}, IsLocallyControlled = Yes\s*\z")]
    private static partial Regex LocalPlayerRegex();
}
