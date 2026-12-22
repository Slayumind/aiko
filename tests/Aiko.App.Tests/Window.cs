using System.Runtime.InteropServices;
using System.Windows;
using Aiko.Checks;

namespace Aiko.App.Tests;

/// A page of the window with no window: made, laid out and walked on the thread WPF needs. The
/// application with the styles of Aiko is one for the process, and so is its thread.
static class Window
{
    private static readonly System.Windows.Threading.Dispatcher Thread = Start();

    public static void Run(Action test) => Thread.Invoke(test);

    private static System.Windows.Threading.Dispatcher Start()
    {
        var ready = new TaskCompletionSource<System.Windows.Threading.Dispatcher>();
        var thread = new Thread(() =>
        {
            _ = AppLook.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
            InputKeys.HeldNow = () => System.Windows.Input.ModifierKeys.None;
            ready.SetResult(System.Windows.Threading.Dispatcher.CurrentDispatcher);
            System.Windows.Threading.Dispatcher.Run();
        })
        { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.Result;
    }

    /// A test that moves the keys: its window must not come over the program in front, and the keys of
    /// WPF need only the focus of their own thread.
    public static void Behind(Action test)
    {
        LockSetForegroundWindow(Lock);
        try
        {
            test();
        }
        finally
        {
            LockSetForegroundWindow(Unlock);
        }
    }

    private const uint Lock = 1;
    private const uint Unlock = 2;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LockSetForegroundWindow(uint code);

    /// Gives the element a place, so its children exist and have sizes.
    public static T Laid<T>(T element, double width = 620)
        where T : FrameworkElement
    {
        element.Measure(new Size(width, double.PositiveInfinity));
        element.Arrange(new Rect(element.DesiredSize));
        element.UpdateLayout();
        return element;
    }

    public static IEnumerable<T> All<T>(DependencyObject root) => Tree.Walk(root).OfType<T>();
}
