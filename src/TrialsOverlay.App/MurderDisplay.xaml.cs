using System.Windows.Controls;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The three KILLER / WEAPON / ROOM machines showing a stored murder code.</summary>
public partial class MurderDisplay : UserControl, ILookable
{
    static readonly double[] PaperTilt = { -0.8, 0.9, -0.4 };

    readonly MurderMachine[] machines;

    public MurderDisplay()
    {
        InitializeComponent();
        string[] signs = { WindowText.MurderKiller, WindowText.MurderWeapon, WindowText.MurderRoom };
        machines = new MurderMachine[3];
        for (var i = 0; i < 3; i++)
        {
            machines[i] = new MurderMachine(signs[i], PaperTilt[i]);
            if (i > 0) machines[i].Margin = new System.Windows.Thickness(24, 0, 0, 0);
            machines[i].SetState(null, false, false);
            MachinesPanel.Children.Add(machines[i]);
        }
    }

    /// <summary>The look the control is drawn in.</summary>
    public CodeLook Look { get; private set; }

    /// <summary>
    /// <see cref="CodeLook.Dark"/> is the stage 1 drawing; <see cref="CodeLook.Paper"/> draws ink boxes on paper,
    /// <see cref="CodeLook.Glass"/> glass plates. The machines draw nothing before the first call. Changing the look keeps the
    /// control's state.
    /// </summary>
    public void SetLook(CodeLook look)
    {
        Look = look;
        for (var i = 0; i < 3; i++)
        {
            machines[i].SetLook(look);
            if (i > 0) machines[i].Margin = new System.Windows.Thickness(LookTokens.Pick<double>(look, 24, 40, 24), 0, 0, 0);
        }
    }

    /// <summary>Shows a stored code such as "266". A code that does not parse shows empty screens.</summary>
    public void Show(string code)
    {
        var ok = MurderCode.TryParse(code, out var digits);
        for (var i = 0; i < 3; i++) machines[i].SetState(ok ? digits[i] : null, false, false);
    }
}
