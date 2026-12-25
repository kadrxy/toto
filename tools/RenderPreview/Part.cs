/// <summary>
/// <c>--part k/n</c> at the end of <c>--live</c>, <c>--seedless</c> or <c>--candidates</c>: this process does every n-th scene, language
/// gate and check of the mode, from the k-th on. The n processes together do exactly what the mode does without it.
/// </summary>
static class Part
{
    static int part = 1;
    static int parts = 1;
    static int step;

    /// <summary>Takes the option off the arguments; null when it is there and is no "k/n" with 1 &lt;= k &lt;= n, or the mode has no parts.</summary>
    public static string[]? Take(string[] args)
    {
        var at = Array.IndexOf(args, "--part");
        if (at < 0) return args;
        if (at != args.Length - 2 || args[0] is not ("--live" or "--seedless" or "--candidates")) return null;
        var numbers = args[at + 1].Split('/');
        if (numbers.Length != 2 || !int.TryParse(numbers[0], out part) || !int.TryParse(numbers[1], out parts) || part < 1 || part > parts) return null;
        return args[..at];
    }

    /// <summary>This part's scenes or gates, in their order.</summary>
    public static IEnumerable<T> Of<T>(IEnumerable<T> all) => all.Where((_, i) => i % parts == part - 1);

    /// <summary>Runs the check when it is this part's; its BAD count, 0 when it is another part's.</summary>
    public static int Check(Func<int> check) => step++ % parts == part - 1 ? check() : 0;

    /// <summary>Runs a check that throws on its first BAD line, when it is this part's.</summary>
    public static void Check(Action check)
    {
        if (step++ % parts == part - 1) check();
    }
}
