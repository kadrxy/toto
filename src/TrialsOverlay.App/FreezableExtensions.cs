using System.Windows;

namespace TrialsOverlay.App;

/// <summary>Freezes a brush or effect that is built once and shared by many elements.</summary>
internal static class FreezableExtensions
{
    public static T Frozen<T>(this T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
