namespace TrialsOverlay.Core;

public enum OverlayLineKind { Seed, Title, Time, Region, Modifier }

public sealed record OverlayLine(OverlayLineKind Kind, string Text);
