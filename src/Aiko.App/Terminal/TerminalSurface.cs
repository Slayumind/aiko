using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.Core.Terminal;
using Microsoft.Terminal.Wpf;

namespace Aiko.App;

/// The terminal control of Windows Terminal with one program in it (D-360). The control draws
/// with its own renderer in its own window, so the software rendering of WPF does not touch it.
///
/// The control never tells its connection how big it is: without the size the pseudo console stays
/// 120×30 and the screen of Claude Code breaks at the bottom. The surface passes the size on after
/// every change of layout.
[SupportedOSPlatform("windows10.0.17763")]
sealed class TerminalSurface : Grid
{
    /// Cascadia Mono ships with Windows 11. Geist Mono is only a resource of Aiko, and the
    /// renderer of the control cannot see fonts that are not installed.
    private const string Font = "Cascadia Mono";

    /// The zoom of the window in percent (D-384), set by the host for all terminals. The control knows
    /// nothing of it: it takes its font in points, turned into pixels by the screen's DPI, and counts
    /// its rows and columns from its own size in units of WPF. So the font comes from
    /// WindowZoom.TerminalPoints (D-383), and the surface undoes the scale of the window for itself.
    public static int Zoom { get; set; } = WindowZoom.Default;

    /// The font this terminal was given, to give it again only when it changed.
    private short _points;

    private readonly TerminalControl _control = new();
    private readonly PseudoConsole _console;

    /// Read only on the thread of the output, one piece after another.
    private readonly TitleReader _titles = new();
    private bool _connected;

    /// Space between the text and the left edge, in units.
    private const double TextInset = 12;

    /// Set on the thread of the output, once.
    private volatile bool _drawn;

    /// The screen of a command line and its blocks (D-412); null for Claude Code. The screen is fed
    /// on the thread of the output and read on the window's thread, each time under the gate.
    private readonly ShellScreen? _shell;
    private readonly ShellBlocksView? _blocks;
    private readonly ShellFindBar? _find;
    private readonly object _shellGate = new();
    private int _refreshQueued;

    /// blocks: the output is shown as blocks of commands, and the terminal itself only while a
    /// program takes the whole screen.
    public TerminalSurface(PtyLaunch launch, bool blocks = false)
    {
        _console = new PseudoConsole(launch);
        _console.Exited += code => Dispatcher.BeginInvoke(() => Exited?.Invoke(code));
        _console.Typed += () => Dispatcher.BeginInvoke(() => Typed?.Invoke());
        _console.TerminalOutput += (_, e) =>
        {
            if (_titles.Read(e.Data) is { } title)
            {
                Dispatcher.BeginInvoke(() => TitleChanged?.Invoke(title));
            }

            if (_shell is not null)
            {
                FeedShell(e.Data);
            }

            if (!_drawn && TerminalScreen.HasText(e.Data))
            {
                _drawn = true;
                Dispatcher.BeginInvoke(() => DrawnFirst?.Invoke());
            }
        };

        // A little air between the text and the edges of the window; the background around the
        // control is the background of the terminal, so the two read as one.
        Background = new SolidColorBrush(TerminalColors.Ground);

        // Tab and the arrows are the program's, not ways to move the focus of the window (D-370).
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.None);
        KeyboardNavigation.SetDirectionalNavigation(this, KeyboardNavigationMode.None);
        KeyboardNavigation.SetControlTabNavigation(this, KeyboardNavigationMode.None);
        // Under the zoom, layout rounds to other pixels than the frame draws its lines on. The bar at
        // the lines keeps its exact place, and its drawing snaps to the same pixels as they do.
        UseLayoutRounding = false;
        _control.SnapsToDevicePixels = true;
        Children.Add(_control);
        if (blocks)
        {
            _shell = new ShellScreen(120, 30);
            _blocks = new ShellBlocksView(_shell, _shellGate);
            _blocks.IsVisibleChanged += (_, _) =>
            {
                if (_blocks.IsVisible && _blocksStale)
                {
                    _blocksStale = false;
                    _blocks.Refresh();
                }
            };
            _shell.FullScreenChanged += on => Dispatcher.BeginInvoke(() => ShowFullScreen(on));

            // Hidden, not collapsed: the control keeps its size, so the pseudo console keeps its rows.
            _control.Visibility = Visibility.Hidden;
            _blocks.UseLayoutRounding = true;
            Children.Add(_blocks);
            _find = new ShellFindBar(_blocks);
            _find.Closed += () => FindClosed?.Invoke();
            _find.UseLayoutRounding = true;
            Children.Add(_find);
        }

