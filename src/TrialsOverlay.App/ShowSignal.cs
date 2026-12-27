using System.IO;
using System.Threading;

namespace TrialsOverlay.App;

/// <summary>
/// The show request of a second start: the named auto-reset event <c>Local\TrialsOverlay.Show</c>. A plain second start sets it
/// (<see cref="Send"/>) and exits; the running app takes it on its 250 ms tick (<see cref="Taken"/>) and shows its window.
/// </summary>
internal sealed class ShowSignal : IDisposable
{
    const string Name = @"Local\TrialsOverlay.Show";

    readonly EventWaitHandle signal;

    ShowSignal(EventWaitHandle signal) => this.signal = signal;

    /// <summary>
    /// The running app's side: creates the event, or opens it while an instance that is closing still holds it. Null when it cannot (the
    /// cases <see cref="Send"/> lists): the app then runs without it, and a second start only exits.
    /// </summary>
    public static ShowSignal? TryCreate()
    {
        try
        {
            return new ShowSignal(new EventWaitHandle(false, EventResetMode.AutoReset, Name));
        }
        catch (Exception e) when (Unavailable(e))
        {
            return null;
        }
    }

    /// <summary>A second start's side: sets the event when the running app has one (an older version has none); never throws for the cases <see cref="Unavailable"/> lists.</summary>
    public static void Send()
    {
        try
        {
            if (!EventWaitHandle.TryOpenExisting(Name, out var running)) return;
            using (running) running.Set();
        }
        catch (Exception e) when (Unavailable(e))
        {
            // The second start exits either way: a show it could not ask for is not a failure.
        }
    }

    // Why the event cannot be had, each a reason to go on without it: UnauthorizedAccessException, an event of that name exists that this
    // user may not open or set (another user's, or one made with a stricter access list); WaitHandleCannotBeOpenedException, an object of
    // another kind holds the name; IOException, any other Win32 error on the name. A second start that comes between the running app's
    // mutex and its event finds no event and returns: its request is lost, which is accepted.
    static bool Unavailable(Exception e) => e is UnauthorizedAccessException or IOException or WaitHandleCannotBeOpenedException;

    /// <summary>Whether a second start asked since the last call (taking the request resets the event).</summary>
    public bool Taken() => signal.WaitOne(0);

    public void Dispose() => signal.Dispose();
}
