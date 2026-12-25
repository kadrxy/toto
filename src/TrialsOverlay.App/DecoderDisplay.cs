using System.Windows;
using System.Windows.Controls;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// A stored Decoder code: the parts in canonical order, one read-only <see cref="DecoderStation"/> each (named stations for
/// the Shipping Yard trial, none for the others). A code that does not parse shows nothing.
/// </summary>
public sealed class DecoderDisplay : UserControl, ILookable, IShapeable, ILanguageAware
{
    readonly StackPanel row = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
    readonly List<DecoderStation> stations = new();
    CodeLook? look; // null until the first SetLook: the stations draw nothing before it

    public DecoderDisplay()
    {
        Content = row;
    }

    /// <summary>The look the control is drawn in.</summary>
    public CodeLook Look => look ?? CodeLook.Dark;

    /// <summary>The Narrow shape is stored but drawn like Wide until design 6 arranges it.</summary>
    public CodeShape Shape { get; private set; }

    public void SetShape(CodeShape shape) => Shape = shape;

    public void SetLook(CodeLook newLook)
    {
        look = newLook;
        foreach (var station in stations) station.SetLook(newLook);
    }

    public void ApplyLanguage()
    {
        foreach (var station in stations) station.ApplyLanguage();
    }

    /// <summary>Shows a stored code of <paramref name="trialId"/>; a code that does not parse shows nothing.</summary>
    public void Show(string trialId, string code)
    {
        row.Children.Clear();
        stations.Clear();
        if (DecoderCode.For(trialId) is not { } trial || !DecoderCode.TryParse(trialId, code, out var value)) return;
        var gap = trial.Pad == DecoderPad.Row ? 14 : 20;
        var parts = DecoderCode.DisplayParts(trial, value.Parts);
        for (var i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            var station = new DecoderStation(trial.Stations[i].Place, false) { Margin = new Thickness(i == 0 ? 0 : gap, 0, 0, 0) };
            station.Show(part.Symbol, part.Digits.Select(c => (int?)(c - '0')).ToArray(), false, null, false);
            if (look is { } shown) station.SetLook(shown);
            stations.Add(station);
            row.Children.Add(station);
        }
    }
}
