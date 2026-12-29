using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Terminal;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Aiko.App;

/// The icon in the tray, and the hidden window Windows talks to it through. It draws the face of Aiko or
/// the number of who waits, keeps the tooltip, and says what the mouse did. What the numbers are and what
/// a click means is not its business: it asks for the tooltip, and raises events.
///
/// Windows 10 1809 is the minimum, the same as in app.manifest: asking the taskbar monitor for
/// its scaling needs it. Saying so here instead of in the project file keeps the WinRT
/// projections, and their tens of megabytes, out of the build.
[SupportedOSPlatform("windows10.0.17763")]
sealed class TrayIcon : IDisposable
{
    private const uint IconId = 1;
    private const uint CallbackMessage = PInvoke.WM_APP + 1;
    private const uint NinSelect = PInvoke.WM_USER;

    private readonly Func<string> _tooltip;
    private readonly Action<NOTIFY_ICON_MESSAGE, NOTIFYICONDATAW> _tell;
    private readonly TrayFaceAnimator _faceAnimator;
    private readonly uint _taskbarCreatedMessage;

    private SessionBadge _badge = SessionBadge.None;
    private string _lastTooltip = "";
    private HwndSource? _source;
    private HICON _icon;
    private uint _iconDpi;

    public TrayIcon(Dispatcher dispatcher, Func<string> tooltip)
        : this(dispatcher, tooltip, (message, data) => PInvoke.Shell_NotifyIcon(message, in data))
    {
    }

    /// What Windows is told goes through tell, so a test needs no icon in the tray of the person.
    internal TrayIcon(Dispatcher dispatcher, Func<string> tooltip, Action<NOTIFY_ICON_MESSAGE, NOTIFYICONDATAW> tell)
    {
        _tell = tell;
        _tooltip = tooltip;
        _taskbarCreatedMessage = PInvoke.RegisterWindowMessage("TaskbarCreated");
        _faceAnimator = new TrayFaceAnimator(dispatcher);
        _faceAnimator.Changed += Redraw;
    }

    /// A left click on the icon.
    public event Action? Clicked;

    /// A right click, with the point Windows sent for the menu.
    public event Action<IntPtr>? MenuRequested;

    public bool IsShown { get; private set; }

    /// The face shown now, or the one on its way.
    public AikoFace Face => _faceAnimator.Blend.To;

    /// The window that owns the icon. The menu needs it to close after a click somewhere else.
    public HWND Window => (HWND)_source!.Handle;

    /// Makes the hidden window. The icon itself comes with Add.
    public void Open()
    {
        // A hidden top level window, not a message only one: broadcasts such as TaskbarCreated
        // never reach message only windows (spike 2026-09-11).
        _source = new HwndSource(new HwndSourceParameters("AikoTray") { Width = 0, Height = 0, WindowStyle = 0 });
        _source.AddHook(WndProc);
    }

    public void Add()
    {
        ReplacePicture(TaskbarDpi());

        var data = NewData();
        data.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_ICON | NOTIFY_ICON_DATA_FLAGS.NIF_TIP;
        data.uCallbackMessage = CallbackMessage;
        data.hIcon = _icon;
        WriteTooltip(ref data);
        _tell(NOTIFY_ICON_MESSAGE.NIM_ADD, data);

        data.Anonymous.uVersion = PInvoke.NOTIFYICON_VERSION_4;
        _tell(NOTIFY_ICON_MESSAGE.NIM_SETVERSION, data);

        IsShown = true;
    }

    public void Remove()
    {
        if (!IsShown)
        {
            return;
        }

        var data = NewData();
        _tell(NOTIFY_ICON_MESSAGE.NIM_DELETE, data);
        IsShown = false;
    }

    /// New numbers for the tooltip, or another scale of the taskbar. Most events change neither, and then
    /// Windows is told nothing.
    public void Update()
    {
        if (!IsShown)
        {
            return;
        }

        var dpi = TaskbarDpi();
        if (dpi == _iconDpi && _tooltip() == _lastTooltip)
        {
            return;
        }

        var old = ReplacePicture(dpi);
        var data = NewData();
        data.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_ICON | NOTIFY_ICON_DATA_FLAGS.NIF_TIP;
        data.hIcon = _icon;
        WriteTooltip(ref data);
        _tell(NOTIFY_ICON_MESSAGE.NIM_MODIFY, data);

        if (!old.IsNull)
        {
            PInvoke.DestroyIcon(old);
        }
    }

