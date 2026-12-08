using System.Globalization;

namespace TrialsOverlay.Core;

/// <summary>A Win the Truth draft: the devices per round and each round's devices by position (null: an empty device).</summary>
public sealed record TruthDraft(int Devices, IReadOnlyList<IReadOnlyList<TruthSlot?>> Rounds);

/// <summary>A Decoder draft box: its symbol (null: not picked yet) and always three digits (null: not typed yet).</summary>
public sealed record DecoderBoxDraft(string? Symbol, IReadOnlyList<int?> Digits);

/// <summary>
/// The draft texts (spec "Drafts"): an entry that is not saved, as text, one <c>Format…</c> / <c>TryParse…</c> pair per
/// format. A missing part is written <c>_</c>. Every <c>Format…</c> gives null for an entry that holds nothing (no
/// draft); every <c>TryParse…</c> is false for null, for a text that breaks its format and for an entry that holds
/// nothing. Texts are exact: no trimming, one space between tokens.
/// </summary>
public static class CodeDraft
{
    const char Missing = '_';
    const string MissingText = "_";

    // ---- Murder: three characters, each a digit or '_' (16_, 1_1) ----

    public static string? FormatMurder(IReadOnlyList<int?> digits)
    {
        if (digits.Count != 3) throw new ArgumentException("A murder draft has three digits.", nameof(digits));
        if (digits.All(d => d is null)) return null;
        return string.Concat(digits.Select(d => d is { } v ? (char)('0' + v) : Missing));
    }

    public static bool TryParseMurder(string? text, out int?[] digits)
    {
        digits = Array.Empty<int?>();
        if (text is null || text.Length != 3) return false;
        var result = new int?[3];
        for (var i = 0; i < 3; i++)
        {
            var c = text[i];
            if (c == Missing) continue;
            if (c < '0' || c > '9') return false;
            result[i] = c - '0';
        }
        if (result.All(d => d is null)) return false;
        digits = result;
        return true;
    }

    // ---- Beguile: four tokens, each a symbol key (BeguileCode) or '_' (moon _ _ moon) ----

    public static string? FormatBeguile(IReadOnlyList<string?> symbols)
    {
        if (symbols.Count != 4) throw new ArgumentException("A Beguile draft has four monitors.", nameof(symbols));
        if (symbols.All(s => s is null)) return null;
        return string.Join(' ', symbols.Select(s => s ?? MissingText));
    }

    public static bool TryParseBeguile(string? text, out string?[] symbols)
    {
        symbols = Array.Empty<string?>();
        if (text is null) return false;
        var tokens = text.Split(' ');
        if (tokens.Length != 4) return false;
        var result = new string?[4];
        for (var i = 0; i < 4; i++)
        {
            if (tokens[i] == MissingText) continue;
            var key = tokens[i].ToLowerInvariant();
            if (!BeguileCode.Symbols.Contains(key)) return false;
            result[i] = key;
        }
        if (result.All(s => s is null)) return false;
        symbols = result;
        return true;
    }

    // ---- Broadcast: one to three slots in entry order (_14 K__, F14 K22 C__) ----

    public static string? FormatBroadcast(IReadOnlyList<BroadcastSlot> slots)
    {
        if (slots.Count == 0) return null;
        return string.Join(' ', slots.Select(s =>
            (s.Letter is { } letter ? letter.ToString() : MissingText)
            + (s.Number is { } number ? number.ToString("00", CultureInfo.InvariantCulture) : MissingText + MissingText)));
    }

