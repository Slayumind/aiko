using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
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

    /// The thread forgets what the person at the computer holds: WPF takes no Space as a press while the
    /// left button of the mouse is down or Alt is held.
    public static void NothingHeld() => SetKeyboardState(new byte[256]);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetKeyboardState(byte[] keys);

    /// Shows the window in the whole size it asks for. Windows keeps a window no larger than the screen,
    /// and the machine that builds Aiko has a small one: a wide page would be cut there.
    public static void ShowWhole(System.Windows.Window window)
    {
        var (width, height) = (window.Width, window.Height);
        window.SourceInitialized += (_, _) =>
            ((System.Windows.Interop.HwndSource)PresentationSource.FromVisual(window)).AddHook(NoLimit);
        window.Show();

        // The window was made before the hook and keeps the limit it heard then: it hears the new one when
        // its size changes, so it goes small first.
        (window.Width, window.Height) = (width / 4, height / 4);
        (window.Width, window.Height) = (width, height);
    }

    private static IntPtr NoLimit(IntPtr window, int message, IntPtr wParam, IntPtr limits, ref bool handled)
    {
        const int GetMinMaxInfo = 0x0024;
        const int LargestSize = 32;
        if (message == GetMinMaxInfo)
        {
            Marshal.WriteInt32(limits, LargestSize, 32_000);
            Marshal.WriteInt32(limits, LargestSize + sizeof(int), 32_000);
        }

        return IntPtr.Zero;
    }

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

    /// Whether nothing around the part hides it. IsVisible says no for every part that stands in no window.
    public static bool Shown(UIElement part)
    {
        for (DependencyObject? at = part; at is not null; at = VisualTreeHelper.GetParent(at))
        {
            if (at is UIElement { Visibility: not Visibility.Visible })
            {
                return false;
            }
        }

        return true;
    }

    /// The words of a text, whether it was given whole or in runs.
    public static string Words(TextBlock text) => text.Inlines.Count == 0 ? text.Text : string.Concat(text.Inlines.OfType<Run>().Select(run => run.Text));

    /// Whether these words of a text stand on one line. The marks that hold a line together do not count.
    public static bool OnOneLine(TextBlock text, string words)
    {
        var letters = new System.Text.StringBuilder();
        var lines = new List<double>();
        for (var at = text.ContentStart; at is not null; at = at.GetNextContextPosition(LogicalDirection.Forward))
        {
            var run = at.GetPointerContext(LogicalDirection.Forward) is TextPointerContext.Text ? at.GetTextInRun(LogicalDirection.Forward) : "";
            for (var letter = 0; letter < run.Length; letter++)
            {
                if (run[letter] != '\u2060')
                {
                    letters.Append(run[letter]);
                    lines.Add(Math.Round(at.GetPositionAtOffset(letter).GetCharacterRect(LogicalDirection.Forward).Top));
                }
            }
        }

        var start = letters.ToString().IndexOf(words, StringComparison.Ordinal);
        return start >= 0 ? lines.GetRange(start, words.Length).Distinct().Count() == 1 : throw new ArgumentException($"no {words} in {letters}");
    }

    /// The texts in sight cut with no ellipsis, by their own place or by a part around them: a word broken in
    /// the middle of a letter reads as another word, and words past the edge are lost. Words that left their
    /// line on purpose have no place at all (StageTop) or stand whole past the end of it (WholeRow), and
    /// words past the edge of a zone that scrolls sideways can be reached.
    public static IReadOnlyList<string> Broken(DependencyObject root) =>
        [.. All<TextBlock>(root).Where(Shown).Select(text => (text, by: CutBy(text))).Where(cut => cut.by is not null).Select(cut => $"{Words(cut.text)}: {cut.text.ActualWidth:0} in {cut.by!.GetType().Name}")];

    private static FrameworkElement? CutBy(TextBlock text)
    {
        for (DependencyObject? at = text; at is not null; at = VisualTreeHelper.GetParent(at))
        {
            if (at is ScrollContentPresenter { CanHorizontallyScroll: true })
            {
                return null;
            }

            if (at is not FrameworkElement part || (at == text && text.TextTrimming != TextTrimming.None))
            {
                continue;
            }

            var room = LayoutInformation.GetLayoutClip(part)?.Bounds ?? (part.ClipToBounds ? new Rect(part.RenderSize) : Rect.Empty);
            if (room.IsEmpty)
            {
                continue;
            }

            if (room.Width == 0)
            {
                return null;
            }

            var words = text.TransformToAncestor(part).TransformBounds(new Rect(text.RenderSize));
            if (part is WholeRow && words.Left >= room.Right)
            {
                return null;
            }

            if (words.Right > room.Right + 0.5)
            {
                return part;
            }
        }

        return null;
    }
}
