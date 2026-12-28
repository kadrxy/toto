using System.Runtime;
using System.Windows;
using System.Windows.Threading;

namespace TrialsOverlay.App;

/// <summary>
/// Gives the app's garbage back to Windows at the moments that leave much of it and that nobody waits on: once Tasarım's miniatures were
/// drawn, <see cref="PageDelay"/> after the player opened a page and stayed on it, after the start and a theme switch (<see cref="Follow"/>),
/// and <see cref="Delay"/> after the main window was hidden or minimized.
/// Left alone the garbage stays in the app's private memory until the app allocates again, which a quiet window hardly does, and with it
/// every drawing it made. It is one blocking collection each time, so it never runs during a trial, whose data the island and the panel
/// draw as it arrives: it waits for the trial's end. One absence of the window is one collection: a hide after a minimize is no second one,
/// and a window that is back before the delay needs none. A page that left less than <see cref="Worth"/> is not collected for.
/// <para>
/// Beside that it wakes the runtime's finalizer thread every <see cref="WakeDelay"/>, also during a trial: that is where .NET gives back the
/// work memory its compiler set aside (up to 16 MB after the start or a few new pages), at the third wake, and a quiet app has no other reason to wake it.
/// A wake is no collection and takes the window's thread well under a millisecond.
/// </para>
/// </summary>
public sealed class IdleCollector
{
    /// <summary>How long the window has been away before the collection, and how often a trial is looked at again.</summary>
    public static readonly TimeSpan Delay = TimeSpan.FromSeconds(2);

    /// <summary>How long a page has been open before the collection: its opening animation is over, and paging through does not collect.</summary>
    public static readonly TimeSpan PageDelay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// How often the finalizer thread is woken: just over the two seconds within which the runtime takes no notice of another wake. Any
    /// longer and the work memory of several pages opened one after another piles up.
    /// </summary>
    public static readonly TimeSpan WakeDelay = TimeSpan.FromSeconds(2.1);

    /// <summary>The bytes allocated since the last collection from which a page is collected for.</summary>
    public const long Worth = 2 << 20;

    readonly Window window;
    readonly Func<bool> inTrial;
    readonly DispatcherTimer timer;
    bool away;
    bool drawn;   // miniatures were drawn and nothing was collected since
    bool turned;  // a page was opened (or the shell is new) and nothing was collected since
    bool started; // the start is over
    long allocated; // GC.GetTotalAllocatedBytes at the last collection
    bool ended;   // a trial ran at the last tick: the next one still leaves its last data alone

    /// <summary>Watches <paramref name="window"/> from now on (one not shown yet is not hidden by that); <paramref name="inTrial"/> tells whether a trial runs.</summary>
    public IdleCollector(Window window, Func<bool> inTrial)
    {
        this.window = window;
        this.inTrial = inTrial;
        away = Away;
        timer = new DispatcherTimer(DispatcherPriority.Background, window.Dispatcher) { Interval = Delay };
        timer.Tick += OnTick;
        var wake = new DispatcherTimer(DispatcherPriority.Background, window.Dispatcher) { Interval = WakeDelay };
        wake.Tick += (_, _) => GC.WaitForPendingFinalizers();
        wake.Start();
        window.IsVisibleChanged += (_, _) => Look();
        window.StateChanged += (_, _) => Look();
    }

    /// <summary>How many times it collected.</summary>
    public int Collections { get; private set; }

    /// <summary>
    /// Collects after <paramref name="shell"/>'s Tasarım drew its miniatures and after its pages were opened. Every shell the window shows
    /// is followed once built; one that comes after the start (a theme switch) leaves the old shell behind, which is collected for too.
    /// </summary>
    public void Follow(ShellView shell)
    {
        var page = shell.Settings.Design;
        page.MiniaturesDrawn -= OnDrawn;
        page.MiniaturesDrawn += OnDrawn;
        shell.PageOpened -= OnPage;
        shell.PageOpened += OnPage;
        shell.Settings.PageOpened -= OnPage;
        shell.Settings.PageOpened += OnPage;
        if (started) OnPage();
    }

    /// <summary>The start is over: a window it left hidden (the start into the background) is away from now on, and what it built the shell with is garbage.</summary>
    public void Started()
    {
        started = true;
        if (away) Wait(Delay);
        else OnPage();
    }


    /// <summary>
    /// One full, compacting collection that gives the freed memory back. The large blocks are compacted too, which .NET leaves out unless it
    /// is asked each time: a hole a picture left between two of them stays the app's else.
    /// </summary>
    public void Collect()
    {
        drawn = turned = false;
        Collections++;
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(2, GCCollectionMode.Aggressive, true, true);
        allocated = GC.GetTotalAllocatedBytes(false);
    }

    bool Away => !window.IsVisible || window.WindowState == WindowState.Minimized;

    void Look()
    {
        var now = Away;
        if (now == away) return;
        away = now;
        // Back before the collection: none, unless the miniatures' or a page's is still to come.
        if (away || drawn || turned) Wait(Delay);
        else timer.Stop();
    }

    // The page with the pictures is drawn first; during a trial the timer takes over.
    void OnDrawn()
    {
        drawn = true;
        window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            if (!drawn) return;
            if (inTrial()) Wait(Delay);
            else Collect();
        });
    }

    // Another page opened: the wait starts again. A window that is away is collected for anyway.
    void OnPage()
    {
        turned = true;
        if (!away) Wait(PageDelay);
    }

    void Wait(TimeSpan time)
    {
        timer.Stop();
        ended = false;
        timer.Interval = time;
        timer.Start();
    }

    void OnTick(object? sender, EventArgs e)
    {
        if (turned && !away && !drawn && GC.GetTotalAllocatedBytes(false) - allocated < Worth) turned = false;
        // The window came back and the miniatures' collection ran meanwhile, or the page left little: nothing is left to do.
        if (!away && !drawn && !turned)
        {
            timer.Stop();
            return;
        }
        var running = inTrial();
        if (running || ended)
        {
            ended = running;
            timer.Interval = Delay;
            return;
        }
        timer.Stop();
        Collect();
    }
}
