using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>What the access view is showing.</summary>
public enum AccessState { Login, Waiting, Offline, Expired, NoServer, NotJoined }

/// <summary>
/// The locked window: a title, one card with the state's line and the buttons that state offers. It only raises events;
/// the gate (phase 2) decides what they do.
/// </summary>
public partial class AccessView : UserControl
{
    AccessState _state = AccessState.Login;
    bool _joining;

    public event Action? LoginRequested;
    public event Action? CancelRequested;
    public event Action? RetryRequested;
    public event Action? JoinRequested;
    public event Action? SignOutRequested;

    /// <summary>True while the consent box is ticked (the login buttons stay disabled until it is).</summary>
    public bool ConsentGiven => ConsentCheck.IsChecked == true;

    public AccessView()
    {
        InitializeComponent();
        PreviewKeyDown += OnKey;
        Show(AccessState.Login);
    }

    /// <summary>The state last shown (a theme switch locks the new shell in it, <see cref="ShellSetup.Carry"/>).</summary>
    public AccessState State => _state;

    /// <summary>Shows one state at once and puts the keyboard focus on its first usable control.</summary>
    public void Show(AccessState state)
    {
        _state = state;
        var login = state is AccessState.Login or AccessState.Expired;
        ConsentCheck.Visibility = login ? Visibility.Visible : Visibility.Collapsed;
        LoginButton.Visibility = login ? Visibility.Visible : Visibility.Collapsed;
        CancelButton.Visibility = state == AccessState.Waiting ? Visibility.Visible : Visibility.Collapsed;
        RetryButton.Visibility = state == AccessState.Offline ? Visibility.Visible : Visibility.Collapsed;
        ButtonRow.Visibility = state == AccessState.NoServer ? Visibility.Collapsed : Visibility.Visible;
        JoinButton.Visibility = state == AccessState.NotJoined ? Visibility.Visible : Visibility.Collapsed;
        // Signed in and still locked: the line stands alone, without the page's title, and the account can be left.
       var signedIn = state == AccessState.NotJoined;
        Title.Visibility = signedIn ? Visibility.Collapsed : Visibility.Visible;
        SignOutButton.Visibility = signedIn ? Visibility.Visible : Visibility.Collapsed;
        Beat();
        ApplyLanguage();
        Dispatcher.BeginInvoke(new Action(FocusFirst), System.Windows.Threading.DispatcherPriority.Input);
    }

    /// <summary>The invite is open in the browser and the app looks whether the account is in the server: the dot beats beside the line.</summary>
    public void ShowJoining(bool joining)
    {
        if (_joining == joining) return;
        _joining = joining;
        Beat();
    }

    void Beat()
    {
        var waits = _state == AccessState.Waiting || (_state == AccessState.NotJoined && _joining);
        WaitDot.Visibility = waits ? Visibility.Visible : Visibility.Collapsed;
        WaitDot.BeginAnimation(OpacityProperty, waits && Motion.Animates
            ? new DoubleAnimation(1, 0.25, new Duration(TimeSpan.FromMilliseconds(600))) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever }
            : null);
    }

    /// <summary>Stops the waiting dot's animation (the view is leaving Waiting without a <see cref="Show"/>).</summary>
    internal void StopMotion() => WaitDot.BeginAnimation(OpacityProperty, null);

    /// <summary>Re-texts the view in the active language (the state, the ticked box and the focus stay).</summary>
    public void ApplyLanguage()
    {
        Title.Text = WindowText.AccessTitle;
        MessageText.Text = _state switch
        {
            AccessState.Login => WindowText.AccessLine,
            AccessState.Waiting => WindowText.AccessWaiting,
            AccessState.Offline => WindowText.AccessOffline,
            AccessState.Expired => WindowText.AccessExpired,
            AccessState.NotJoined => WindowText.AccessNotJoined,
            _ => WindowText.AccessNoServer,
        };
        ConsentCheck.Content = WindowText.AccessConsent;
        LoginButton.Content = WindowText.AccessButton;
        CancelButton.Content = WindowText.AccessCancel;
        RetryButton.Content = WindowText.AccessRetry;
        AutomationProperties.SetName(ConsentCheck, WindowText.AccessConsent);
        AutomationProperties.SetName(LoginButton, WindowText.AccessButton);
        AutomationProperties.SetName(CancelButton, WindowText.AccessCancel);
        AutomationProperties.SetName(RetryButton, WindowText.AccessRetry);
        AutomationProperties.SetName(MessageText, MessageText.Text);
        JoinButton.Content = WindowText.AccessJoin;
        SignOutButton.Content = WindowText.SignOut;
        AutomationProperties.SetName(JoinButton, WindowText.AccessJoin);
        AutomationProperties.SetName(SignOutButton, WindowText.SignOut);
        UpdateEnabled();
    }

    void FocusFirst()
    {
       foreach (UIElement c in new UIElement[] { LoginButton, CancelButton, RetryButton, JoinButton })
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
    void OnJoin(object sender, RoutedEventArgs e) => JoinRequested?.Invoke();
    void OnSignOut(object sender, RoutedEventArgs e) => SignOutRequested?.Invoke();
}