    /// <summary>
    /// A slot is a letter A-O or <c>_</c>, then a number of the panel (01-05, 11-15, 21-25) or <c>__</c>; never both
    /// missing; a slot with both is a valid pair; no letter and no number twice; one to three slots.
    /// </summary>
    public static bool TryParseBroadcast(string? text, out BroadcastSlot[] slots)
    {
        slots = Array.Empty<BroadcastSlot>();
        if (text is null) return false;
        var tokens = text.Split(' ');
        if (tokens.Length is < 1 or > 3) return false;
        var result = new BroadcastSlot[tokens.Length];
        for (var i = 0; i < tokens.Length; i++)
        {
            var token = tokens[i];
            if (token.Length != 3) return false;
            char? letter = null;
            if (token[0] != Missing)
            {
                if (BroadcastCode.RowOf(token[0]) < 0) return false;
                letter = token[0];
            }
            int? number = null;
            if (token[1] != Missing || token[2] != Missing)
            {
                if (!IsDigit(token[1]) || !IsDigit(token[2])) return false;
                var n = (token[1] - '0') * 10 + (token[2] - '0');
                if (n / 10 > 2 || n % 10 is < 1 or > 5) return false;
                number = n;
            }
            if (letter is null && number is null) return false;
            if (letter is { } l && number is { } m && !BroadcastCode.IsValid(new BroadcastPair(l, m))) return false;
            for (var j = 0; j < i; j++)
            {
                if (letter is not null && result[j].Letter == letter) return false;
                if (number is not null && result[j].Number == number) return false;
            }
            result[i] = new BroadcastSlot(letter, number);
        }
        slots = result;
        return true;
    }

    // ---- Win the Truth: <2|4>|<round 1>|<round 2>|<round 3>, a device room.sign.digit with '_' for a missing part ----

    /// <summary>
    /// Each round lists its devices by position, one space between; an empty device is <c>_._._</c>, and the empty
    /// devices after the last filled one are left out. Null when no device has any part.
    /// </summary>
    public static string? FormatTruth(int devices, IReadOnlyList<IReadOnlyList<TruthSlot?>> rounds)
    {
        if (devices is not (2 or 4)) throw new ArgumentOutOfRangeException(nameof(devices), "A Win the Truth draft has 2 or 4 devices.");
        if (rounds.Count != TruthCode.RoundCount) throw new ArgumentException("A Win the Truth draft has three rounds.", nameof(rounds));
        if (rounds.All(round => round.All(TruthSlot.IsBlank))) return null;
        return devices.ToString(CultureInfo.InvariantCulture) + "|" + string.Join('|', rounds.Select(round =>
        {
            var last = -1;
            for (var i = 0; i < round.Count; i++) if (!TruthSlot.IsBlank(round[i])) last = i;
            return string.Join(' ', round.Take(last + 1).Select(FormatDevice));
        }));
    }

    public static bool TryParseTruth(string? text, out TruthDraft draft)
    {
        draft = null!;
        if (text is null) return false;
        var parts = text.Split('|');
        if (parts.Length != TruthCode.RoundCount + 1) return false;
        if (parts[0] != "2" && parts[0] != "4") return false;
        var devices = parts[0] == "2" ? 2 : 4;
        var rounds = new List<IReadOnlyList<TruthSlot?>>();
        var any = false;
        for (var r = 1; r <= TruthCode.RoundCount; r++)
        {
            var slots = new List<TruthSlot?>();
            if (parts[r].Length > 0)
            {
                foreach (var token in parts[r].Split(' '))
                {
                    if (!TryParseDevice(token, out var slot)) return false;
                    slots.Add(slot);
                    any |= slot is not null;
                }
            }
            if (slots.Count > devices) return false;
            rounds.Add(slots);
        }
        if (!any) return false;
        draft = new TruthDraft(devices, rounds);
        return true;
    }

    static string FormatDevice(TruthSlot? slot) =>
        (slot?.Room ?? MissingText) + "." + (slot?.Sign ?? MissingText) + "."
        + (slot?.Digit is { } digit ? digit.ToString(CultureInfo.InvariantCulture) : MissingText);

