using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Aiko.App;

public partial class IslandWindow : Window
{
    private IslandPosition _position = IslandPosition.Default;

    public IslandWindow()
    {
        InitializeComponent();

        MouseLeftButtonDown += OnPressed;
        MouseMove += OnMoved;
        MouseLeftButtonUp += OnReleased;
        LostMouseCapture += (_, _) => EndDrag();

        // The mouse over the island shows its numbers; a click opens the terminal window (D-372).
        MouseEnter += (_, _) =>
        {
            if (!_pressed)
            {
                Unfold(true);
            }
        };
        MouseLeave += (_, _) =>
        {
            if (!_revealing && !_pressed)
            {
                Unfold(false);
            }
        };

        _revealEnds = new DispatcherTimer { Interval = IslandReveal.For };
        _revealEnds.Tick += (_, _) =>
        {
            _revealEnds.Stop();
            _revealing = false;
            if (!IsMouseOver)
            {
                Unfold(false);
            }
        };

        // The window sizes itself to its content, and that happens after it is shown. Placing it
        // before then puts it wherever a width of zero lands, which is beside the middle instead
        // of in it.
        SizeChanged += (_, _) =>
        {
            if (!_dragging)
            {
                PlaceAt(_position, log: !_following);
            }
        };
    }

    // ---- unfolding (D-161): on a hover, and by itself for a moment when a limit crosses a threshold ----

    private readonly DispatcherTimer _revealEnds;
    private bool _revealing;
    private bool _following;
    private DateTime _followUntil;

    /// The environments whose percent breaks once the island is open and the words can be seen.
    private IReadOnlyList<string> _risen = [];

    /// Also used by --try-unfold, which opens the island without a mouse.
    internal void Unfold(bool open)
    {
        if (Panel.IsUnfolded == open)
        {
            return;
        }

        Panel.Unfold(open);
        FollowTheSize();
    }

    /// The window keeps the size of the panel while the percentages slide or a face fades, one frame at a
    /// time, and stops following the moment they are done: no frames while nothing moves.
    private void FollowTheSize()
    {
        var until = DateTime.UtcNow + (Motion.IsOn ? Motion.Screen.TimeSpan : TimeSpan.Zero) + Motion.IslandSettle;
        if (until > _followUntil)
        {
            _followUntil = until;
        }

        if (_following)
        {
            return;
        }

        _following = true;
        CompositionTarget.Rendering += OnFollowFrame;
    }

    private void OnFollowFrame(object? sender, EventArgs e)
    {
        Panel.MarkForMeasure();
        Fit();
        PlaceAt(_position, log: false);

        if (DateTime.UtcNow > _followUntil)
        {
            CompositionTarget.Rendering -= OnFollowFrame;
            _following = false;
            GlitchRisen();
        }
    }

    private void GlitchRisen()
    {
        if (Panel.IsUnfolded)
        {
            Panel.Glitch(_risen);
        }

        _risen = [];
    }

    /// Opens the island for a moment without a hover, so the numbers that just crossed a step of
    /// their limit are seen.
    private void Reveal(IReadOnlyList<string> risen)
    {
        _risen = risen;
        _revealing = true;
        _revealEnds.Stop();
        _revealEnds.Start();
        Unfold(true);
        if (!_following)
        {
            GlitchRisen();
        }
    }

    /// A click on the island, away from the mark of "waits": the terminal window opens (D-372).
    public event Action? Clicked;

    /// Raised after a drag, with the edge the island ended up on.
    public event Action<IslandPosition>? Moved;

    /// A click on the mark of "waits" (D-355): the id of the waiting session to open.
    public event Action<string>? SessionRequested;

    /// The marks of the sessions after the rings (D-364). New counts change the size, never the place.
    public void ShowSessions(Aiko.Core.Terminal.SessionCounts sessions)
    {
        Panel.ShowSessions(sessions);
        if (_dragging || !IsVisible)
        {
            return;
        }

        Fit();
        PlaceAt(_position, log: false);
    }

