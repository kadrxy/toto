using System.Windows;

namespace TrialsOverlay.App;

/// <summary>
/// What an overlay window holds: a drawn element and the size its window needs. <see cref="Body"/> is the visible part (the pill's
/// body, the panel's plate); <see cref="ExtentChanged"/> gives its size in DIPs after every change of content.
/// </summary>
public interface IOverlayContent
{
    FrameworkElement Body { get; }

    event Action<Size>? ExtentChanged;
}
