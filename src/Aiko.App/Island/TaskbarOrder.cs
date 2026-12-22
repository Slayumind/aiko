using System.Windows;
using System.Windows.Interop;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Aiko.App;

/// Where Aiko's always-on-top windows sit next to the taskbar.
static class TaskbarOrder
{
    private const SET_WINDOW_POS_FLAGS KeepPlaceAndFocus =
        SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE;

    /// Back on top of every always-on-top window, the taskbar and the slot of the landing among them.
    public static void PutOnTop(Window window) =>
        PInvoke.SetWindowPos((HWND)new WindowInteropHelper(window).Handle, HWND.HWND_TOPMOST, 0, 0, 0, 0, KeepPlaceAndFocus);
}
