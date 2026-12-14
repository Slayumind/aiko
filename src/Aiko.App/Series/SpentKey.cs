using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;
using Aiko.Core.Series;

namespace Aiko.App;

/// Keeps the repeats of the key of a confirmed hold from everybody until it goes up (SpentHold). A
/// real terminal is a window of Win32 inside the WPF one, so the messages are taken from the queue of
/// the thread, before WPF or any window sees them. The hook lives only while the key is down.
static class SpentKey
{
    private const int GetMessageHook = 3;
    private const int Remove = 1;
    private const int NoMessage = 0;
    private const int KeyDown = 0x0100;
    private const int KeyUp = 0x0101;
    private const int Character = 0x0102;

    /// The bit of a key message that says the key was down already.
    private const long WasDown = 1L << 30;

    private static readonly SpentHold Hold = new();

    /// Kept here: the system calls it, and a collected delegate would crash the hook.
    private static readonly HookProc Proc = OnGetMessage;

    private static IntPtr HookHandle;

    private static int VirtualKey => KeyInterop.VirtualKeyFromKey(InputKeys.KeyOfAction(InputAction.Hold));

    /// Whether the key of a hold is down. A test puts its own answer here: Windows forgets a key state
    /// set by a program when no window is in front, as on a computer left for the night.
    internal static Func<bool> KeyIsDown { get; set; } = KeyIsDownNow;

    private static bool KeyIsDownNow() => (GetKeyState(VirtualKey) & 0x8000) != 0;

    /// A hold was confirmed just now. The thread of the window calls it.
    public static void Confirmed()
    {
        Hold.Confirm(KeyIsDown());
        if (Hold.Spent && HookHandle == IntPtr.Zero)
        {
            HookHandle = SetWindowsHookEx(GetMessageHook, Proc, IntPtr.Zero, GetCurrentThreadId());
        }
    }

    private static IntPtr OnGetMessage(int code, IntPtr wParam, IntPtr lParam)
    {
        var installed = HookHandle;
        if (code >= 0 && wParam == Remove)
        {
            var message = Marshal.PtrToStructure<MSG>(lParam);
            if (Takes(message))
            {
                message.message = NoMessage;
                Marshal.StructureToPtr(message, lParam, false);
            }

            if (!Hold.Spent && HookHandle != IntPtr.Zero)
            {
                UnhookWindowsHookEx(HookHandle);
                HookHandle = IntPtr.Zero;
            }
        }

        return CallNextHookEx(installed, code, wParam, lParam);
    }

    private static bool Takes(MSG message)
    {
        if ((int)message.wParam != VirtualKey)
        {
            return false;
        }

        switch (message.message)
        {
            case KeyDown:
                return Hold.Down(repeat: (message.lParam.ToInt64() & WasDown) != 0);
            case KeyUp:
                Hold.Up();
                return false;
            case Character:
                // The character of a press the window took before the hold ended. The code of Space
                // is its character too.
                return Hold.Spent;
            default:
                return false;
        }
    }

    private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int hook, HookProc proc, IntPtr module, uint thread);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
