/// <summary>
/// How many SWITCH-GATE lines said DIFF in this run. Every place that prints a SWITCH-GATE line calls <see cref="Report"/>;
/// <c>Program</c> makes the exit code non-zero when the count is above 0, whichever mode ran (after every line is printed).
/// </summary>
static class GateDiffs
{
    public static int Count { get; private set; }

    /// <summary>Prints <c>SWITCH-GATE same|DIFF &lt;name&gt;</c> and counts a DIFF.</summary>
    public static void Report(bool same, string name)
    {
        if (!same) Count++;
        Console.WriteLine("SWITCH-GATE " + (same ? "same" : "DIFF") + " " + name);
    }
}
