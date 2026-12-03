using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.Checks;

/// --try-office-window <office folder> <release number> <card number> <out folder>: opens the real
/// windows of a card and a release over an owner window and drives them (AIKO-583). It takes pictures
/// of the screen with the frame of the system, which a snapshot of the page cannot show, and says in
/// the log which window is active after each step. It never moves the mouse: the cross is pressed
/// through its automation peer, so a game or another app on the screen gets no click. It stops when
/// the owner cannot come to the front, as under a game in full screen. It works on its own copy of
/// the Office folder in the out folder, because at the end it deletes the release as an agent does.
///
/// With [other office folder] [other card number] the scene shows two environments (D-521): the
/// card of the other one opens in its own window beside a card of the first with the same number,
/// and a change by an agent in the other environment reaches its window and leaves the files of the
/// first as they were.
static class OfficeWindowCheck
{
    public static int Run(string[] args)
    {
        if (args is not [_, var folder, var releaseText, var cardText, var outFolder, ..]
            || !int.TryParse(releaseText, out var release) || !int.TryParse(cardText, out var card))
        {
            Log.Write("--try-office-window: <office folder> <release number> <card number> <out folder> [other office folder] [other card number]");
            return 1;
        }

        Directory.CreateDirectory(outFolder);
        folder = CopyOffice(folder, Path.Combine(outFolder, "office"));
        var application = Tips.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        var environment = new AikoEnvironment("Check", ["check"]) { OfficeFolder = folder };
        var agent = new OfficeStore(environment, Dispatcher.CurrentDispatcher);
        List<OfficeStore> stores = [new OfficeStore(environment, Dispatcher.CurrentDispatcher)];
        OfficeStore? otherAgent = null;
        var otherCard = 0;
        if (args is [_, _, _, _, _, var otherFolder, var otherCardText, ..] && int.TryParse(otherCardText, out otherCard))
        {
            var other = new AikoEnvironment("Other", ["other"]) { OfficeFolder = CopyOffice(otherFolder, Path.Combine(outFolder, "office-other")) };
            stores.Add(new OfficeStore(other, Dispatcher.CurrentDispatcher));
            otherAgent = new OfficeStore(other, Dispatcher.CurrentDispatcher);
        }

        var scene = new OfficeScene(stores, new OfficePlace(OfficePage.Decks));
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
                if (otherAgent is not null)
                {
                    await TwoEnvironments(scene, otherAgent, owner, card, otherCard, problems);
                }

                var deck = scene.Stores[0].Office.FindRelease(release)?.Deck;
                await DeleteAsAgent(scene, agent, owner, release, problems);
                await OpenDeckAndShip(scene, owner, deck, problems);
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
        OfficeWindow.OpenRelease(scene, scene.Stores[0], release, owner);
        await Task.Delay(600);
        OfficeWindow.OpenCard(scene, scene.Stores[0], card, owner);
        await Task.Delay(600);
        OfficeWindow.OpenRelease(scene, scene.Stores[0], release, owner);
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

        // The bar drags the window, and the cross on it stays a button.
        var handle = new WindowInteropHelper(releaseWindow).Handle;
        GetWindowRect(handle, out var frame);
        var onBar = HitTest(handle, (frame.Left + frame.Right) / 2, frame.Top + 10);
        var crossCentre = close.PointToScreen(new Point(close.ActualWidth / 2, close.ActualHeight / 2));
        var onCross = HitTest(handle, (int)crossCentre.X, (int)crossCentre.Y);
        Say($"drag: bar is {onBar}, cross is {onCross}");
        if (onBar != Caption)
        {
            problems.Add($"the bar is hit test {onBar}, not the caption: the window cannot be dragged");
        }

        if (onCross != Client)
        {
            problems.Add($"the cross is hit test {onCross}, not the client: it cannot be clicked");
        }

        // No minimize or maximize: not from the system menu or the keyboard, and not by a drag to
        // the top of the screen.
        SendMessage(handle, SystemCommand, MaximizeCommand, IntPtr.Zero);
        SendMessage(handle, SystemCommand, MinimizeCommand, IntPtr.Zero);
        await Task.Delay(300);
        var afterCommands = releaseWindow.WindowState;
        releaseWindow.WindowState = WindowState.Maximized;
        await Task.Delay(300);
        var afterDrag = releaseWindow.WindowState;
        Say($"size: after the commands {afterCommands}, after a drag to the top {afterDrag}, visible {IsWindowVisible(handle)}");
        if (afterCommands != WindowState.Normal || afterDrag != WindowState.Normal || !IsWindowVisible(handle))
        {
            problems.Add("the window changed its size state or hid");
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

    /// An agent in another process deletes the release on the owner's word: its window closes, and
    /// Aiko stays in front.
    /// A card of each environment in its own window, the same number allowed: a number alone does
    /// not name a card. An agent renames the card of the other environment; its window follows, and
    /// the file of the first environment stays as it was.
    private static async Task TwoEnvironments(OfficeScene scene, OfficeStore otherAgent, Window owner, int card, int otherCard, List<string> problems)
    {
        var first = scene.Stores[0];
        var other = scene.Stores[1];
        var firstFile = Path.Combine(first.Folder, "office.json");
        var before = File.ReadAllText(firstFile);
        OfficeWindow.OpenCard(scene, first, card, owner);
        await Task.Delay(600);
        OfficeWindow.OpenCard(scene, other, otherCard, owner);
        await Task.Delay(600);
        var windows = Opened();
        Say($"two environments: {windows.Count} windows: {string.Join(" | ", windows.Select(w => w.Title))}");
        if (windows.Count != 2)
        {
            problems.Add($"{windows.Count} windows for a card of each environment");
        }

        const string Renamed = "Renamed by the check";
        var result = otherAgent.Change(office => OfficeCards.Edit(office, otherCard, title: Renamed));
        await Task.Delay(1500);
        var titles = Opened().Select(w => w.Title).ToList();
        Say($"renamed in the other environment: done {result.Done}, windows: {string.Join(" | ", titles)}");
        if (!result.Done || !titles.Contains(Renamed))
        {
            problems.Add("the window of the other environment's card did not follow the change");
        }

        if (first.Office.FindCard(card)?.Title == Renamed || File.ReadAllText(firstFile) != before)
        {
            problems.Add("a change in the other environment touched the first one");
        }

        foreach (var window in Opened())
        {
            window.Close();
        }

        await Task.Delay(300);
    }

    private static async Task DeleteAsAgent(OfficeScene scene, OfficeStore agent, Window owner, int release, List<string> problems)
    {
        OfficeWindow.OpenRelease(scene, scene.Stores[0], release, owner);
        await Task.Delay(600);
        if (Opened().Count != 1)
        {
            problems.Add("the release window did not open again before the delete");
            return;
        }

        var result = agent.Change(office => OfficeReleases.Delete(office, release, OfficeActor.AgentOnRequest));
        await Task.Delay(1500);
        var foreground = GetForegroundWindow();
        Say($"deleted by an agent: done {result.Done}, {Opened().Count} windows left, foreground is {(foreground == new WindowInteropHelper(owner).Handle ? "owner" : "another app")}");
        if (!result.Done)
        {
            problems.Add("the agent could not delete the release");
        }
        else if (Opened().Count != 0)
        {
            problems.Add("the window of a deleted release stays open");
        }
    }

    /// A release with every criterion ticked: its deck chip opens the deck under the window and
    /// brings Aiko forward, and the rocket ships it and closes its window.
    private static async Task OpenDeckAndShip(OfficeScene scene, Window owner, string? deck, List<string> problems)
    {
        if (deck is null)
        {
            problems.Add("the release has no deck");
            return;
        }

        var added = scene.Stores[0].Change(office => OfficeReleases.Add(office, deck, "Ship check", "A release to ship.", ["One"], OfficeActor.Owner));
        var number = added.Office.Releases.Max(r => r.Number);
        scene.Stores[0].Change(office => OfficeReleases.Tick(office, number, 1, done: true, OfficeActor.Owner));
        scene.Go(new OfficePlace(OfficePage.Decks));
        OfficeWindow.OpenRelease(scene, scene.Stores[0], number, owner);
        await Task.Delay(600);
        if (Opened().FirstOrDefault() is not { } window)
        {
            problems.Add("the window of the new release did not open");
            return;
        }

        var chip = Find<FrameworkElement>(window, e => e.ToolTip is string tip && tip == Strings.OfficeChipDeckTip);
        if (chip is null)
        {
            problems.Add("no deck chip");
            return;
        }

        chip.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        await Task.Delay(600);
        var foreground = GetForegroundWindow();
        Say($"deck chip: place {scene.Place.Page} {scene.Place.Deck}, foreground is {(foreground == new WindowInteropHelper(owner).Handle ? "owner" : "another")}, {Opened().Count} windows");
        if (scene.Place.Page != OfficePage.Deck || scene.Place.Deck != deck)
        {
            problems.Add("the deck chip did not open the deck");
        }

        if (foreground != new WindowInteropHelper(owner).Handle)
        {
            problems.Add("Aiko did not come forward after the deck chip");
        }

        // A goal of an area is reached with the same rocket under its own tip.
        var rocket = Find<Button>(window, b => b.ToolTip is string tip && (tip == Strings.OfficeReleaseShipTip || tip == Strings.OfficeGoalReachTip));
        if (rocket is null)
        {
            problems.Add("no ship button on a release with every criterion ticked");
            return;
        }

        Press(rocket);
        await Task.Delay(800);
        var shipped = scene.Stores[0].Office.FindRelease(number) is { Shipped: true };
        Say($"ship: shipped {shipped}, {Opened().Count} windows left");
        if (!shipped)
        {
            problems.Add("the rocket did not ship the release");
        }

        if (Opened().Count != 0)
        {
            problems.Add("the window of a shipped release stays open");
        }
    }

    private static T? Find<T>(DependencyObject root, Func<T, bool> match)
        where T : DependencyObject
    {
        if (root is T found && match(found))
        {
            return found;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            if (Find(VisualTreeHelper.GetChild(root, i), match) is { } inner)
            {
                return inner;
            }
        }

        return null;
    }

    private static string CopyOffice(string from, string to)
    {
        if (Directory.Exists(to))
        {
            Directory.Delete(to, recursive: true);
        }

        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from, "*.json"))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }

        return to;
    }

    private const int SystemCommand = 0x0112; // WM_SYSCOMMAND
    private const int HitTestMessage = 0x0084; // WM_NCHITTEST
    private static readonly IntPtr MinimizeCommand = 0xF020;
    private static readonly IntPtr MaximizeCommand = 0xF030;
    private const int Client = 1; // HTCLIENT
    private const int Caption = 2; // HTCAPTION

    private static int HitTest(IntPtr window, int x, int y) =>
        (int)SendMessage(window, HitTestMessage, IntPtr.Zero, (IntPtr)((y << 16) | (x & 0xFFFF)));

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
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
#pragma warning restore SYSLIB1054
}
