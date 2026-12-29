using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using Aiko.Core;
using Aiko.Core.Terminal;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Aiko.App;

/// The button of the terminal window on the taskbar (D-409, D-418, D-632). It repeats the tray icon: the
/// face of Aiko, with the same short transition from one to another (D-673). Pinned, Windows draws the
/// pin, and PinPainter puts the same picture into it; on a pin Aiko may not change, the face an event
/// brought takes the corner for its two seconds. The corner, an overlay, shows the sign of the sessions.
///
/// Windows 11 draws the button from the window only when the window has an app id of its own, so
/// the window takes one before it is shown (TaskbarIdentity). A new icon goes to Windows past
/// WindowChrome, which would hide the window and the terminal in it for a frame
/// (TerminalWindow.TakeIcon, D-416), so the icon may change as often as the face needs. It changes
/// only when the picture did.
///
/// The icons are made here and kept for a few seconds after a newer one replaced them. WPF, given
/// the picture as Window.Icon, destroyed the old icon the moment it set the new one; Explorer reads
/// the icon of a button a little later, and under load it read one that was already gone and drew a
/// black square during the move between two faces.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
sealed class TaskbarButton
{
    /// The size Windows gives the picture of a taskbar button at 100 percent.
    private const int Size = 32;

    /// The size of an overlay at 100 percent.
    private const int OverlaySize = 16;

    /// The name a pin made from the button shows. A brand, the same in every language.
    private const string AppName = "Aiko";

    private readonly Window _window;
    private readonly TrayFaceAnimator _faces;
    private SessionBadge _badge = SessionBadge.None;
    private FaceNow _face;
    private PinPicture _pin;
    private readonly PinPainter _painter = new();
    private string? _appId;
    private byte[] _picture = [];

    /// How long an icon lives after a newer one took its place.
    internal static readonly TimeSpan ReplacedLives = TimeSpan.FromSeconds(3);

    /// The icons given to the window; a replaced one lives a few seconds more (ReplacedIcons).
    private readonly ReplacedIcons<(HICON Big, HICON Small)> _given = new(ReplacedLives);

    public TaskbarButton(Window window)
    {
        _window = window;
        _window.TaskbarItemInfo ??= new TaskbarItemInfo();
        _window.SourceInitialized += (_, _) => TakeAppId();

        // To pin or unpin Aiko the person goes to the Start menu or the taskbar and comes back, so the
        // pins are read again each time the window becomes active, and the window moves to the right
        // button while it is open.
        _window.Activated += (_, _) => TakeAppId();
        _faces = new TrayFaceAnimator(window.Dispatcher);
        _faces.Changed += Draw;
        // The first picture, and the ones of a screen with another scale.
        _window.SourceInitialized += (_, _) => Draw();
        _window.DpiChanged += (_, _) =>
        {
            Draw();
            DrawCorner();
        };
        _window.Closed += (_, _) =>
        {
            Destroy(_given.TakeAll());
            _painter.Dispose();
        };
    }

    /// Every picture given to the window, for --try-shell.
    internal Action<byte[], IntPtr, IntPtr>? GivenForCheck { get; set; }

    /// Another face, at the same moments as on the tray icon (D-211, D-673). Before the window is on the
    /// screen nobody sees the way to it.
    public void ShowFace(FaceNow face)
    {
        _face = face;
        _faces.Show(face.Face, animate: new WindowInteropHelper(_window).Handle != IntPtr.Zero);
        DrawCorner();
    }

    /// The sign of the sessions. Only a change touches the taskbar.
    public void ShowBadge(SessionBadge badge)
    {
        if (badge == _badge)
        {
            return;
        }

        _badge = badge;
        DrawCorner();
    }

    /// An id of its own, unless Aiko is pinned by its shortcut. Only a change touches the window:
    /// Windows moves its button to the pin of the new id.
    private void TakeAppId()
    {
        var program = Environment.ProcessPath;
        if (program is null)
        {
            return;
        }

        var (appId, pinned) = TaskbarIdentity.Choose(PinPainter.Off ? [] : TaskbarPins.Read(), program);
        var pin = !pinned ? PinPicture.None : _painter.Take(appId, program) ? PinPicture.Live : PinPicture.Fixed;
        if (appId == _appId && pin == _pin)
        {
            return;
        }

        _pin = pin;
        if (appId != _appId)
        {
            _appId = appId;
            TaskbarPins.Give(new WindowInteropHelper(_window).Handle, appId, program, AppName);
        }

        if (pin == PinPicture.None)
        {
            _painter.Leave();
        }

        DrawCorner();
        DrawPin();
    }

    private ButtonLook Look() => ButtonLook.For(_pin, _face.IsMoment, _badge.Kind);

    private void DrawCorner()
    {
        _window.TaskbarItemInfo.Overlay = Look().Corner switch
        {
            ButtonCorner.Badge => BadgeDrawing.Render(Pixels(OverlaySize), _badge),
            ButtonCorner.Face => FaceIcon.Picture(Pixels(OverlaySize), FaceBlend.Whole(_face.Face)),
            _ => null,
        };
    }

    /// The face, or a picture on the way to it. On a pinned button it goes to the pin too; the window
    /// keeps its own for Alt+Tab.
    private void Draw()
    {
        var picture = FaceIcon.RenderPng(Pixels(Size), _faces.Blend);
        if (picture.AsSpan().SequenceEqual(_picture))
        {
            return;
        }

        var handle = new WindowInteropHelper(_window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        _picture = picture;
        DrawPin();
        var small = FaceIcon.RenderPng(Pixels(SmallSize), _faces.Blend);
        var icons = (Big: FaceIcon.FromPng(picture, Pixels(Size)), Small: FaceIcon.FromPng(small, Pixels(SmallSize)));
        GivenForCheck?.Invoke(picture, (IntPtr)icons.Big, (IntPtr)icons.Small);
        SendMessage(handle, SetIcon, BigIcon, icons.Big);
        SendMessage(handle, SetIcon, SmallIcon, icons.Small);
        Destroy(_given.Give(icons, Environment.TickCount64));
    }

    /// The same picture for the pin, in its own size; Windows makes it as small as the button.
    private void DrawPin()
    {
        if (_pin == PinPicture.Live)
        {
            _painter.Show(FaceIcon.RenderPng(PinPainter.Size, _faces.Blend, shownAt: Pixels(Size)));
        }
    }

    private static void Destroy(IReadOnlyList<(HICON Big, HICON Small)> icons)
    {
        foreach (var (big, small) in icons)
        {
            Windows.Win32.PInvoke.DestroyIcon(big);
            Windows.Win32.PInvoke.DestroyIcon(small);
        }
    }

    private const int SmallSize = 16;
    private const int SetIcon = 0x0080;
    private static readonly IntPtr BigIcon = 1;
    private static readonly IntPtr SmallIcon = 0;

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    private static IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, HICON icon) =>
        SendMessage(window, message, wParam, (IntPtr)icon);

    /// Real pixels on the screen of the window, so the picture is not scaled up and blurred.
    private int Pixels(int units) => (int)Math.Round(units * VisualTreeHelper.GetDpi(_window).DpiScaleX);
}
