using System.IO;
using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;
using Windows.Win32;

namespace Aiko.Checks;

/// --try-shell: starts the real shell and walks it through what a person does with it: the settings
/// in the terminal window, the tray icon, its click and its menu, and a face.
/// It starts from a settings file of somebody who had Aiko in the island of 0.8 (D-674): the tray icon
/// has to come by itself, with the other choices of the file kept.
/// The shell runs with changingNothing, so no settings file is written and nothing is asked of the
/// network.
///
/// The mouse is not moved: the clicks are the ones the icon raises. The keys for the
/// menu are posted to Aiko's own window and reach no other program. The terminal window opens on
/// no sessions, so no program starts.
///
/// What it cannot see is what only the real taskbar decides: whether the icon sits under the
/// overflow arrow.
[SupportedOSPlatform("windows10.0.17763")]
static class ShellCheck
{
    private const string FileWithTheIsland = """
        {
          "schemaVersion": 3,
          "place": "Island",
          "checkUpdates": false,
          "hideIslandInFullScreen": false,
          "island": { "edge": "Right", "along": 0.25 },
          "notifySound": false
        }
        """;

    public static int Run()
    {
        File.WriteAllText(ThisComputer.Folders.SettingsFile, FileWithTheIsland);
        var application = AppLook.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        var shell = new AikoShell(application);
        var result = 1;

        application.Startup += async (_, _) =>
        {
            try
            {
                shell.Show(changingNothing: true);
                await Task.Delay(400);
                result = await Walk(shell) ? 0 : 1;
            }
            catch (Exception failed)
            {
                Log.Write($"--try-shell: {failed.GetType().Name}: {failed.Message}");
            }
            finally
            {
                shell.Dispose();
                application.Shutdown();
            }
        };

        application.Run();
        return result;
    }

    private static async Task<bool> Walk(AikoShell shell)
    {
        // Every tip of every window takes the style of the application (Theme/ToolTip.xaml).
        var tips = Application.Current.TryFindResource(typeof(System.Windows.Controls.ToolTip)) is Style { Setters.Count: > 0 };
        var environments = SettingsStore.LoadEnvironments().Environments.Count;

        // ---- the settings: in the terminal window, and gone when closed. Before the first
        // environment the first run stands there instead. ----
        shell.OpenSettingsForCheck();
        await Task.Delay(600);
        shell.OpenSettingsForCheck();
        var oneWindow = shell.SettingsShownForCheck && shell.FirstRunForCheck == (environments == 0);
        shell.CloseSettingsForCheck();
        var settingsGone = await Until(() => !shell.SettingsShownForCheck);

        // ---- the tray: with no window open there is an icon Windows can find ----
        var icon = await Until(() => shell.IconRectForCheck is not null);
        var kept = !SettingsStore.Load().NotifySound;

        // ---- a click on the icon opens the terminal window (D-372); before the first environment,
        // the first run ----
        shell.ClickIconForCheck();
        var clickOpens = await Until(() => environments == 0 ? shell.SettingsShownForCheck : shell.TerminalShownForCheck);

        // ---- with no session running the window opens on the Plan of the Office (D-607) ----
        var office = SettingsStore.LoadEnvironments().Environments.Any(environment => environment.OfficeFolder is not null);
        var plan = environments == 0 || shell.OfficePageForCheck == (office ? OfficePage.Plan : null);

        // ---- the buttons of the title bar, pressed as a mouse presses them: the magnifier opens the
        // search of the Office; the gear opens the settings and closes them ----
        var gear = true;
        var search = true;
        var (iconsSeen, iconsAlive) = (0, true);
        if (environments > 0)
        {
            Press(Strings.OfficeSearchTip);
            search = await Until(() => shell.OfficePageForCheck == OfficePage.Search);

            Press(Strings.Settings);
            gear = await Until(() => shell.SettingsShownForCheck);
            Press(Strings.SettingsCloseTip);
            gear &= await Until(() => !shell.SettingsShownForCheck);

            // ---- the icon of the taskbar button while a face comes and goes: no picture without a
            // pixel, and every icon the window was given in the move still alive ----
            (iconsSeen, iconsAlive) = await ButtonIcons(shell);
        }

        await CloseWindows(shell);

        // ---- the menu of the icon: "Settings" is picked with the keyboard and opens the window ----
        var menu = await PickSettingsInTheMenu(shell);

        // ---- a face comes onto the icon and goes ----
        shell.ShowFaceForCheck(AikoFace.Done);
        var faceCame = await Until(() => shell.FaceOnIconForCheck == AikoFace.Done);
        shell.ShowFaceForCheck(null);
        var faceWent = await Until(() => shell.FaceOnIconForCheck == AikoFace.Fresh, 3000);

        Log.Write($"--try-shell: tips={tips}, settings in the terminal window={oneWindow}, gone when closed={settingsGone}, icon after the island={icon} with the other choices kept={kept}, "
            + $"a click on the icon opens the window={clickOpens}, on the Plan={plan}, the gear={gear}, the magnifier={search}, button icons={iconsSeen} alive={iconsAlive}, the menu opens settings={menu}, "
            + $"face came={faceCame} and went={faceWent}");

        return tips && oneWindow && settingsGone && icon && kept && clickOpens && plan && gear && search && iconsAlive && menu && faceCame && faceWent;
    }

