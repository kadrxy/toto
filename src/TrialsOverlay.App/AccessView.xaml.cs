using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>What the access view is showing.</summary>
public enum AccessState { Login, Waiting, NoRole, Offline, Expired, NoServer }

/// <summary>
/// The locked window: a plate, one card with the state's line and the buttons that state offers. It only raises events;
/// the gate (phase 2) decides what they do.
/// </summary>
public partial class AccessView : UserControl
{
    AccessState _state = AccessState.Login;

    public event Action? LoginRequested;
    public event Action? CancelRequested;
    public event Action? RetryRequested;
    public event Action? OtherAccountRequested;

    /// <summary>True while the consent box is ticked (the login buttons stay disabled until it is).</summary>
    public bool ConsentGiven => ConsentCheck.IsChecked == true;

    public AccessView()
    {
        InitializeComponent();
        PlateImage.Source = Art.Image(ArtNames.BlackveilMedium);
        PreviewKeyDown += OnKey;
        Show(AccessState.Login);
    }

    /// <summary>Shows one state at once and puts the keyboard focus on its first usable control.</summary>
    public void Show(AccessState state)
    {
        _state = state;
        var login = state is AccessState.Login or AccessState.Expired;
        ConsentCheck.Visibility = login ? Visibility.Visible : Visibility.Collapsed;
        LoginButton.Visibility = login ? Visibility.Visible : Visibility.Collapsed;
        CancelButton.Visibility = state == AccessState.Waiting ? Visibility.Visible : Visibility.Collapsed;
        RetryButton.Visibility = state == AccessState.Offline ? Visibility.Visible : Visibility.Collapsed;
        OtherButton.Visibility = state == AccessState.NoRole ? Visibility.Visible : Visibility.Collapsed;
        ButtonRow.Visibility = state == AccessState.NoServer ? Visibility.Collapsed : Visibility.Visible;
        WaitDot.Visibility = state == AccessState.Waiting ? Visibility.Visible : Visibility.Collapsed;
        if (state == AccessState.Waiting && Motion.Animates)
            WaitDot.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.25, new Duration(TimeSpan.FromMilliseconds(600)))
            { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
        else WaitDot.BeginAnimation(OpacityProperty, null);
        ApplyLanguage();
        Dispatcher.BeginInvoke(new Action(FocusFirst), System.Windows.Threading.DispatcherPriority.Input);
    }

    /// <summary>Stops the waiting dot's animation (the view is leaving Waiting without a <see cref="Show"/>).</summary>
    internal void StopMotion() => WaitDot.BeginAnimation(OpacityProperty, null);

    /// <summary>Re-texts the view in the active language (the state, the ticked box and the focus stay).</summary>
    public void ApplyLanguage()
    {
        PlateTitle.Text = WindowText.AccessTitle;
        MessageText.Text = _state switch
        {
            AccessState.Login => WindowText.AccessLine,
            AccessState.Waiting => WindowText.AccessWaiting,
            AccessState.NoRole => WindowText.AccessNoRole,
            AccessState.Offline => WindowText.AccessOffline,
            AccessState.Expired => WindowText.AccessExpired,
            _ => WindowText.AccessNoServer,
        };
        ConsentCheck.Content = WindowText.AccessConsent;
        LoginButton.Content = WindowText.AccessButton;
        CancelButton.Content = WindowText.AccessCancel;
        RetryButton.Content = WindowText.AccessRetry;
        OtherButton.Content = WindowText.AccessOtherAccount;
        AutomationProperties.SetName(ConsentCheck, WindowText.AccessConsent);
        AutomationProperties.SetName(LoginButton, WindowText.AccessButton);
        AutomationProperties.SetName(CancelButton, WindowText.AccessCancel);
        AutomationProperties.SetName(RetryButton, WindowText.AccessRetry);
        AutomationProperties.SetName(OtherButton, WindowText.AccessOtherAccount);
        AutomationProperties.SetName(MessageText, MessageText.Text);
        UpdateEnabled();
    }

    void FocusFirst()
    {
        foreach (UIElement c in new UIElement[] { LoginButton, CancelButton, RetryButton, OtherButton })
            if (c.Visibility == Visibility.Visible && c.IsEnabled) { c.Focus(); return; }
        if (ConsentCheck.Visibility == Visibility.Visible) ConsentCheck.Focus();
    }

    void UpdateEnabled() => LoginButton.IsEnabled = ConsentGiven;

    void OnConsentChanged(object sender, RoutedEventArgs e) => UpdateEnabled();

    void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _state == AccessState.Waiting)
        {
            e.Handled = true;
            CancelRequested?.Invoke();
        }
    }

    void OnLogin(object sender, RoutedEventArgs e)
    {
        if (ConsentGiven) LoginRequested?.Invoke();
    }

    void OnCancel(object sender, RoutedEventArgs e) => CancelRequested?.Invoke();
    void OnRetry(object sender, RoutedEventArgs e) => RetryRequested?.Invoke();
    void OnOther(object sender, RoutedEventArgs e) => OtherAccountRequested?.Invoke();
}
