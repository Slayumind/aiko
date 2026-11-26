using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;

namespace Aiko.Checks;

/// --try-office-window <office folder> <release number> <card number> <out folder>: opens the real
/// windows of a card and a release over an owner window and drives them (AIKO-583). It takes pictures
/// of the screen with the frame of the system, which a snapshot of the page cannot show, and says in
/// the log which window is active after each step. It never moves the mouse: the cross is pressed
/// through its automation peer, so a game or another app on the screen gets no click. It stops when
/// the owner cannot come to the front, as under a game in full screen. Use a copy of the Office folder.
static class OfficeWindowCheck
{
    public static int Run(string[] args)
    {
        if (args is not [_, var folder, var releaseText, var cardText, var outFolder, ..]
            || !int.TryParse(releaseText, out var release) || !int.TryParse(cardText, out var card))
        {
            Log.Write("--try-office-window: <office folder> <release number> <card number> <out folder>");
            return 1;
        }

        Directory.CreateDirectory(outFolder);
        var application = Tips.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        var environment = new AikoEnvironment("Check", ["check"]) { OfficeFolder = folder };
        var scene = new OfficeScene(new OfficeStore(environment, Dispatcher.CurrentDispatcher), new OfficePlace(OfficePage.Decks));
        var owner = new Window
        {
            Title = "Owner",
            Left = 100,
            Top = 100,
            Width = 1000,
            Height = 760,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Background = Tokens.Brush("Background"),
            Content = scene,
        };

        var problems = new List<string>();
        var result = 1;
        owner.ContentRendered += async (_, _) =>
        {
            try
            {
                await Run(scene, owner, release, card, outFolder, problems);
                result = problems.Count == 0 ? 0 : 1;
            }
            catch (Exception error)
            {
                problems.Add("crash: " + error.GetType().Name + " " + error.Message);
            }

            Log.Write($"--try-office-window: ok={problems.Count == 0}" + (problems.Count == 0 ? "" : " problems: " + string.Join("; ", problems)));
            scene.Leave();
            application.Shutdown();
        };

        owner.Show();
        application.Run();
        return result;
    }

    private static async Task Run(OfficeScene scene, Window owner, int release, int card, string outFolder, List<string> problems)
    {
        owner.Activate();
        await Task.Delay(500);
        if (GetForegroundWindow() != new WindowInteropHelper(owner).Handle)
        {
            problems.Add("the owner window could not come to the front; free the screen and run again");
            return;
        }

        // A release, then a card, then the same release again: it comes forward, and there is no
        // second window of it.
        OfficeWindow.OpenRelease(scene, release, owner);
        await Task.Delay(600);
        OfficeWindow.OpenCard(scene, card, owner);
        await Task.Delay(600);
        OfficeWindow.OpenRelease(scene, release, owner);
        await Task.Delay(600);
        var windows = Opened();
        Say($"open: {windows.Count} windows, active '{Active()?.Title}'");
        if (windows.Count != 2)
        {
            problems.Add($"{windows.Count} windows after release, card, release");
        }

        var releaseWindow = windows.FirstOrDefault(w => w.IsActive);
        if (releaseWindow is null)
        {
            problems.Add("the release window did not come forward");
            return;
        }

        Picture(releaseWindow, Path.Combine(outFolder, "release-active.png"));

        // On the dark ground of the Office the edge and the round corners cannot be measured. The
        // page under the window hides for a moment over a bright ground; it is not unloaded, so the
        // windows stay open.
        scene.Visibility = Visibility.Hidden;
        var ground = owner.Background;
        owner.Background = Brushes.Magenta;
        await Task.Delay(400);
        if (Picture(releaseWindow, Path.Combine(outFolder, "release-edge.png")) is { } edge)
        {
            problems.AddRange(EdgeProblems(edge));
        }

        owner.Background = ground;
        scene.Visibility = Visibility.Visible;
        await Task.Delay(300);

        var close = FindClose(releaseWindow);
        if (close is null)
        {
            problems.Add("no close button");
            return;
        }

        // The owner minimized takes its windows along, and brings them back.
        owner.WindowState = WindowState.Minimized;
        await Task.Delay(500);
        var shownWhileMinimized = Opened().Count(w => w.IsVisible && IsWindowVisible(new WindowInteropHelper(w).Handle));
        owner.WindowState = WindowState.Normal;
        owner.Activate();
        await Task.Delay(600);
        Say($"minimized: {shownWhileMinimized} windows seen");
        if (shownWhileMinimized != 0)
        {
            problems.Add($"{shownWhileMinimized} windows stay on screen while the owner is minimized");
        }

        // The cross closes the release window only; the owner is the active window after it.
        releaseWindow.Activate();
        await Task.Delay(400);
        Press(close);
        await Task.Delay(800);
        var foreground = GetForegroundWindow();
        var ownerHandle = new WindowInteropHelper(owner).Handle;
        var cardWindow = Opened().FirstOrDefault();
        var cardHandle = cardWindow is null ? IntPtr.Zero : new WindowInteropHelper(cardWindow).Handle;
        Say($"closed: {Opened().Count} windows left, owner visible {owner.IsVisible}, foreground is {(foreground == ownerHandle ? "owner" : foreground == cardHandle ? "card window" : "another app")}");
        if (Opened().Count != 1)
        {
            problems.Add($"{Opened().Count} windows after the cross, expected 1");
        }

        if (!owner.IsVisible || (foreground != ownerHandle && foreground != cardHandle))
        {
            problems.Add("Aiko is not in front after the cross");
        }

        // Esc closes the card window too, and Aiko stays in front.
        if (cardWindow is not null)
        {
            cardWindow.Activate();
            await Task.Delay(400);
            Picture(cardWindow, Path.Combine(outFolder, "card-active.png"));
            cardWindow.Close();
            await Task.Delay(800);
            foreground = GetForegroundWindow();
            Say($"card closed: foreground is {(foreground == ownerHandle ? "owner" : "another app")}");
            if (foreground != ownerHandle)
            {
                problems.Add("Aiko is not in front after the card window closed");
            }
        }
    }

