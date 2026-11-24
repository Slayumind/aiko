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
/// belongs to the terminal window, has no minimize button, and closes by its cross or Esc: a
/// minimized one would be a hidden window, and Aiko keeps a window only while it is needed. It
/// goes when the Office closes, and when what it shows is archived or deleted, here or by an agent.
sealed class OfficeWindow : Window
{
    private static readonly Dictionary<(OfficeScene Scene, string Key), OfficeWindow> Shown = [];

    private readonly OfficeScene _scene;
    private readonly IOfficePage _page;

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
        Content = new PixelBorder { BorderBrush = Tokens.Brush("Hairline"), BorderThickness = new Thickness(1), Child = content };

        scene.Store.Changed += Follow;
        scene.Unloaded += SceneLeft;
        SourceInitialized += (_, _) => NoMinimize();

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

    private const int StyleIndex = -16;
    private const long MinimizeBox = 0x00020000;
    private const long MaximizeBox = 0x00010000;

    /// The window has no minimize and no maximize, also not from the keyboard or the system menu.
    private void NoMinimize()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var style = (long)GetWindowLongPtr(handle, StyleIndex);
        SetWindowLongPtr(handle, StyleIndex, (IntPtr)(style & ~MinimizeBox & ~MaximizeBox));
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);
}
