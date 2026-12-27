namespace TrialsOverlay.Core;

/// <summary>Steps that must each run although an earlier one throws, with the reason a failure shows.</summary>
public static class Steps
{
    /// <summary>
    /// Runs every step in order, each in its own try, so a throw neither skips a later step nor goes further up: the first
    /// failure's <see cref="Reason"/>, or null when every step ran.
    /// </summary>
    public static string? RunEach(params Action[] steps)
    {
        string? failed = null;
        foreach (var step in steps)
        {
            try { step(); }
            catch (Exception e) { failed ??= Reason(e); }
        }
        return failed;
    }

    /// <summary>The reason a failure shows: its message, or its type's name when the message is blank.</summary>
    public static string Reason(Exception e) => string.IsNullOrWhiteSpace(e.Message) ? e.GetType().Name : e.Message;
}