    private static List<OfficeWindow> Opened() => [.. Application.Current.Windows.OfType<OfficeWindow>()];

    private static Window? Active() => Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);

    private static void Say(string line) => Log.Write("--try-office-window: " + line);

    private static Button? FindClose(DependencyObject root)
    {
        if (root is Button { ToolTip: string tip } button && tip == Strings.OfficeCardCloseTip)
        {
            return button;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            if (FindClose(VisualTreeHelper.GetChild(root, i)) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private const int Around = 12;

    /// The window has a line on all four sides and in all four corners: on the bright ground no pixel
    /// of its edge is the ground, and none is the dark of the page. A rounded corner of the system
    /// shows the ground there; a window with no edge shows the page.
    private static IEnumerable<string> EdgeProblems(BitmapSource picture)
    {
        var width = picture.PixelWidth;
        var height = picture.PixelHeight;
        var pixels = new byte[width * height * 4];
        picture.CopyPixels(pixels, width * 4, 0);
        Color At(int x, int y)
        {
            var i = ((y * width) + x) * 4;
            return Color.FromRgb(pixels[i + 2], pixels[i + 1], pixels[i]);
        }

        var page = Tokens.Colour("BackgroundColor");
        int left = Around, top = Around, right = width - Around - 1, bottom = height - Around - 1;
        var spots = new (string Name, int X, int Y)[]
        {
            ("left side", left, height / 2), ("right side", right, height / 2),
            ("top side", width / 2, top), ("bottom side", width / 2, bottom),
            ("top left corner", left, top), ("top right corner", right, top),
            ("bottom left corner", left, bottom), ("bottom right corner", right, bottom),
        };
        foreach (var (name, x, y) in spots)
        {
            var colour = At(x, y);
            Say($"edge: {name} {colour}");
            if (colour == Colors.Magenta)
            {
                yield return $"the {name} shows the ground behind the window";
            }
            else if (colour.R == page.R && colour.G == page.G && colour.B == page.B)
            {
                yield return $"the {name} has no line";
            }
        }
    }

    /// The window and 12 pixels around it, as the screen shows it, frame of the system included.
    private static BitmapSource? Picture(Window window, string path)
    {
        GetWindowRect(new WindowInteropHelper(window).Handle, out var rect);
        const int around = Around;
        var picture = ScreenPicture.Of(new Int32Rect(rect.Left - around, rect.Top - around, rect.Right - rect.Left + (2 * around), rect.Bottom - rect.Top + (2 * around)));
        if (picture is null)
        {
            Say("no picture of the screen");
            return null;
        }

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(picture));
        using var file = File.Create(path);
        encoder.Save(file);
        return picture;
    }

    private static void Press(Button button) =>
        ((System.Windows.Automation.Provider.IInvokeProvider)new System.Windows.Automation.Peers.ButtonAutomationPeer(button)
            .GetPattern(System.Windows.Automation.Peers.PatternInterface.Invoke)).Invoke();

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

#pragma warning disable SYSLIB1054
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out Rect rect);
#pragma warning restore SYSLIB1054
}
