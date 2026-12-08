namespace TrialsOverlay.Core;

/// <summary>
/// Where the game's hand cursor art goes on a square icon canvas. An icon used as a cursor has its hotspot at its
/// centre, so the hand is drawn at <see cref="HandSize"/> px and shifted until the index fingertip sits at the centre.
/// The canvas is twice the hand, so the shifted hand always fits.
/// </summary>
public readonly record struct CursorCanvas(int HandSize, int Size, int HandLeft, int HandTop)
{
    /// <summary>The index fingertip as fractions of the 128 px art, measured on cursor.webp; cursor_pressed.webp uses the
    /// same point, so a click never jumps.</summary>
    public const double TipX = 0.12, TipY = 0.15;

    const int LogicalSize = 32;
    const int MinHand = 16;
    // The canvas is 2 x hand and an ICO entry holds at most 255 px.
    const int MaxHand = 127;

    /// <summary>The canvas for a window at <paramref name="dpiScale"/> (1 = 96 dpi): the hand is 32 logical px.</summary>
    public static CursorCanvas For(double dpiScale)
    {
        double raw = Math.Round(LogicalSize * dpiScale, MidpointRounding.AwayFromZero);
        int hand = raw >= MaxHand ? MaxHand : raw >= MinHand ? (int)raw : MinHand;
        int left = hand - (int)Math.Round(TipX * hand, MidpointRounding.AwayFromZero);
        int top = hand - (int)Math.Round(TipY * hand, MidpointRounding.AwayFromZero);
        return new CursorCanvas(hand, 2 * hand, left, top);
    }
}
