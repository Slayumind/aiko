using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Shell;
using Aiko.Core.Series;

namespace Aiko.App;

/// What an Office window shows: the page of a card or of a release.
interface IOfficePage
{
    /// The words of the window in the taskbar and the Alt+Tab list.
    string WindowTitle { get; }

    /// Draws the page again from the store. A page whose card or release is gone closes its window.
    void Refresh();

    /// Closes the question over the page, if one is open.
    bool CloseQuestion();

    /// A key went down in the window: true when the page did something with it. typing: a field
    /// that takes text has the keyboard.
    bool PressKey(Key key, ModifierKeys modifiers, bool repeat, bool typing);

    /// A key went up, for a hold of Enter.
    void ReleaseKey(Key key);
}

/// The window of one card or one release: a document in one column (D-479, D-481, D-515). It
/// belongs to the terminal window, cannot be minimized or maximized, and closes by its cross or Esc:
/// a minimized one would be a hidden window, and Aiko keeps a window only while it is needed. It
/// goes when the Office closes, and when what it shows is archived or deleted, here or by an agent.
///
/// It keeps the styles of an ordinary window, as the terminal window does. Taking the minimize and
/// maximize boxes off the style after the window was made let Windows draw its own caption buttons
/// and frame line over the bar (AIKO-583), so the window refuses these commands instead.
sealed class OfficeWindow : Window
{
    /// The open windows by scene, environment and what they show: each environment counts its own
    /// cards, so card 12 of one is not card 12 of the other.
    private static readonly Dictionary<(OfficeScene Scene, string Key), OfficeWindow> Shown = [];

    private readonly IOfficePage _page;

    private OfficeWindow(OfficeScene scene, OfficeStore store, string key, Func<Action, FrameworkElement> page, Window owner)
    {
        Owner = owner;
        Width = 640;
        Height = 560;
        MinWidth = 420;
        MinHeight = 320;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Tokens.Brush("Background");
        UseLayoutRounding = true;
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = OfficeDocumentPage.BarHeight,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(0),
            UseAeroCaptionButtons = false,

            // The default radius gives the window a rounded region that cuts the corners of its
            // line (AIKO-583). Square, the line goes round all four corners.
            CornerRadius = new CornerRadius(0),
        });

        // The window draws no frame of the system, so its edge is the line of the floating panels:
        // without it the card ran into the deck under it on the same dark ground.
        var content = page(Close);
        _page = (IOfficePage)content;
        Title = _page.WindowTitle;
        Content = new PixelBorder { BorderBrush = Tokens.Brush("Hairline"), BorderThickness = new Thickness(1), Child = content };

        store.Changed += Follow;
        scene.Unloaded += SceneLeft;
        SourceInitialized += (_, _) =>
        {
            var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            source?.AddHook(RefuseSizeCommands);
        };
        StateChanged += (_, _) =>
        {
            if (WindowState != WindowState.Normal)
            {
                WindowState = WindowState.Normal;
            }
        };

        // When an active owned window closes, Windows may give the focus to another app, and Aiko
        // goes behind it. The owner takes the focus back first.
        Closing += (_, _) =>
        {
            if (IsActive)
            {
                Owner?.Activate();
            }
        };

        // Esc closes the question first; a field that takes Esc back for its own text keeps it;
        // otherwise Esc closes the window. The other keys of the keys line go to the page.
        PreviewKeyDown += (_, e) => e.Handled = InputKeys.IsKey(e.Key, InputAction.Back)
            ? _page.CloseQuestion()
            : _page.PressKey(e.Key, Keyboard.Modifiers, e.IsRepeat, Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase);
        PreviewKeyUp += (_, e) => _page.ReleaseKey(e.Key);
        KeyDown += (_, e) =>
        {
            if (InputKeys.IsKey(e.Key, InputAction.Back) && !e.Handled)
            {
                e.Handled = true;
                Close();
            }
        };
        Closed += (_, _) =>
        {
            store.Changed -= Follow;
            scene.Unloaded -= SceneLeft;
            Shown.Remove((scene, key));
        };
    }

    /// Opens the window of a card of an environment, or brings the open one forward.
    public static void OpenCard(OfficeScene scene, OfficeStore store, int number, Window owner)
    {
        if (store.Office.FindCard(number) is not null)
        {
            Open(scene, store, store.Environment.Name + ":card:" + number, close => new OfficeCardPage(scene, store, number, close), owner);
        }
    }

    /// Opens the window of a release or a goal, or brings the open one forward.
    public static void OpenRelease(OfficeScene scene, OfficeStore store, int number, Window owner)
    {
        if (store.Office.FindRelease(number) is not null)
        {
            Open(scene, store, store.Environment.Name + ":release:" + number, close => new OfficeReleasePage(scene, store, number, null, close), owner);
        }
    }

    /// Opens the window of a new release in a deck, or in a deck chosen in the window when there is
    /// none yet. One new release is made at a time.
    public static void NewRelease(OfficeScene scene, OfficeStore store, string? deck, Window owner) =>
        Open(scene, store, "release:new", close => new OfficeReleasePage(scene, store, null, deck, close), owner);

    private static void Open(OfficeScene scene, OfficeStore store, string key, Func<Action, FrameworkElement> page, Window owner)
    {
        if (Shown.TryGetValue((scene, key), out var open))
        {
            open.Activate();
            return;
        }

        var window = new OfficeWindow(scene, store, key, page, owner);
        Shown[(scene, key)] = window;
        window.Show();
    }

    private void Follow()
    {
        _page.Refresh();
        Title = _page.WindowTitle;
    }

    private void SceneLeft(object sender, RoutedEventArgs e) => Close();

    private const int SystemCommand = 0x0112;
    private const int CommandMask = 0xFFF0;
    private const int Minimize = 0xF020;
    private const int Maximize = 0xF030;

    /// No minimize and no maximize, also not from the keyboard, the system menu or a double click on
    /// the bar. A drag to the top of the screen is put back to normal by StateChanged.
    private IntPtr RefuseSizeCommands(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == SystemCommand && ((int)wParam & CommandMask) is Minimize or Maximize)
        {
            handled = true;
        }

        return IntPtr.Zero;
    }
}