    /// The icons of the taskbar button during a face. Every picture the button gave Windows has a pixel
    /// that is not see-through: Windows draws an icon without one as a black square. Every icon the
    /// window holds, read every 30 ms, lives on after a newer one took its place (IconWatch).
    private static async Task<(int Seen, bool Alive)> ButtonIcons(AikoShell shell)
    {
        var window = Application.Current.Windows.OfType<TerminalWindow>().FirstOrDefault();
        if (window is null)
        {
            return (0, false);
        }

        var handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        var icons = new IconWatch(Alive, TaskbarButton.ReplacedLives);
        // Each picture is looked at twice: as the PNG that was drawn, and as the two icons Windows
        // got from it, read back at once while they are surely alive.
        var pictures = 0;
        var blank = 0;
        shell.WatchButtonForCheck((png, big, small) =>
        {
            pictures++;
            if (!HasInk(png) || !IconHasInk(big) || !IconHasInk(small))
            {
                blank++;
            }
        });
        shell.ShowFaceForCheck(AikoFace.Done);
        for (var i = 0; i < 25; i++)
        {
            icons.Look(GetIcon(handle, 0x007F, 1, IntPtr.Zero), Environment.TickCount64);
            await Task.Delay(30);
        }

        shell.ShowFaceForCheck(null);
        for (var i = 0; i < 25; i++)
        {
            icons.Look(GetIcon(handle, 0x007F, 1, IntPtr.Zero), Environment.TickCount64);
            await Task.Delay(30);
        }

        shell.WatchButtonForCheck(null);
        Log.Write($"--try-shell: the button gave {pictures} pictures, {blank} of them with no pixel in the picture or its icons");
        return (icons.Seen, pictures > 0 && blank == 0 && icons.AllLived);
    }

    /// GetIconInfo answers for a live icon only, and makes copies of its two pictures to free.
    private static bool Alive(IntPtr icon)
    {
        if (!GetIconInfo(icon, out var info))
        {
            return false;
        }

        DeleteObject(info.Mask);
        DeleteObject(info.Color);
        return true;
    }

    /// The icon as Windows holds it, read back into pixels.
    private static bool IconHasInk(IntPtr icon) =>
        Ink(System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon, System.Windows.Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions()));

    private static bool HasInk(byte[] png)
    {
        using var stream = new System.IO.MemoryStream(png);
        return Ink(System.Windows.Media.Imaging.BitmapFrame.Create(stream, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad));
    }

    /// Whether any pixel is not see-through.
    private static bool Ink(System.Windows.Media.Imaging.BitmapSource frame)
    {
        var bgra = new System.Windows.Media.Imaging.FormatConvertedBitmap(frame, System.Windows.Media.PixelFormats.Bgra32, null, 0);
        var pixels = new byte[bgra.PixelWidth * bgra.PixelHeight * 4];
        bgra.CopyPixels(pixels, bgra.PixelWidth * 4, 0);
        for (var i = 3; i < pixels.Length; i += 4)
        {
            if (pixels[i] > 0)
            {
                return true;
            }
        }

        return false;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr GetIcon(IntPtr window, int message, nint wParam, IntPtr lParam);

    [System.Runtime.InteropServices.DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr picture);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetIconInfo(IntPtr icon, out IconInfo info);

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct IconInfo
    {
        public bool IsIcon;
        public int X;
        public int Y;
        public IntPtr Mask;
        public IntPtr Color;
    }

    /// Presses the button of the terminal window whose tip says this, through its automation peer:
    /// the same Click a mouse brings.
    private static void Press(string tip)
    {
        var window = Application.Current.Windows.OfType<TerminalWindow>().FirstOrDefault();
        if (window is null || Tree.Find<System.Windows.Controls.Button>(window, b => b.ToolTip as string == tip && b.IsVisible) is not { } button)
        {
            Log.Write($"--try-shell: no button with the tip {tip}");
            return;
        }

        ((System.Windows.Automation.Provider.IInvokeProvider)new System.Windows.Automation.Peers.ButtonAutomationPeer(button).GetPattern(System.Windows.Automation.Peers.PatternInterface.Invoke)).Invoke();
    }

    /// The menu waits inside Windows until something is picked, so the keys are sent from a timer
    /// that fires while it is open. A second timer closes a menu the keys did not reach, so a
    /// failed step cannot hang the check.
    private static async Task<bool> PickSettingsInTheMenu(AikoShell shell)
    {
        const uint Down = 0x28;
        const uint Enter = 0x0D;

        var keys = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        keys.Tick += (_, _) =>
        {
            keys.Stop();
            // Settings come after the terminal.
            shell.PressInMenuForCheck(Down);
            shell.PressInMenuForCheck(Down);
            shell.PressInMenuForCheck(Enter);
        };

        var giveUp = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        giveUp.Tick += (_, _) =>
        {
            giveUp.Stop();
            shell.CancelMenuForCheck();
        };

        keys.Start();
        giveUp.Start();
        shell.OpenMenuForCheck();
        keys.Stop();
        giveUp.Stop();

        var opened = await Until(() => shell.SettingsShownForCheck);
        shell.CloseSettingsForCheck();
        return opened && await Until(() => !shell.SettingsShownForCheck);
    }

    /// The settings and the terminal window go, so the next step starts from the tray.
    private static async Task CloseWindows(AikoShell shell)
    {
        shell.CloseSettingsForCheck();
        await Until(() => !shell.SettingsShownForCheck && !shell.TerminalShownForCheck);
    }

    private static async Task<bool> Until(Func<bool> met, int milliseconds = 2000)
    {
        for (var waited = 0; waited < milliseconds; waited += 50)
        {
            if (met())
            {
                return true;
            }

            await Task.Delay(50);
        }

        return met();
    }
}
