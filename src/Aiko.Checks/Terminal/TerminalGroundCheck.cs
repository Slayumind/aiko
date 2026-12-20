using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Aiko.App;
using Aiko.Core.Terminal;

namespace Aiko.Checks;

/// --try-ground: what is left under a terminal when it hides (D-568). A terminal is a window of its
/// own, and Windows does not draw the window of Aiko under it, so the pixels there stay as they were
/// when the terminal came. A page that stood there before (the dashboard, here a red page) showed for
/// a moment each time a terminal hid, as on a quick change of the environment. The check opens the
/// window on a red page with a session behind it, goes to the session and changes the environment
/// quickly, then lets a terminal grow over a red list and hide. Windows composes every frame as the
/// person would see it, and no frame may have red where a terminal is or was.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class TerminalGroundCheck
{
    private const int Rounds = 12;

    public static int Run(string reportPath, string? picture = null)
    {
        var report = new List<string>();
        var failed = false;
        void Check(string what, bool ok)
        {
            failed |= !ok;
            report.Add($"{(ok ? "PASS" : "FAIL")} {what}");
        }

        var application = AppLook.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        application.Startup += async (_, _) =>
        {
            var terminals = Enumerable.Range(0, 2)
                .Select(_ => new TerminalSurface(new PtyLaunch("cmd.exe /k", Path.GetTempPath(), new Dictionary<string, string?>())))
                .ToList();
            var panel = TerminalSnapshot.Window(null);

            // The window grows the panel by the zoom, and the terminal takes the opposite scale to lay
            // out at its true size. Without it here, the terminal counted rows that did not fit.
            var scale = WindowZoom.Scale(TerminalSurface.Zoom);
            panel.LayoutTransform = new ScaleTransform(scale, scale);
            var window = new Window
            {
                Left = 0,
                Top = 0,
                SizeToContent = SizeToContent.WidthAndHeight,
                ShowInTaskbar = false,
                ShowActivated = false,
                WindowStyle = WindowStyle.None,
                Content = panel,
            };

            // The window opens on the dashboard (D-549), here a red page, with a session behind it.
            panel.ShowOffice(new Border { Background = Brushes.Red });
            window.Show();
            var handle = new WindowInteropHelper(window).Handle;

            // Windows reads no pixels off the screen, so the window stands on it, under every other
            // window: the person at work does not see it.
            SetWindowPos(handle, Bottom, 0, 0, 0, 0, NoSize | NoMove | NoActivate);
            var view = panel.ShownView!;
            panel.Show(view with { Terminal = terminals[0] });
            await Task.Delay(2000);

            // To the sessions, then a quick change between two environments.
            panel.ShowOffice(null);
            panel.Show(view with { Terminal = terminals[0] });
            await Task.Delay(1500);
            if (picture is not null)
            {
                // The terminal with a long output, for a look at its scroll bar.
                terminals[0].Type("for /l %i in (1,1,60) do @echo line %i\r");
                await Task.Delay(1500);
                Save(handle, picture);
            }

            // The terminal counts its rows for its own height; on the screen it has to be as high, or
            // the last rows stand under the edge.
            GetWindowRect(Child(terminals[0]), out var shown);
            var counted = terminals[0].CountedHeightForCheck;
            Check($"the terminal is as high as it counts its rows for ({shown.Bottom - shown.Top} of {counted:0} px)", Math.Abs(shown.Bottom - shown.Top - counted) <= 2);

            GetWindowRect(Child(terminals[0]), out var area);
            var red = await RedFrames(handle, area, async () =>
            {
                for (var round = 0; round < Rounds; round++)
                {
                    panel.Show(view with { Terminal = terminals[(round + 1) % 2], Environment = round % 2 == 0 ? "Work · Kodiaks" : "Aiko" });
                    await Task.Delay(120);
                }
            });
            Check($"a quick change of the environment never shows the page the window opened on ({red.Red} of {red.Frames} frames)", red.Red == 0 && red.Frames > Rounds);
            window.Close();

            // A terminal that grew over a list since it came, as with Ctrl+B or a wider window, and
            // then hides: the list must not show from under it.
            var grower = terminals[0];
            panel.Show(view with { Terminal = null, Main = MainView.Terminal });
            var list = new Border { Background = Brushes.Red };
            var grid = new Grid { Width = 900, Height = 400 };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.Children.Add(list);
            ((Panel)grower.Parent).Children.Remove(grower);
            Grid.SetColumn(grower, 1);
            grower.Visibility = Visibility.Visible;
            grid.Children.Add(grower);
            var second = new Window { Left = 0, Top = 0, SizeToContent = SizeToContent.WidthAndHeight, ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None, Content = grid };
            second.Show();
            var secondHandle = new WindowInteropHelper(second).Handle;
            SetWindowPos(secondHandle, Bottom, 0, 0, 0, 0, NoSize | NoMove | NoActivate);
            await Task.Delay(1500);
            list.Visibility = Visibility.Collapsed;
            Grid.SetColumn(grower, 0);
            Grid.SetColumnSpan(grower, 2);
            await Task.Delay(1000);
            GetWindowRect(Child(grower), out var grown);
            red = await RedFrames(secondHandle, grown, async () =>
            {
                grower.Visibility = Visibility.Collapsed;
                await Task.Delay(400);
            });
            Check($"a terminal that grew over a list leaves no list behind as it hides ({red.Red} of {red.Frames} frames)", red.Red == 0 && red.Frames > 0);
            second.Close();

            foreach (var terminal in terminals)
            {
                terminal.Close();
            }

            File.WriteAllLines(reportPath, report);
            application.Shutdown();
        };
        application.Run();
        return failed ? 1 : 0;
    }

    /// The frames of the window read while the step runs, and how many of them had red in the place.
    private static async Task<(int Red, int Frames)> RedFrames(IntPtr window, Rect32 place, Func<Task> step)
    {
        var frames = 0;
        var red = 0;
        var timer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(5) };
        timer.Tick += (_, _) =>
        {
            frames++;
            red += RedIn(window, place) ? 1 : 0;
        };
        timer.Start();
        await step();
        await Task.Delay(300);
        timer.Stop();
        return (red, frames);
    }

    /// The picture Windows composes for the window, in a file.
    private static void Save(IntPtr window, string path)
    {
        GetWindowRect(window, out var whole);
        var screen = GetDC(IntPtr.Zero);
        var memory = CreateCompatibleDC(screen);
        var bitmap = CreateCompatibleBitmap(screen, whole.Right - whole.Left, whole.Bottom - whole.Top);
        var old = SelectObject(memory, bitmap);
        try
        {
            PrintWindow(window, memory, RenderFullContent);
            SelectObject(memory, old);
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(
                Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions())));
            using var file = File.Create(path);
            encoder.Save(file);
        }
        finally
        {
            DeleteObject(bitmap);
            DeleteDC(memory);
            _ = ReleaseDC(IntPtr.Zero, screen);
        }
    }

    private static IntPtr Child(TerminalSurface terminal) =>
        Tree.Walk(terminal).OfType<HwndHost>().Select(host => host.Handle).FirstOrDefault(handle => handle != IntPtr.Zero);

    /// Whether the picture Windows composes for the window (PW_RENDERFULLCONTENT), the one a person
    /// sees, has red in the place of the terminal: a grid of points over it is read.
    private static bool RedIn(IntPtr window, Rect32 place)
    {
        GetWindowRect(window, out var whole);
        var width = whole.Right - whole.Left;
        var height = whole.Bottom - whole.Top;
        var screen = GetDC(IntPtr.Zero);
        var memory = CreateCompatibleDC(screen);
        var bitmap = CreateCompatibleBitmap(screen, width, height);
        var old = SelectObject(memory, bitmap);
        try
        {
            if (!PrintWindow(window, memory, RenderFullContent))
            {
                return false;
            }

            for (var x = place.Left + 4; x < place.Right; x += 37)
            {
                for (var y = place.Top + 4; y < place.Bottom; y += 29)
                {
                    if (GetPixel(memory, x - whole.Left, y - whole.Top) == 0x0000FF)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
        finally
        {
            SelectObject(memory, old);
            DeleteObject(bitmap);
            DeleteDC(memory);
            _ = ReleaseDC(IntPtr.Zero, screen);
        }
    }

    private const uint RenderFullContent = 2;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PrintWindow(IntPtr window, IntPtr context, uint flags);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr context);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr context, int width, int height);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr context, IntPtr thing);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr thing);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(IntPtr context);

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
    private static extern bool GetWindowRect(IntPtr window, out Rect32 place);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ScreenToClient(IntPtr window, ref Point32 point);

    private static readonly IntPtr Bottom = new(1);
    private const uint NoSize = 0x0001;
    private const uint NoMove = 0x0002;
    private const uint NoActivate = 0x0010;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr window, IntPtr context);

    [DllImport("gdi32.dll")]
    private static extern uint GetPixel(IntPtr context, int x, int y);
}