    /// The sign of the sessions in the corner of the icon (D-409). Only a change draws again.
    public void ShowBadge(SessionBadge badge)
    {
        if (badge == _badge)
        {
            return;
        }

        _badge = badge;
        Redraw();
    }

    /// Another face (D-211, D-673). While the icon is not shown the face is kept for when it is.
    public void ShowFace(AikoFace face) => _faceAnimator.Show(face, animate: IsShown);

    /// Where Windows put our icon, in real pixels. It answers even when the icon sits in the
    /// overflow area, which is where Windows 11 puts a new app by default.
    public Rect? Rect
    {
        get
        {
            if (!IsShown)
            {
                return null;
            }

            var id = new NOTIFYICONIDENTIFIER
            {
                cbSize = (uint)Marshal.SizeOf<NOTIFYICONIDENTIFIER>(),
                hWnd = Window,
                uID = IconId,
            };

            return PInvoke.Shell_NotifyIconGetRect(in id, out var rect).Succeeded
                ? new Rect(rect.left, rect.top, rect.right - rect.left, rect.bottom - rect.top)
                : null;
        }
    }

    /// A message for the hidden window, from a check. A key sent this way reaches the open menu
    /// of the icon and never another program.
    public void PostForCheck(uint message, nuint wParam) => PInvoke.PostMessage(Window, message, wParam, 0);

    public void Dispose()
    {
        Remove();
        if (!_icon.IsNull)
        {
            PInvoke.DestroyIcon(_icon);
        }

        _source?.Dispose();
    }

    /// One frame of a face transition or a new sign: only the picture changes, not the tooltip.
    private void Redraw()
    {
        if (!IsShown)
        {
            return;
        }

        var old = ReplacePicture(TaskbarDpi());
        var data = NewData();
        data.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_ICON;
        data.hIcon = _icon;
        _tell(NOTIFY_ICON_MESSAGE.NIM_MODIFY, data);

        if (!old.IsNull)
        {
            PInvoke.DestroyIcon(old);
        }
    }

    /// The numbers go in the tooltip: the face says only that a limit is near its end, and a screen
    /// reader has nothing else to read.
    private void WriteTooltip(ref NOTIFYICONDATAW data)
    {
        var text = _lastTooltip = _tooltip();
        var room = data.szTip.AsSpan();
        room.Clear();
        text.AsSpan(0, Math.Min(text.Length, room.Length - 1)).CopyTo(room);
    }

    private HICON ReplacePicture(uint dpi)
    {
        var old = _icon;
        _iconDpi = dpi;
        _icon = FaceIcon.Render(PInvoke.GetSystemMetricsForDpi(SYSTEM_METRICS_INDEX.SM_CXSMICON, dpi), _faceAnimator.Blend, _badge);
        return old;
    }

    private static uint TaskbarDpi()
    {
        var taskbar = PInvoke.FindWindow("Shell_TrayWnd", null);
        var monitor = PInvoke.MonitorFromWindow(taskbar, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY);
        PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var dpiX, out _);
        return dpiX;
    }

    private NOTIFYICONDATAW NewData() => new()
    {
        cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
        hWnd = Window,
        uID = IconId,
    };

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        var message = (uint)msg;
        if (message == CallbackMessage)
        {
            OnIconMessage((uint)(lParam.ToInt64() & 0xFFFF), wParam);
            handled = true;
        }
        else if (message == _taskbarCreatedMessage)
        {
            // Explorer restarted and forgot every icon; ours has to introduce itself again.
            if (IsShown)
            {
                IsShown = false;
                Add();
            }
        }
        else if (message is PInvoke.WM_DPICHANGED or PInvoke.WM_DISPLAYCHANGE or PInvoke.WM_SETTINGCHANGE)
        {
            // WM_DPICHANGED never arrives at a hidden window, so the other two carry the news.
            if (TaskbarDpi() != _iconDpi)
            {
                Update();
            }
        }

        return IntPtr.Zero;
    }

    private void OnIconMessage(uint iconEvent, IntPtr anchor)
    {
        // Mouse moves arrive many times a second; the rest are rare and worth a line each.
        if (iconEvent != PInvoke.WM_MOUSEMOVE)
        {
            Log.Write($"icon event {iconEvent}");
        }

        switch (iconEvent)
        {
            case NinSelect:
                Clicked?.Invoke();
                break;
            case PInvoke.WM_CONTEXTMENU:
                MenuRequested?.Invoke(anchor);
                break;
        }
    }
}
