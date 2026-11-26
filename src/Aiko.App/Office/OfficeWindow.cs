using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Shell;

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
    private static readonly Dictionary<(OfficeScene Scene, string Key), OfficeWindow> Shown = [];

    private readonly OfficeScene _scene;
    private readonly IOfficePage _page;
    private readonly PixelBorder _edge;

    private OfficeWindow(OfficeScene scene, string key, Func<Action, FrameworkElement> page, Window owner)
    {
        _scene = scene;
        Owner = owner;
        Width = 640;
        Height = 680;
        MinWidth = 420;
        MinHeight = 320;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Tokens.Brush("Background");
        UseLayoutRounding = true;
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = OfficeCardPage.BarHeight,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(0),
            UseAeroCaptionButtons = false,
        });

        // The window draws no frame of the system, so its edge is the line of the floating panels:
        // without it the card ran into the deck under it on the same dark ground.
        var content = page(Close);
        _page = (IOfficePage)content;
        Title = _page.WindowTitle;
        _edge = new PixelBorder { BorderBrush = Tokens.Brush("Hairline"), BorderThickness = new Thickness(1), Child = content };
        Content = _edge;

        scene.Store.Changed += Follow;
        scene.Unloaded += SceneLeft;
        SourceInitialized += (_, _) =>
        {
            var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            source?.AddHook(RefuseSizeCommands);
            UseSystemEdge();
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
        // otherwise Esc closes the window.
        PreviewKeyDown += (_, e) => e.Handled = e.Key == Key.Escape && _page.CloseQuestion();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && !e.Handled)
            {
                e.Handled = true;
                Close();
            }
        };
        Closed += (_, _) =>
        {
            scene.Store.Changed -= Follow;
            scene.Unloaded -= SceneLeft;
            Shown.Remove((scene, key));
        };
    }

    /// Opens the window of a card, or brings the open one forward.
    public static void OpenCard(OfficeScene scene, int number, Window owner)
    {
        if (scene.Store.Office.FindCard(number) is not null)
        {
            Open(scene, "card:" + number, close => new OfficeCardPage(scene, number, close), owner);
        }
    }

    /// Opens the window of a release or a goal, or brings the open one forward.
    public static void OpenRelease(OfficeScene scene, int number, Window owner)
    {
        if (scene.Store.Office.FindRelease(number) is not null)
        {
            Open(scene, "release:" + number, close => new OfficeReleasePage(scene, number, null, close), owner);
        }
    }

    /// Opens the window of a new release in a deck, or in a deck chosen in the window when there is
    /// none yet. One new release is made at a time.
    public static void NewRelease(OfficeScene scene, string? deck, Window owner) =>
        Open(scene, "release:new", close => new OfficeReleasePage(scene, null, deck, close), owner);

    private static void Open(OfficeScene scene, string key, Func<Action, FrameworkElement> page, Window owner)
    {
        if (Shown.TryGetValue((scene, key), out var open))
        {
            open.Activate();
            return;
        }

        var window = new OfficeWindow(scene, key, page, owner);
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

    private const int BorderColour = 34; // DWMWA_BORDER_COLOR, Windows 11

    /// Windows 11 rounds the corners of the window and cuts a square edge drawn inside it. There the
    /// window takes the rounded edge of the system, as the terminal window does, in the colour of the
    /// hairline. Where the system cannot colour its edge, the window keeps its own line.
    private void UseSystemEdge()
    {
        // The hairline is see-through; the edge of the system is not, so it takes the colour the
        // hairline has over the ground of the window.
        var line = Tokens.Colour("HairlineColor");
        var ground = Tokens.Colour("BackgroundColor");
        int Over(byte top, byte under) => (int)Math.Round(under + ((top - under) * line.A / 255.0));
        var colourRef = Over(line.R, ground.R) | (Over(line.G, ground.G) << 8) | (Over(line.B, ground.B) << 16);
        var handle = new WindowInteropHelper(this).Handle;
        if (DwmSetWindowAttribute(handle, BorderColour, ref colourRef, sizeof(int)) == 0)
        {
            _edge.BorderThickness = new Thickness(0);
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
