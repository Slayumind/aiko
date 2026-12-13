using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Aiko.App;

/// The ground under a window of its own, such as a terminal, painted at once (D-568). Windows does
/// not draw the window of Aiko again under a child window, so the pixels there stay as they were when
/// the child came, and show each time it hides: once that was the dashboard the window opened on, on a
/// quick change of the environment. WPF draws on a thread of its own and may not have reached the
/// screen when the child comes, so the ground is painted here, before the child is shown.
static class ChildGround
{
    /// Paints the place of the element in the window that holds it with the colour. Nothing happens
    /// while the element is not in a window.
    public static void Paint(FrameworkElement element, Color colour)
    {
        if (PresentationSource.FromVisual(element) is not HwndSource { Handle: var window } || element.ActualWidth <= 0 || element.ActualHeight <= 0)
        {
            return;
        }

        var corner = element.PointToScreen(new Point(0, 0));
        var far = element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight));
        var from = new Point32 { X = (int)Math.Floor(Math.Min(corner.X, far.X)), Y = (int)Math.Floor(Math.Min(corner.Y, far.Y)) };
        var to = new Point32 { X = (int)Math.Ceiling(Math.Max(corner.X, far.X)), Y = (int)Math.Ceiling(Math.Max(corner.Y, far.Y)) };
        ScreenToClient(window, ref from);
        ScreenToClient(window, ref to);

        var context = GetDC(window);
        var brush = CreateSolidBrush((uint)(colour.R | (colour.G << 8) | (colour.B << 16)));
        try
        {
            var place = new Rect32 { Left = from.X, Top = from.Y, Right = to.X, Bottom = to.Y };
            _ = FillRect(context, ref place, brush);
        }
        finally
        {
            DeleteObject(brush);
            _ = ReleaseDC(window, context);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect32
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ScreenToClient(IntPtr window, ref Point32 point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr window, IntPtr context);

    [DllImport("user32.dll")]
    private static extern int FillRect(IntPtr context, ref Rect32 place, IntPtr brush);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateSolidBrush(uint colour);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr item);
}
