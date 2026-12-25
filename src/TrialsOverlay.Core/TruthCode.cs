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

    /// <summary>The Hourglass room's key: every device of round 1 is in the Hourglass (the owner, 2026-12-24).</summary>
    public const string Hourglass = "Hourglass";

    // What a round-1 device starts from: the Hourglass, nothing else.
    static readonly TruthSlot FirstRoundStart = new(Hourglass, null, null);

    /// <summary>
    /// The rooms in picker order. The Hourglass is the first Zemin kat room (the owner, 2026-12-24: round 1 always starts
    /// there and its devices are there; the picker had no Hourglass, so round 1 could not be completed).
    /// </summary>
    public static IReadOnlyList<TruthRoom> Rooms { get; } = new TruthRoom[]
    {
        new(Hourglass, "Hourglass", TruthFloor.Ground),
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
    /// What a blank device of round <paramref name="round"/> (0-2) starts from in the entry: round 1's devices start with
    /// the Hourglass filled in (<see cref="Hourglass"/>; it stays changeable), the other rounds' with nothing (null).
    /// </summary>
    public static TruthSlot? Start(int round) => round == 0 ? FirstRoundStart : null;

    /// <summary>
    /// The device holds nothing the player entered: no part at all, or exactly what its round starts from
    /// (<see cref="Start"/>), so a new entry's pre-filled Hourglass rooms alone are no draft and no code.
    /// </summary>
    public static bool IsBlank(int round, TruthSlot? slot) => TruthSlot.IsBlank(slot) || slot == Start(round);

    /// <summary>
    /// The device holds something the player entered but lacks its room, its sign or its digit. Such a device blocks the
    /// save (<see cref="EntryCode"/>): saving would drop what was entered.
    /// </summary>
    public static bool IsPartial(int round, TruthSlot? slot) => !IsBlank(round, slot) && !TruthSlot.Complete(slot);

    /// <summary>
    /// The stored code of an entry (each round's devices by position): the complete devices of each round in order, or
    /// null while any device is partly filled (<see cref="IsPartial"/>) or no device is complete. A wholly blank device is
    /// left out, as a round the player does not know.
    /// </summary>
    /// <param name="devices">The devices per round the code is saved with: 2 or 4.</param>
    public static string? EntryCode(int devices, IReadOnlyList<IReadOnlyList<TruthSlot?>> rounds)
    {
        if (rounds.Count != RoundCount) throw new ArgumentException("A Win the Truth entry has three rounds.", nameof(rounds));
        var entries = new List<IReadOnlyList<TruthEntry>>(RoundCount);
        for (var r = 0; r < RoundCount; r++)
        {
            var round = r;
            if (rounds[round].Any(slot => IsPartial(round, slot))) return null;
            entries.Add(rounds[round].Where(TruthSlot.Complete)
                .Select(slot => new TruthEntry(slot!.Room!, slot.Sign!, slot.Digit!.Value)).ToList());
        }
        return entries.Any(entered => entered.Count > 0) ? Format(new TruthValue(devices, entries)) : null;
    }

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