    public void Show(IReadOnlyList<CardState> cards, IslandPosition position)
    {
        _position = position;
        Cards = cards;
        Panel.Show(cards, position.Edge);

        if (!IsVisible)
        {
            // See through until it is in place, or it would flash in the corner of the screen.
            Opacity = 0;
            Show();
        }

        Fit();
        PlaceAt(position);
        Opacity = 1;
    }

    /// The window takes exactly the size of what it holds.
    ///
    /// Letting the window size itself kept the width from the first layout, so an island that grew
    /// or shrank did not fit what it held.
    private void Fit()
    {
        Panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        // Read once: setting the width resizes the window at once, the panel is measured again inside
        // the old height, and its size then reads as that height.
        var size = Panel.DesiredSize;
        Width = size.Width;
        Height = size.Height;
        UpdateLayout();
    }

    /// Puts the island on the edge it belongs to, on the screen it is currently over.
    public void PlaceAt(IslandPosition position, bool log = true)
    {
        var work = WorkArea();
        var placed = IslandPlacement.Shifted(IslandPlacement.Place(position, ActualWidth, ActualHeight, work), position.Edge, work, _shift);

        Left = placed.X;
        Top = placed.Y;

        if (!log)
        {
            return;
        }

        Log.Write(
            $"island placed: work {work.X},{work.Y} {work.Width}x{work.Height}, " +
            $"size {ActualWidth:0}x{ActualHeight:0}, at {Left:0},{Top:0}, " +
            $"dpi {VisualTreeHelper.GetDpi(this).DpiScaleX:0.00}");
    }

    // ---- in hand (D-161): the island follows the mouse and a slot shows where it will land; let go,
    // and it snaps there ----

    /// Further than this, a press is a drag and not a click.
    private const double DragFrom = 3;

    private bool _pressed;
    private bool _dragging;
    private Point _pressedAt;

    /// Where in the island the mouse holds it, as a share of its size: an island that changes its
    /// size stays in the hand at the same spot.
    private Point _grip;

    private ScreenEdge _handEdge;
    private IslandSlot? _slot;

    private void OnPressed(object sender, MouseButtonEventArgs e)
    {
        PressAt(MouseOnScreen(e));
        CaptureMouse();
        e.Handled = true;
    }

    private void OnMoved(object sender, MouseEventArgs e)
    {
        if (_pressed)
        {
            HoldAt(MouseOnScreen(e));
        }
    }

    /// The island taken in hand at this point of the screen. The mouse handlers call it, and so does
    /// --try-landing, which drags the island from code without touching the person's mouse.
    internal void PressAt(Point cursor)
    {
        Spice.End(this);
        _pressed = true;
        _pressedAt = cursor;
        _grip = new Point((_pressedAt.X - Left) / ActualWidth, (_pressedAt.Y - Top) / ActualHeight);
    }

    internal void HoldAt(Point cursor)
    {
        if (!_dragging)
        {
            if (Math.Abs(cursor.X - _pressedAt.X) < DragFrom && Math.Abs(cursor.Y - _pressedAt.Y) < DragFrom)
            {
                return;
            }

            StartDrag();
        }

        var work = WorkArea();
        var edge = IslandPlacement.NearestEdge(cursor.X, cursor.Y, work, _handEdge);
        if (edge != _handEdge)
        {
            // The island takes the height it has at the new edge while it is still in hand.
            _handEdge = edge;
            Panel.Show(Cards, edge, docked: false);
            Fit();
        }

        Left = cursor.X - (ActualWidth * _grip.X);
        Top = cursor.Y - (ActualHeight * _grip.Y);

        var centreX = Left + (ActualWidth / 2);
        var centreY = Top + (ActualHeight / 2);
        var landing = IslandPlacement.DropAt(edge, centreX, centreY, ActualWidth, ActualHeight, work);
        _slot?.PlaceOn(IslandPlacement.Place(landing, ActualWidth, ActualHeight, work), edge);
    }

    /// Lets the island go where it is, as a mouse button coming up would.
    internal void LetGo() => EndDrag();

