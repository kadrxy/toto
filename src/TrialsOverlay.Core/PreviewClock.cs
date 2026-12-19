namespace TrialsOverlay.Core;

// The clock of the --preview cycle. It follows real time but stands still for HoldSeconds after the player last used the
// window, so a half-typed code or an open REF field is not reset by the next sample trial. Pure: times are passed in.
public sealed class PreviewClock
{
    public const int HoldSeconds = 60;

    DateTime _at;
    TimeSpan _elapsed;
    DateTime _holdUntil;

    public PreviewClock(DateTime start)
    {
        _at = start;
        _holdUntil = start;
    }

    // The player used the window at `now`: the clock stands still until HoldSeconds after it.
    public void Hold(DateTime now)
    {
        Advance(now);
        var until = (now > _at ? now : _at).AddSeconds(HoldSeconds);
        if (until > _holdUntil) _holdUntil = until;
    }

    // Elapsed preview time; never decreases, whatever order the times come in.
    public TimeSpan Elapsed(DateTime now)
    {
        Advance(now);
        return _elapsed;
    }

    void Advance(DateTime now)
    {
        if (now <= _at) return;
        var held = _holdUntil > _at ? (now < _holdUntil ? now : _holdUntil) - _at : TimeSpan.Zero;
        _elapsed += now - _at - held;
        _at = now;
    }
}
