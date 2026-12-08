namespace TrialsOverlay.Core;

/// <summary>What the vote row does after a vote answer (<see cref="VoteQueue.Answer"/>).</summary>
public enum VoteStepKind
{
    /// <summary>Nothing (no request in flight for the key).</summary>
    None,

    /// <summary>The answer to the last request sent: its counts go into the row (<see cref="AnswerStore.ApplyVoteCounts"/>).</summary>
    Apply,

    /// <summary>Another vote was pressed meanwhile: send it now (one request at a time per key).</summary>
    Send,

    /// <summary>The server did not count the vote: the row goes back to <see cref="VoteStep.Meta"/>
    /// (<see cref="AnswerStore.RestoreMeta"/>) and a codes sync follows.</summary>
    Restore,
}

/// <summary>One step of the vote row after an answer: <see cref="Code"/> is the community code it is for; <see cref="Vote"/>
/// the vote to apply or send; <see cref="Up"/> / <see cref="Down"/> the server's counts (Apply, never below 0);
/// <see cref="Meta"/> the row to put back (Restore).</summary>
public sealed record VoteStep(VoteStepKind Kind, string Code = "", CodeVote Vote = CodeVote.None, int Up = 0, int Down = 0, CodeMeta? Meta = null)
{
    public static VoteStep None { get; } = new(VoteStepKind.None);
}

/// <summary>
/// The vote requests of the vote row (spec B; review M2, M3): at most one in flight per (trial, seed), keys compared
/// without case. A burst starts with a press while nothing is in flight for the key (it is sent at once) and ends with
/// the answer to the last request sent. A press during a burst only records the latest wanted vote (the store already
/// shows it); the answer to the request in flight then sends that vote when it differs from the one sent, so presses
/// reach the server one at a time and in order. Only the answer to the last request applies its counts, so an older
/// answer never overwrites a newer row. A vote the server did not count (stale, no code, failed) ends the burst and
/// gives back the row as it was before the burst, or as the server last counted it; except a stale answer for an old
/// code when the latest press was on the new code a codes sync brought: that press is sent. Pure state: the caller sends,
/// awaits and changes the store; a sign-out starts a new queue, so answers still on the way find nothing in it.
/// </summary>
public sealed class VoteQueue
{
    sealed class Burst(CodeMeta baseline, string code, CodeVote vote)
    {
        public CodeMeta Baseline = baseline; // the row before the burst, then as the server counted the last vote
        public string Code = code;           // the community code the latest press was for
        public CodeVote Wanted = vote;       // the latest press
        public string SentCode = code;       // the request in flight
        public CodeVote Sent = vote;
    }

    readonly Dictionary<string, Burst> _bursts = new(StringComparer.OrdinalIgnoreCase);

    static string Key(string trial, string seed) => trial + "\n" + seed;

    /// <summary>
    /// A press whose optimistic change the store already shows: <paramref name="before"/> is the row before that change,
    /// <paramref name="wanted"/> the vote now wanted on <paramref name="code"/>. True: nothing was in flight for the key,
    /// send <paramref name="wanted"/> now. False: a request is in flight; the vote waits for its answer.
    /// </summary>
    public bool Press(string trial, string seed, string code, CodeMeta before, CodeVote wanted)
    {
        var key = Key(trial, seed);
        if (_bursts.TryGetValue(key, out var burst))
        {
            // A codes sync changed the community code meanwhile: its row starts over from this press.
            if (!string.Equals(burst.Code, code, StringComparison.OrdinalIgnoreCase)) burst.Baseline = before;
            burst.Code = code;
            burst.Wanted = wanted;
            return false;
        }
        _bursts[key] = new Burst(before, code, wanted);
        return true;
    }

    /// <summary>True while a request for (trial, seed) is in flight.</summary>
    public bool InFlight(string trial, string seed) => _bursts.ContainsKey(Key(trial, seed));

    /// <summary>The answer to the request in flight for (trial, seed): what to do next (see <see cref="VoteStepKind"/>).</summary>
    public VoteStep Answer(string trial, string seed, VoteResult result)
    {
        var key = Key(trial, seed);
        if (!_bursts.TryGetValue(key, out var burst)) return VoteStep.None;
        var sameCode = string.Equals(burst.Code, burst.SentCode, StringComparison.OrdinalIgnoreCase);
        // The old code's request is stale because a codes sync brought a new code, and the latest press was on that new
        // code (review S2d-r2 M1): send it, the burst goes on with the new code's baseline.
        if (result.Status == VoteStatus.Stale && !sameCode)
        {
            burst.SentCode = burst.Code;
            burst.Sent = burst.Wanted;
            return new VoteStep(VoteStepKind.Send, burst.Code, burst.Wanted);
        }
        if (result.Status != VoteStatus.Voted)
        {
            _bursts.Remove(key);
            return new VoteStep(VoteStepKind.Restore, burst.Code, Meta: burst.Baseline);
        }
        var (up, down) = (Math.Max(0, result.Up), Math.Max(0, result.Down));
        if (sameCode && burst.Wanted == burst.Sent)
        {
            _bursts.Remove(key);
            return new VoteStep(VoteStepKind.Apply, burst.SentCode, burst.Sent, up, down);
        }
        // Counted, but a newer press waits: the server's row for this code is now the one to go back to.
        if (sameCode) burst.Baseline = burst.Baseline with { Up = up, Down = down, Mine = burst.Sent };
        burst.SentCode = burst.Code;
        burst.Sent = burst.Wanted;
        return new VoteStep(VoteStepKind.Send, burst.Code, burst.Wanted);
    }

    /// <summary>Ends the burst for (trial, seed) without an answer (the next vote cannot be sent): its baseline, or null when
    /// nothing was in flight.</summary>
    public CodeMeta? Drop(string trial, string seed)
    {
        var key = Key(trial, seed);
        if (!_bursts.TryGetValue(key, out var burst)) return null;
        _bursts.Remove(key);
        return burst.Baseline;
    }
}
