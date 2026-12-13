using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Aiko.App.Tests;

/// The key of a hold that was confirmed is spent until it goes up: closing a session hands the keys
/// to the next one, and the repeats of the Space still held must not be typed into it. The messages
/// are posted to a window of the test, so no real key is pressed.
public sealed class SpentKeyTests
{
    private const int KeyDown = 0x0100;
    private const int KeyUp = 0x0101;
    private const int Space = 0x20;
    private static readonly IntPtr First = 0x00390001;
    private static readonly IntPtr Repeat = 0x40390001;
    private static readonly IntPtr Up = unchecked((int)0xC0390001);

    [Fact]
    public void The_repeats_of_a_confirmed_hold_reach_nobody_until_the_key_goes_up() => Window.Run(() =>
    {
        Hold(spaceDown: true);

        Assert.Empty(Seen((KeyDown, Repeat), (KeyDown, Repeat)));
        Assert.Equal([KeyUp, KeyDown, KeyDown], Seen((KeyUp, Up), (KeyDown, First), (KeyDown, Repeat)));
    });

    [Fact]
    public void A_key_up_that_went_to_another_window_does_not_take_the_next_press() => Window.Run(() =>
    {
        Hold(spaceDown: true);

        Assert.Equal([KeyDown], Seen((KeyDown, Repeat), (KeyDown, First)));
    });

    [Fact]
    public void A_hold_of_the_mouse_takes_no_key() => Window.Run(() =>
    {
        Hold(spaceDown: false);

        Assert.Equal([KeyDown], Seen((KeyDown, Repeat)));
    });

    /// A hold that lasted its time, with Space down for this thread or not.
    private static void Hold(bool spaceDown)
    {
        var keys = new byte[256];
        keys[Space] = (byte)(spaceDown ? 0x80 : 0);
        SetKeyboardState(keys);

        var now = DateTimeOffset.UnixEpoch;
        var fill = new HoldFill(() => now);
        fill.Press();
        now += TimeSpan.FromSeconds(1);
        fill.Follow();
    }

    /// The key messages a window sees of the ones posted to it.
    private static List<int> Seen(params (int Message, IntPtr Keys)[] posted)
    {
        using var window = new HwndSource(new HwndSourceParameters("spent key") { WindowStyle = 0 });
        var seen = new List<int>();
        void See(ref MSG message, ref bool handled)
        {
            if (message.hwnd == window.Handle && message.message is KeyDown or KeyUp)
            {
                seen.Add(message.message);
                handled = true;
            }
        }

        ComponentDispatcher.ThreadFilterMessage += See;
        foreach (var (message, keys) in posted)
        {
            PostMessage(window.Handle, message, Space, keys);
        }

        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        ComponentDispatcher.ThreadFilterMessage -= See;
        return seen;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetKeyboardState(byte[] keys);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
}
