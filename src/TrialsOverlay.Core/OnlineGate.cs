namespace TrialsOverlay.Core;

public enum GateState { Open, Login, NoRole, Offline }

/// <summary>Whether the app opens (spec "App behaviour", gate).</summary>
public static class OnlineGate
{
    /// <summary>How long the app stays open without reaching the server after the last ok answer.</summary>
    public static TimeSpan Grace { get; } = TimeSpan.FromDays(3);

    /// <summary>
    /// No session: <see cref="GateState.Login"/>. With one: the server's answer decides (ok opens, no role, signed out
    /// gives the login). A network failure, or no answer yet (<paramref name="result"/> null), opens while the last ok
    /// answer is less than <see cref="Grace"/> away from <paramref name="nowUtc"/> (either way, so a clock moved back
    /// does not lock or unlock forever), else <see cref="GateState.Offline"/>.
    /// </summary>
    public static GateState Decide(SessionData? session, SessionResult? result, DateTime nowUtc)
    {
        if (session is null) return GateState.Login;
        switch (result?.Status ?? SessionStatus.Offline)
        {
            case SessionStatus.Ok: return GateState.Open;
            case SessionStatus.NoRole: return GateState.NoRole;
            case SessionStatus.SignedOut: return GateState.Login;
            default:
                var age = nowUtc - session.LastOkUtc;
                return age < Grace && age > -Grace ? GateState.Open : GateState.Offline;
        }
    }
}