    // Room keys compare case-insensitively and come back in the list's spelling; sign keys come back lower case.
    // A device with no part is null (an empty slot).
    static bool TryParseDevice(string token, out TruthSlot? slot)
    {
        slot = null;
        var bits = token.Split('.');
        if (bits.Length != 3) return false;
        string? room = null;
        if (bits[0] != MissingText)
        {
            if (TruthCode.Room(bits[0]) is not { } known) return false;
            room = known.Key;
        }
        string? sign = null;
        if (bits[1] != MissingText)
        {
            sign = bits[1].ToLowerInvariant();
            if (!TruthCode.Signs.Contains(sign)) return false;
        }
        int? digit = null;
        if (bits[2] != MissingText)
        {
            if (bits[2].Length != 1 || bits[2][0] < '1' || bits[2][0] > '9') return false;
            digit = bits[2][0] - '0';
        }
        if (room is not null || sign is not null || digit is not null) slot = new TruthSlot(room, sign, digit);
        return true;
    }

    // ---- Decoder: one box per station in shown order, "<symbol|_> <3 characters>" joined by " · " ----

    /// <summary>
    /// Fixed symbols are always written; a pick station writes its symbol or <c>_</c>. Null when no digit is set and no
    /// pick station holds a symbol.
    /// </summary>
    public static string? FormatDecoder(string trialId, IReadOnlyList<DecoderBoxDraft> boxes)
    {
        var trial = DecoderCode.For(trialId) ?? throw new ArgumentException("Not a Decoder trial.", nameof(trialId));
        if (boxes.Count > trial.Stations.Count) throw new ArgumentException("More boxes than stations.", nameof(boxes));
        var any = false;
        var texts = new List<string>();
        for (var i = 0; i < boxes.Count; i++)
        {
            var box = boxes[i];
            if (box.Digits.Count != 3) throw new ArgumentException("A Decoder box has three digits.", nameof(boxes));
            var station = trial.Stations[i];
            var symbol = station.Symbol ?? box.Symbol;
            if (station.Symbol is null && symbol is not null) any = true;
            if (box.Digits.Any(d => d is not null)) any = true;
            texts.Add((symbol ?? MissingText) + " " + string.Concat(box.Digits.Select(d => d is { } v ? (char)('0' + v) : Missing)));
        }
        return any ? string.Join(" · ", texts) : null;
    }

    public static bool TryParseDecoder(string trialId, string? text, out DecoderBoxDraft[] boxes)
    {
        boxes = Array.Empty<DecoderBoxDraft>();
        if (text is null || DecoderCode.For(trialId) is not { } trial) return false;
        var pieces = text.Split(" · ");
        var fixedCount = trial.MinParts == trial.Stations.Count;
        if (fixedCount ? pieces.Length != trial.Stations.Count : pieces.Length < trial.MinParts || pieces.Length > trial.Stations.Count) return false;
        var result = new DecoderBoxDraft[pieces.Length];
        var picked = new HashSet<string>(StringComparer.Ordinal);
        var any = false;
        for (var i = 0; i < pieces.Length; i++)
        {
            var tokens = pieces[i].Split(' ');
            if (tokens.Length != 2 || tokens[1].Length != 3) return false;
            var station = trial.Stations[i];
            string? symbol;
            if (station.Symbol is { } fixedSymbol)
            {
                if (tokens[0] != fixedSymbol) return false;
                symbol = fixedSymbol;
            }
            else if (tokens[0] == MissingText) symbol = null;
            else
            {
                if (!station.Choices.Contains(tokens[0], StringComparer.Ordinal) || !picked.Add(tokens[0])) return false;
                symbol = tokens[0];
                any = true;
            }
            var digits = new int?[3];
            for (var d = 0; d < 3; d++)
            {
                var c = tokens[1][d];
                if (c == Missing) continue;
                if (!IsDigit(c)) return false;
                digits[d] = c - '0';
                any = true;
            }
            result[i] = new DecoderBoxDraft(symbol, digits);
        }
        if (!any) return false;
        boxes = result;
        return true;
    }

    // ---- Free text: the box text as typed; empty or white space only is no draft ----

    public static string? FormatFreeText(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;

    public static bool TryParseFreeText(string? text, out string value)
    {
        value = text ?? "";
        return !string.IsNullOrWhiteSpace(text);
    }

    static bool IsDigit(char c) => c is >= '0' and <= '9';
}
