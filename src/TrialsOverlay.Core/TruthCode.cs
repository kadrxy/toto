using System.Globalization;

namespace TrialsOverlay.Core;

public enum TruthFloor { Ground, Upper, RabbitHole }

public record TruthRoom(string Key, string Name, TruthFloor Floor);

public readonly record struct TruthEntry(string Room, string Sign, int Digit);

public sealed record TruthValue(int Devices, IReadOnlyList<IReadOnlyList<TruthEntry>> Rounds);

/// <summary>One device of a Win the Truth round while it is entered: any of its three parts may still be missing.</summary>
public sealed record TruthSlot(string? Room, string? Sign, int? Digit)
{
    public static readonly TruthSlot Empty = new(null, null, null);

    /// <summary>The slot has a room, a sign and a digit (the cursor's completeness rule).</summary>
    public static bool Complete(TruthSlot? slot) => slot is { Room: not null, Sign: not null, Digit: not null };

    /// <summary>The slot has no part at all (null counts as empty).</summary>
    public static bool IsBlank(TruthSlot? slot) => slot is null || slot == Empty;
}

public static class TruthCode
{
    public const int RoundCount = 3;

    public static IReadOnlyList<TruthRoom> Rooms { get; } = new TruthRoom[]
    {
        new("SpaceStation", "Space Station", TruthFloor.Ground),
        new("KitchenStorage", "Kitchen Storage", TruthFloor.Ground),
        new("QueenThrone", "Queen Throne", TruthFloor.Ground),
        new("WallOfHands", "Wall of Hands", TruthFloor.Ground),
        new("Library", "Library", TruthFloor.Ground),
        new("Storm", "Storm", TruthFloor.Ground),
        new("UpsideStorm", "Upside Storm", TruthFloor.Ground),
        new("UpsideChurch", "Upside Church", TruthFloor.Ground),
        new("Church", "Church", TruthFloor.Upper),
        new("Showroom", "Showroom", TruthFloor.Upper),
        new("WallOfEyes", "Wall of Eyes", TruthFloor.Upper),
        new("IllusionCube", "Illusion Cube", TruthFloor.Upper),
        new("IllusionDinner", "Illusion Dinner", TruthFloor.Upper),
        new("ChildDorm", "Child Dorm", TruthFloor.Upper),
        new("RabbitBedroom", "Rabbit Bedroom", TruthFloor.RabbitHole),
        new("RabbitDinner", "Rabbit Dinner", TruthFloor.RabbitHole),
        new("CarrotStorage", "Carrot Storage", TruthFloor.RabbitHole),
        new("RabbitTorture", "Rabbit Torture", TruthFloor.RabbitHole),
    };

    public static IReadOnlyList<string> Signs { get; } =
        new[] { "sleep", "apple", "book", "cleaning", "dumbbells", "water", "sharing", "washhands", "brushteeth" };

    public static TruthRoom? Room(string key) =>
        Rooms.FirstOrDefault(r => string.Equals(r.Key, key, StringComparison.OrdinalIgnoreCase));

    public static int DevicesFor(int? players) => players is 1 or 2 ? 2 : 4;

    /// <summary>
    /// The devices an entry opens with: the largest of the run's devices, the edited code's devices and the most entries
    /// in any of its rounds, always 2 or 4 (more than 2 of any of them gives 4).
    /// </summary>
    public static int EntryDevices(int? players, TruthValue? editing)
    {
        var devices = DevicesFor(players);
        if (editing is null) return devices;
        devices = Math.Max(devices, editing.Devices);
        foreach (var round in editing.Rounds) devices = Math.Max(devices, round.Count);
        return devices > 2 ? 4 : 2;
    }

    public static bool TryParse(string? text, out TruthValue value)
    {
        value = null!;
        if (text is null) return false;
        var parts = text.Split('|');
        if (parts.Length != RoundCount + 1) return false;
        var head = parts[0].Trim();
        if (head != "2" && head != "4") return false;
        var devices = head == "2" ? 2 : 4;
        var rounds = new List<IReadOnlyList<TruthEntry>>();
        var total = 0;
        for (var r = 1; r <= RoundCount; r++)
        {
            var entries = new List<TruthEntry>();
            foreach (var token in parts[r].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                var bits = token.Split('.');
                if (bits.Length != 3) return false;
                var room = Room(bits[0]);
                var sign = bits[1].ToLowerInvariant();
                if (room is null || !Signs.Contains(sign)) return false;
                if (bits[2].Length != 1 || bits[2][0] < '1' || bits[2][0] > '9') return false;
                entries.Add(new TruthEntry(room.Key, sign, bits[2][0] - '0'));
            }
            if (entries.Count > devices) return false;
            total += entries.Count;
            rounds.Add(entries);
        }
        if (total == 0) return false;
        value = new TruthValue(devices, rounds);
        return true;
    }

    public static string Format(TruthValue value) =>
        value.Devices.ToString(CultureInfo.InvariantCulture) + "|" + string.Join('|',
            value.Rounds.Select(round => string.Join(' ',
                round.Select(e => e.Room + "." + e.Sign + "." + e.Digit.ToString(CultureInfo.InvariantCulture)))));

    public static string Summary(TruthValue value) =>
        string.Join(" · ", value.Rounds.Select(round =>
            string.Concat(round.Select(e => e.Digit.ToString(CultureInfo.InvariantCulture)))
                .PadRight(value.Devices, '?')));
}
