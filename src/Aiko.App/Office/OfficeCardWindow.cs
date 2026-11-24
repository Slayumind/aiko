using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Shell;

namespace Aiko.App;

/// The window of one card: a document in one column (D-479, D-480, D-481). It belongs to the
/// terminal window, has no minimize button, and closes by its cross or Esc: a minimized card would
/// be a hidden window, and Aiko keeps a window only while it is needed. It goes when the Office
/// closes, and when the card is archived or deleted, here or by an agent.
sealed class OfficeCardWindow : Window
{
    private static readonly Dictionary<(OfficeScene Scene, int Number), OfficeCardWindow> Shown = [];

    private readonly OfficeScene _scene;
    private readonly int _number;
    private readonly OfficeCardPage _page;

    private OfficeCardWindow(OfficeScene scene, int number, Window owner)
    {
        _scene = scene;
        _number = number;
        Owner = owner;
        Title = scene.Store.Office.FindCard(number)?.Title ?? "";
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
        _page = new OfficeCardPage(scene, number, Close);
        Content = new PixelBorder { BorderBrush = Tokens.Brush("Hairline"), BorderThickness = new Thickness(1), Child = _page };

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
            Shown.Remove((scene, number));
        };
    }

    /// Opens the window of a card, or brings the open one forward.
    public static void Open(OfficeScene scene, int number, Window owner)
    {
        if (Shown.TryGetValue((scene, number), out var open))
        {
            open.Activate();
            return;
        }

        if (scene.Store.Office.FindCard(number) is null)
        {
            return;
        }

        var window = new OfficeCardWindow(scene, number, owner);
        Shown[(scene, number)] = window;
        window.Show();
    }

    private void Follow()
    {
        _page.Refresh();
        if (_scene.Store.Office.FindCard(_number) is { } card)
        {
            Title = card.Title;
        }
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
