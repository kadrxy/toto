namespace TrialsOverlay.App;

/// <summary>
/// Coalesces the island's redraws. A tick draws at once (<see cref="Draw"/>) and cancels any request still waiting; a change that
/// arrives between ticks (the code section raising its snapshot during <c>Render</c>, a key, a save) is only a request: it is
/// posted once and draws later with the newest facts, unless a tick drew first. So a state that ends in one tick is drawn once,
/// with the new facts, never once with the old.
/// </summary>
public sealed class RedrawGate
{
    readonly Action<Action> post;
    readonly Action draw;
    bool pending;
    bool queued;
    bool drawing;

    /// <param name="post">Runs an action later on the UI thread (the dispatcher).</param>
    /// <param name="draw">Draws the island from the newest facts.</param>
    public RedrawGate(Action<Action> post, Action draw)
    {
        this.post = post;
        this.draw = draw;
    }

    /// <summary>Asks for a redraw soon; a tick that draws first makes it unnecessary. Ignored while a draw is running.</summary>
    public void Request()
    {
        if (drawing) return;
        pending = true;
        if (queued) return;
        queued = true;
        post(Run);
    }

    /// <summary>Draws now (a tick) and cancels the waiting request.</summary>
    public void Draw()
    {
        pending = false;
        Invoke();
    }

    void Run()
    {
        queued = false;
        if (!pending) return;
        pending = false;
        Invoke();
    }

    void Invoke()
    {
        if (drawing) return;
        drawing = true;
        try { draw(); }
        finally { drawing = false; }
    }
}
