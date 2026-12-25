// The neutral hook for extra checks of a build: a part of this class in another file may take a command-line mode of its own.
// Without such a part TryRun answers null and the harness goes on with its own modes.

/// <summary>Extra command-line modes a build may add (a partial <see cref="Run"/> in another file).</summary>
static partial class ExtraChecks
{
    /// <summary>Lets an extra part handle <paramref name="args"/>: set <paramref name="exit"/> to the process exit code to claim them.</summary>
    static partial void Run(string[] args, ref int? exit);

    /// <summary>The exit code of an extra mode that claimed <paramref name="args"/>, or null when none did.</summary>
    public static int? TryRun(string[] args)
    {
        int? exit = null;
        Run(args, ref exit);
        return exit;
    }
}
