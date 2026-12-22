using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using Aiko.Core;
using Aiko.Core.Terminal;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Aiko.App;

/// The button of the terminal window on the taskbar (D-409, D-418, D-632). It repeats the tray
/// icon on the plate of the app icon (D-617): the ring of the environment chosen in the tray menu, the dot of the other one, and the face
/// of Aiko in their place at the same moments, with the same short transition. Pinned, Windows draws
/// the pin, and PinPainter puts the same picture into it; on a pin Aiko may not change, the face takes
/// the corner for its two seconds. The corner, an overlay, shows the sign of the sessions.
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
/// black square during the move between the rings and a face.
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
    private readonly Func<(CardRow? Ring, CardRow? Dot)> _rows;
    private readonly TrayFaceAnimator _faces;
    private (CardRow? Ring, CardRow? Dot) _lastRows;
    private SessionBadge _badge = SessionBadge.None;
    private ImageSource? _cornerFace;
    private PinPicture _pin;
    private readonly PinPainter _painter = new();
    private string? _appId;
    private byte[] _picture = [];

    /// The icons given to the window; a replaced one lives a few seconds more (ReplacedIcons).
    private readonly ReplacedIcons<(HICON Big, HICON Small)> _given = new(TimeSpan.FromSeconds(3));

    public TaskbarButton(Window window, Func<(CardRow? Ring, CardRow? Dot)> rows)
    {
        _window = window;
        _rows = rows;
        _window.TaskbarItemInfo ??= new TaskbarItemInfo();
        _window.SourceInitialized += (_, _) => TakeAppId();

        // To pin or unpin Aiko the person goes to the Start menu or the taskbar and comes back, so the
        // pins are read again each time the window becomes active, and the window moves to the right
        // button while it is open.
        _window.Activated += (_, _) => TakeAppId();
        _faces = new TrayFaceAnimator(window.Dispatcher);
        _faces.Changed += () => Draw(sameRows: true);
        _window.SourceInitialized += (_, _) =>
        {
            // A picture drawn before the window had a handle is given now.
            _picture = [];
            Draw(sameRows: true);
        };
        _window.Closed += (_, _) =>
        {
            Destroy(_given.TakeAll());
            _painter.Dispose();
        };
    }

    /// Every picture given to the window, for --try-shell.
    internal Action<byte[], IntPtr, IntPtr>? GivenForCheck { get; set; }

    /// New numbers or another environment in the tray menu.
    public void Update() => Draw(sameRows: false);

    /// A face comes or goes, at the same moments as on the tray icon (D-211).
    public void ShowFace(AikoFace? face)
    {
        var ground = TaskbarTheme.Ground();
        _cornerFace = face is { } small ? Bitmap(FaceDrawing.For(small, ground, Pixels(OverlaySize)), Pixels(OverlaySize)) : null;
        DrawCorner();

        if (face is { } shown && _pin != PinPicture.Fixed)
        {
            // The face stands on the dark plate, whatever the taskbar is.
            _faces.Show(FaceDrawing.For(shown, FaceGround.Dark, Pixels(Size)));
        }
        else
        {
            _faces.Hide();
        }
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

        var before = _pin;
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

        if (pin == PinPicture.Fixed && before != PinPicture.Fixed)
        {
            // The face leaves the middle of a button that now shows the pin.
            _faces.Hide();
        }

        DrawCorner();
        DrawPin();
    }

    private ButtonLook Look() => ButtonLook.For(_pin, _cornerFace is not null, _badge.Kind);

    private void DrawCorner()
    {
        _window.TaskbarItemInfo.Overlay = Look().Corner switch
        {
            ButtonCorner.Badge => BadgeDrawing.Render(Pixels(OverlaySize), _badge),
            ButtonCorner.Face => _cornerFace,
            _ => null,
        };
    }

    /// The rings or a frame of a face; the rows are read again only for new numbers, not for every
    /// frame of a transition. On a pinned button the picture goes to the pin too; the window keeps
    /// its own for Alt+Tab.
    private void Draw(bool sameRows)
    {
        if (!sameRows)
        {
            _lastRows = _rows();
        }

        var picture = RingIcon.RenderPng(Pixels(Size), _lastRows.Ring, _lastRows.Dot, _faces.Frame, _faces.Face, plate: IconPlate.Button);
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
        var small = RingIcon.RenderPng(Pixels(SmallSize), _lastRows.Ring, _lastRows.Dot, _faces.Frame, _faces.Face, plate: IconPlate.Button);
        var icons = (Big: RingIcon.FromPng(picture, Pixels(Size)), Small: RingIcon.FromPng(small, Pixels(SmallSize)));
        GivenForCheck?.Invoke(picture, (IntPtr)icons.Big, (IntPtr)icons.Small);
        SendMessage(handle, SetIcon, BigIcon, icons.Big);
        SendMessage(handle, SetIcon, SmallIcon, icons.Small);
        Destroy(_given.Give(icons, Environment.TickCount64));
    }

    /// The same picture for the pin, in its own size.
    private void DrawPin()
    {
        if (_pin == PinPicture.Live)
        {
            _painter.Show(RingIcon.RenderPng(PinPainter.Size, _lastRows.Ring, _lastRows.Dot, _faces.Frame, _faces.Face, plate: IconPlate.Button));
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

    private static BitmapSource Bitmap(ImageSource image, int size)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawImage(image, new Rect(0, 0, size, size));
        }

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}