    private void OnReleased(object sender, MouseButtonEventArgs e)
    {
        if (!_pressed)
        {
            return;
        }

        var wasDragging = _dragging;
        EndDrag();

        // A press that moved nothing is a click: on the mark of "waits" it opens that session,
        // anywhere else the terminal window.
        if (!wasDragging)
        {
            if (Panel.WaitingUnder(e) is { } waiting)
            {
                SessionRequested?.Invoke(waiting);
            }
            else
            {
                Clicked?.Invoke();
            }
        }
    }

    private void StartDrag()
    {
        _dragging = true;
        _revealing = false;
        _revealEnds.Stop();
        Panel.Unfold(false, animate: false);
        _handEdge = _position.Edge;

        Panel.Show(Cards, _handEdge, docked: false);
        Fit();
        _slot = new IslandSlot();
        _slot.Shown += () => TaskbarOrder.PutOnTop(this);
    }

    /// Lets go: the island lands in the slot, and the slot goes away.
    private void EndDrag()
    {
        var wasDragging = _dragging;
        _pressed = false;
        _dragging = false;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }

        _slot?.Close();
        _slot = null;

        if (!wasDragging)
        {
            return;
        }

        var work = WorkArea();
        var landed = IslandPlacement.DropAt(_handEdge, Left + (ActualWidth / 2), Top + (ActualHeight / 2), ActualWidth, ActualHeight, work);
        LandAt(landed);
        Moved?.Invoke(_position);
    }

    /// How far the island stands from its place while it lands; 0 at rest.
    private double _shift;

    /// The island lands with a snap. The window itself moves, so nothing on it is cut and its rings and
    /// numbers stay as they are.
    internal void LandAt(IslandPosition position)
    {
        _position = position;
        Panel.Show(Cards, position.Edge);
        Fit();
        PlaceAt(position);
        Spice.Snap(this, shift =>
        {
            _shift = shift;
            PlaceAt(_position, log: false);
        });
    }

    /// The mouse in the units WPF places windows in. Measured against this window while it holds the
    /// mouse, which works just as well outside it.
    private Point MouseOnScreen(MouseEventArgs e)
    {
        var inside = e.GetPosition(this);
        return new Point(Left + inside.X, Top + inside.Y);
    }

    private IReadOnlyList<CardState> Cards { get; set; } = [];

    /// The island changes size with the face, so the window follows it for the length of the fade.
    public void ShowFace(System.Windows.Media.ImageSource face)
    {
        Panel.ShowFace(face);
        FollowTheSize();
    }

    public void HideFace()
    {
        Panel.HideFace();
        FollowTheSize();
    }

    public void Update(IReadOnlyList<CardState> cards)
    {
        var risen = IslandReveal.Risen(Cards, cards);
        Cards = cards;

        // New numbers while the island is in hand change the rings, never where it is.
        if (_dragging)
        {
            Panel.Show(cards, _handEdge, docked: false);
            return;
        }

        Panel.Show(cards, _position.Edge);
        Fit();
        PlaceAt(_position, log: false);

        if (risen.Count > 0)
        {
            Reveal(risen);
        }
    }

    /// The working area of the monitor this window is on, in the units WPF uses. Not
    /// SystemParameters.WorkArea: that one only ever describes the main screen.
    private Box WorkArea()
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        var handle = new WindowInteropHelper(this).Handle;

        if (handle == IntPtr.Zero)
        {
            var fallback = SystemParameters.WorkArea;
            return new Box(fallback.X, fallback.Y, fallback.Width, fallback.Height);
        }

        var monitor = PInvoke.MonitorFromWindow((HWND)handle, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFO>() };

        if (!PInvoke.GetMonitorInfo(monitor, ref info))
        {
            var fallback = SystemParameters.WorkArea;
            return new Box(fallback.X, fallback.Y, fallback.Width, fallback.Height);
        }

        var work = info.rcWork;
        return new Box(
            work.left / dpi.DpiScaleX,
            work.top / dpi.DpiScaleY,
            (work.right - work.left) / dpi.DpiScaleX,
            (work.bottom - work.top) / dpi.DpiScaleY);
    }
}
