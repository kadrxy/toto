using System.Globalization;
using System.Text.RegularExpressions;

namespace TrialsOverlay.Core;

/// <summary>Parses single lines of the game's own text log into events. Pure function, no I/O.</summary>
public static partial class LogParser
{
    public static LogEvent? Parse(string line)
    {
        if (string.IsNullOrEmpty(line)) return null;

        if (line.Contains("GameStageInfo changed", StringComparison.Ordinal))
        {
            var m = StageInfoRegex().Match(line);
            if (m.Success)
                return new StageInfoEvent(ParseTimestamp(line), m.Groups["p"].Value, m.Groups["t"].Value, m.Groups["d"].Value, SeedOf(m), PlayersOf(m));
        }
        if (line.Contains("StageReady. ", StringComparison.Ordinal))
        {
            var m = StageReadyRegex().Match(line);
            if (m.Success) return new StageReadyEvent(ParseTimestamp(line), m.Groups["t"].Value, SeedOf(m), PlayersOf(m));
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
        if (line.Contains("Scoring: ", StringComparison.Ordinal) && ParseScoring(line) is { } scoring) return scoring;
        if (line.Contains("Player Init Replicated", StringComparison.Ordinal))
        {
            // Only the local player's own line (spec D), never another player's: "[local]" right after the category and
            // the game's own "IsLocallyControlled = Yes" at the very end, which no name in the line can stand in for.
            var m = LocalPlayerRegex().Match(line);
            if (m.Success)
            {
                var id = m.Groups["id"].Value.ToLowerInvariant();
                var name = DisplayName.Clean(m.Groups["name"].Value, LocalPlayer.MaxName);
                if (LocalPlayer.IsProfileId(id) && name.Length > 0)
                    return new LocalPlayerEvent(ParseTimestamp(line), new LocalPlayer(id, name));
            }
        }

        return null;
    }

    // The end-of-trial scoring block (after StageEnding): a start line, a line per player (profile id, grade id and value) and under
    // it a line per scored item (Hunt also has a "Round n" line per round, which is no event). Only what the result needs is read.
    static LogEvent? ParseScoring(string line)
    {
        var start = ScoringStartRegex().Match(line);
        if (start.Success) return new ScoringStartEvent(ParseTimestamp(line), start.Groups["t"].Value, start.Groups["m"].Value);
        var player = ScoringPlayerRegex().Match(line);
        if (player.Success)
        {
            if (!double.TryParse(player.Groups["v"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) return null;
            return new ScoringPlayerEvent(ParseTimestamp(line), player.Groups["id"].Value.ToLowerInvariant(), player.Groups["g"].Value, value);
        }
        var item = ScoringItemRegex().Match(line);
        if (item.Success && int.TryParse(item.Groups["s"].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var score))
            return new ScoringItemEvent(ParseTimestamp(line), item.Groups["k"].Value, score);
        return null;
    }

    // The game stops writing the seed (Red Barrels, 2026-12-07): the stage lines parse with or without their seed part.
    // A seed counts only as a positive whole number in ASCII digits (no sign, not all zeros); anything else is no seed.
    static string? SeedOf(Match m)
    {
        var seed = m.Groups["s"].Value;
        return seed.Length > 0 && seed.All(char.IsAsciiDigit) && seed.Any(c => c != '0') ? seed : null;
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

    // The seed and the players parts are each optional.
    [GeneratedRegex(@"Program ID: (?<p>[^,]+), Trial ID: (?<t>[^,]+), Program difficulty: (?<d>[^,]+)(?:,.*?Seed: (?<s>[^,\s]*))?(?:.*?, EffectiveNumberOfPlayers: (?<n>[0-9]{1,2}))?")]
    private static partial Regex StageInfoRegex();

    [GeneratedRegex(@"StageReady\. Trial ID: (?<t>[^,]+)(?:,.*?Seed: (?<s>[^,\s]*))?(?:.*?, ENbPlayer: (?<n>[0-9]{1,2}))?")]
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

    [GeneratedRegex(@"RB:\s+Scoring: End of trial (?<p>\S+) (?<t>\S+), mode (?<m>\S+)")]
    private static partial Regex ScoringStartRegex();

    [GeneratedRegex(@"RB:\s+Scoring:\s+Player (?<name>.+), profile (?<id>[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}), Team[0-9]+, grade (?<g>\w+) \((?<v>-?[0-9]+(?:\.[0-9]+)?)\)\s*\z")]
    private static partial Regex ScoringPlayerRegex();

    [GeneratedRegex(@"RB:\s+Scoring:\s+(?<k>\w+) "".*"" x[0-9]+, score (?<s>-?[0-9]+) \[")]
    private static partial Regex ScoringItemRegex();

    // "RB:  [local] Player Init Replicated. Player Id = <name> [<tag>] [<profile id>],  Player Slot = <n>, IsLocallyControlled = Yes".
    // The name is everything before the last " [tag] [id]" (names may hold brackets).
    [GeneratedRegex(@"(?:^|\])RB:\s+\[local\] Player Init Replicated\. Player Id = (?<name>.+) \[[A-Za-z0-9]{1,16}\] \[(?<id>[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12})\],\s*Player Slot = [0-9]{1,4}, IsLocallyControlled = Yes\s*\z")]
    private static partial Regex LocalPlayerRegex();
}