        UseZoom();

        IsVisibleChanged += (_, _) => Uncover();

        Loaded += (_, _) =>
        {
            // Given again on every load: the control may come back without it.
            UseZoom(always: true);
            // The surface is loaded again each time the person comes back to the session.
            if (!_connected)
            {
                _connected = true;
                try
                {
                    _control.Connection = _console;
                }
                catch (System.ComponentModel.Win32Exception error)
                {
                    // The window says the session did not start, and the log keeps the code.
                    StartFailed?.Invoke(error.NativeErrorCode);
                    return;
                }
            }

            Dispatcher.BeginInvoke(SyncSize, DispatcherPriority.Background);
            Dispatcher.BeginInvoke(AcceptDrops, DispatcherPriority.Background);
        };
        _control.SizeChanged += (_, _) => Dispatcher.BeginInvoke(SyncSize, DispatcherPriority.Background);
    }

    /// The program ended, with its exit code. Raised on the window's thread.
    public event Action<int>? Exited;

    /// Windows refused to start the program, with its error code (D-421).
    public event Action<int>? StartFailed;

    /// A program took the whole screen, or gave it back: the keys go to the terminal while it has it.
    /// Raised on the window's thread.
    public event Action<bool>? FullScreenChanged;

    /// The program set the title of the terminal (OSC 0 or 2). Raised on the window's thread.
    public event Action<string>? TitleChanged;

    /// The person typed into the program. Raised on the window's thread.
    public event Action? Typed;

    /// The program drew its first letter: until then a loader stands in place of the terminal
    /// (D-368). Raised on the window's thread.
    public event Action? DrawnFirst;

    public bool Drawn => _drawn;

    /// A program of a command line has the whole screen now, such as vim or less, and reads the keys itself.
    public bool FullScreen => _shell?.FullScreen == true;

    /// The blocks of a command line, null for Claude Code.
    internal ShellBlocksView? Blocks => _blocks;

    internal ShellFindBar? FindForCheck => _find;

    /// The search in the output closed: the editor takes the keys again.
    public event Action? FindClosed;

    /// Ctrl+Shift+F: the search in the output of a command line. False for Claude Code, whose
    /// screen is its own.
    public bool OpenFind()
    {
        if (_find is null || _shell is null || _blocks!.Visibility != Visibility.Visible)
        {
            return false;
        }

        _find.Open();
        return true;
    }

    /// The height, in pixels of the screen, the control counts its rows for.
    internal double CountedHeightForCheck => _control.ActualHeight * VisualTreeHelper.GetDpi(_control).DpiScaleY;

    /// The last lines of the command line, so that a check can say what stood there when it failed.
    internal string ScreenForCheck
    {
        get
        {
            lock (_shellGate)
            {
                return _shell is null ? "" : string.Join(" | ", Enumerable.Range(0, _shell.Cursor.Row + 1).TakeLast(4).Select(_shell.LineText));
            }
        }
    }

    /// The command line has shown a prompt: what is typed before the first one may be lost.
    internal bool PromptedForCheck
    {
        get
        {
            lock (_shellGate)
            {
                return _shell?.Marks.Any(mark => mark.Kind == 'B') == true;
            }
        }
    }

    internal bool TerminalVisibleForCheck => _control.Visibility == Visibility.Visible;

    public bool IsRunning => _console.IsRunning;

    /// Text as if it was typed: keys of the editor that the terminal should get.
    public void Type(string text) => _console.WriteInput(text);

    public void FocusTerminal() => _control.Focus();

    /// Back on screen after the settings: a hidden control does not count its rows again when the
    /// window changes size, so the pseudo console is told the size it has now.
    public void Refit() => ResizeNow();

    /// Follows Zoom. The window grows the panel with one scale; the surface takes the opposite scale,
    /// so the control lays out at its true size on the screen and counts as many columns as fit.
    /// Without it, at 130 % the control counted columns for a width 1.3 times smaller and Claude
    /// Code filled three quarters of the terminal. The gap to the text keeps the zoom.
    public void UseZoom(bool always = false)
    {
        var scale = WindowZoom.Scale(Zoom);
        LayoutTransform = scale == 1 ? Transform.Identity : new ScaleTransform(1 / scale, 1 / scale);
        _control.Margin = new Thickness(TextInset * scale, (TextInset - 4) * scale, 0, 0);

        var points = (short)WindowZoom.TerminalPoints(Zoom);
        if (!IsLoaded || (!always && _points == points))
        {
            return;
        }

        // The columns change with the font, so the pseudo console hears the new size.
        _points = points;
        _control.SetTheme(Theme, Font, _points, TerminalColors.Ground);
        _blocks?.UseFont(points, scale);
        Dispatcher.BeginInvoke(SyncSize, DispatcherPriority.Background);
    }

    /// The scroll bar of the control stands at the lines of the frame, above, at the right and below;
    /// the text keeps its padding, so the rows and columns stay the same. The control has no place
    /// for this, so its bar goes out of it by the room the frame leaves.
    protected override Size ArrangeOverride(Size arrangeSize)
    {
        _bar ??= Descendants(_control).OfType<ScrollBar>().FirstOrDefault();
        if (_bar is not null)
        {
            var margin = BarMargin(FrameOf(this));
            if (_bar.Margin != margin)
            {
                _bar.Margin = margin;
            }
        }

        return base.ArrangeOverride(arrangeSize);
    }

    private ScrollBar? _bar;

    private Thickness BarMargin(TitledFrame? frame)
    {
        if (frame is null)
        {
            return default;
        }

        var scale = WindowZoom.Scale(Zoom);
        var room = frame.RoomToLine();
        return new Thickness(room.Right * scale, -(room.Top * scale) - _control.Margin.Top, -room.Right * scale, -room.Bottom * scale);
    }

    private static TitledFrame? FrameOf(DependencyObject element)
    {
        var at = VisualTreeHelper.GetParent(element);
        while (at is not null and not TitledFrame)
        {
            at = VisualTreeHelper.GetParent(at);
        }

        return at as TitledFrame;
    }

    /// What the mouse selected in the terminal, ready for the clipboard, or null. The rows Claude
    /// Code wrapped by the width are joined again (D-371). Taking it clears the selection in the
    /// control, so it is taken only to copy, and once.
    public string? TakeSelectedText()
    {
        var text = _control.GetSelectedText();
        return string.IsNullOrEmpty(text)
            ? null
            : TerminalCopy.Unwrap(text, _control.Columns).Replace("\n", Environment.NewLine, StringComparison.Ordinal);
    }

    /// Ends the program and everything it started.
    public void Close() => _console.Dispose();

    /// Files dropped on the terminal reach the window: its window is not WPF's, so WPF never sees
    /// the drop (D-370).
    private void AcceptDrops()
    {
        foreach (var host in Descendants(_control).OfType<System.Windows.Interop.HwndHost>())
        {
            if (host.Handle != IntPtr.Zero)
            {
                WindowKeys.AcceptDrops(host.Handle);
            }
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var at = 0; at < VisualTreeHelper.GetChildrenCount(parent); at++)
        {
            var child = VisualTreeHelper.GetChild(parent, at);
            yield return child;
            foreach (var deeper in Descendants(child))
            {
                yield return deeper;
            }
        }
    }

    /// The size last passed to the pseudo console.
    private (int Rows, int Columns) _sent;

    /// Only a new count of rows or columns reaches the pseudo console. A layout that moves the
    /// terminal by a part of a pixel, as the header does when it opens, would otherwise make Claude
    /// Code draw its whole screen again for nothing.
    /// The control counts its rows and columns for its size now, and the pseudo console gets them.
    private void ResizeNow()
    {
        if (_control.ActualWidth <= 0 || _control.ActualHeight <= 0)
        {
            return;
        }

        var (rows, columns) = _control.TriggerResize(new Size(_control.ActualWidth, _control.ActualHeight));
        Send(rows, columns);
    }

    private void SyncSize() => Send(_control.Rows, _control.Columns);

    /// On the thread of the output: the screen takes the piece, and one redraw is asked for however
    /// many pieces come before the window gets to it.
    private void FeedShell(string data)
    {
        lock (_shellGate)
        {
            _shell!.Feed(data, Clock.ElapsedMilliseconds);
        }

        if (Interlocked.Exchange(ref _refreshQueued, 1) == 0)
        {
            // At most one count of the rows each RefreshEvery, and below the keys: a command that
            // prints fast once starved the input for as long as it printed.
            var wait = Math.Max(0, RefreshEvery - (Clock.ElapsedMilliseconds - Interlocked.Read(ref _refreshedAt)));
            Dispatcher.BeginInvoke(async () =>
            {
                if (wait > 0)
                {
                    await Task.Delay((int)wait);
                }

                Interlocked.Exchange(ref _refreshedAt, Clock.ElapsedMilliseconds);
                Interlocked.Exchange(ref _refreshQueued, 0);
                RefreshShown();
            }, DispatcherPriority.Background);
        }
    }

    /// How often, in milliseconds, the blocks follow output that keeps coming.
    private const long RefreshEvery = 50;

    private long _refreshedAt;

    /// One clock for the times of the shell, in milliseconds.
    private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();

    /// A session that is not open counts its rows once, when it is shown again.
    private bool _blocksStale;

    private void RefreshShown()
    {
        if (_blocks!.IsVisible)
        {
            _blocks.Refresh();
        }
        else
        {
            _blocksStale = true;
        }
    }

    /// The window of the control is shown only after the surface drew its own ground where it
    /// stands. Windows does not draw the window of Aiko again under a child window, so whatever was
    /// there when the child came stays under it: the dots of the loader, or nothing at all. When the
    /// control misses a frame, as it does while Claude Code draws its whole screen again, that shows
    /// through for a moment (a flicker with the loader in it). With the ground drawn first, the moment
    /// shows the same dark ground as the terminal. The ground is also painted at once here, as WPF draws
    /// on a thread of its own and may be late (ChildGround, D-568).
    /// Loaded comes after the frame is drawn and before the input, so a focus asked for by the window
    /// right after finds the control there.
    private void Uncover()
    {
        if (!IsVisible || !TerminalWanted)
        {
            return;
        }

        _control.Visibility = Visibility.Hidden;
        Dispatcher.BeginInvoke(() =>
        {
            if (IsVisible && TerminalWanted)
            {
                // WPF may not have put the ground on the screen yet: whatever stands there now would
                // stay under the control and show each time it hides (D-568).
                ChildGround.Paint(this, TerminalColors.Ground);
                _control.Visibility = Visibility.Visible;
            }
        }, DispatcherPriority.Loaded);
    }

    /// The control has the screen: always for Claude Code, and for a command line only while a program
    /// takes the whole screen.
    private bool TerminalWanted => _shell is null || _shell.FullScreen;

    private void ShowFullScreen(bool on)
    {
        _blocks!.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        if (on)
        {
            // A hidden control did not count its rows again; the program needs the real size.
            ResizeNow();
            Uncover();
        }
        else
        {
            _control.Visibility = Visibility.Hidden;
        }

        FullScreenChanged?.Invoke(on);
    }

    private void Send(int rows, int columns)
    {
        var size = (Rows: rows, Columns: columns);
        if (size.Rows > 0 && size.Columns > 0 && size != _sent)
        {
            _sent = size;
            _console.Resize((uint)size.Rows, (uint)size.Columns);
            if (_shell is not null)
            {
                lock (_shellGate)
                {
                    _shell.Resize(size.Columns, size.Rows);
                }
            }
        }
    }

    /// The scheme of the control, from the one table of terminal colours.
    private static readonly TerminalTheme Theme = new()
    {
        DefaultBackground = Rgb(TerminalColors.Hex(TerminalColors.Ground)),
        DefaultForeground = Rgb(TerminalColors.Text),
        DefaultSelectionBackground = Rgb(TerminalColors.Selection),
        CursorStyle = CursorStyle.BlinkingBar,
        ColorTable = [.. TerminalColors.Ansi.Select(Rgb)],
    };

    /// 0xRRGGBB to the COLORREF of Windows, 0x00BBGGRR.
    private static uint Rgb(uint hex) => ((hex & 0xFF) << 16) | (hex & 0xFF00) | ((hex >> 16) & 0xFF);
}
