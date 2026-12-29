using System.Windows;
using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The island: the face of Aiko and the signs of the sessions with their numbers (D-673). It keeps one
/// shape: only a new mark of a session makes it wider.
///
/// The limits are in its tooltip. The face says only that one of them is near its end.
public partial class IslandPanel : UserControl
{
    private ScreenEdge _edge;
    private bool _docked = true;

    public IslandPanel() => InitializeComponent();

    /// The face she has now (D-211). animate: false for one that is there from the start.
    public void ShowFace(AikoFace face, bool animate = true) => Face.Show(face, animate);

    /// A line on every side but the one at the screen: there the island reads as a part of the edge.
    internal static Thickness FreeSides(ScreenEdge edge) => edge switch
    {
        ScreenEdge.Top => new Thickness(1, 0, 1, 1),
        ScreenEdge.Bottom => new Thickness(1, 1, 1, 0),
        ScreenEdge.Left => new Thickness(0, 1, 1, 1),
        _ => new Thickness(1, 1, 0, 1),
    };

    /// Docked means pressed against the edge. In hand the island is a whole thing of its own: every
    /// corner cut and a hairline all round, with its face already in the place it has at the edge below.
    public void StandAt(ScreenEdge edge, bool docked = true)
    {
        (_edge, _docked) = (edge, docked);
        MakeRoom();
    }

    /// The numbers of the limits, for the tooltip.
    public void ShowLimits(IReadOnlyList<CardState> cards)
    {
        _cards = cards;
        WriteTip();
    }

    /// The room around the face is the same on every side: alone it stands in a square. After the marks of
    /// the sessions the room is a little wider. The line goes into it, so the face does not move by a pixel
    /// when the island lands and loses the line at the screen.
    private void MakeRoom()
    {
        var line = _docked ? FreeSides(_edge) : new Thickness(1);
        var depth = IslandPlacement.IsHorizontal(_edge) ? TopPadding : SidePadding;
        var end = _sessions.IsEmpty ? depth : EndPadding;
        Body.BorderThickness = line;
        Body.Padding = new Thickness(depth - line.Left, depth - line.Top, end - line.Right, depth - line.Bottom);
        MarkForMeasure();
    }

    /// Every element from the marks up to this panel is marked for measuring. Otherwise a measure of the
    /// panel stops at the first element that did not change, and hands back the old size.
    private void MarkForMeasure()
    {
        for (DependencyObject? element = Sessions; element is not null && element != this; element = System.Windows.Media.VisualTreeHelper.GetParent(element))
        {
            (element as UIElement)?.InvalidateMeasure();
        }

        InvalidateMeasure();
    }

    private SessionCounts _sessions = SessionCounts.None;
    private FrameworkElement? _waitingMark;

    /// The sessions after the face (D-364, D-409). The window around the panel follows the size.
    public void ShowSessions(SessionCounts sessions)
    {
        _sessions = sessions;
        DrawSessions();
        WriteTip();
        MakeRoom();
    }

    private IReadOnlyList<CardState> _cards = [];

    private void WriteTip() => ToolTip = TrayText.Tooltip(_cards, _sessions);

    /// The waiting session when the point, given by the mouse, is over the mark of "waits"; else null.
    public string? WaitingUnder(System.Windows.Input.MouseEventArgs e)
    {
        if (_waitingMark is not { IsVisible: true } mark || _sessions.FirstWaiting is not { } id)
        {
            return null;
        }

        var at = e.GetPosition(mark);
        return at.X >= -4 && at.Y >= -4 && at.X <= mark.ActualWidth + 4 && at.Y <= mark.ActualHeight + 4 ? id : null;
    }

    /// Room around the face. Along a side both lines of the island show, and it looks
    /// lower than along the top at the same height, so it is a little taller there.
    private const double TopPadding = 8;
    private const double SidePadding = 10;

    /// Room after the last mark of the sessions.
    private const double EndPadding = 12;

    /// The signs of the list of sessions, alone, each with its number (D-571, D-584), the
    /// most important first: «/» stopped, «?» the agent asks you, «~» free, then «*» works; each in a field of 12 with its number 4
    /// units after it; 12 units after the face, in the same row. With no session to count the face stands
    /// alone.
    private void DrawSessions()
    {
        Sessions.Children.Clear();
        _waitingMark = null;
        Sessions.Margin = _sessions.IsEmpty ? new Thickness(0) : new Thickness(12, 0, 0, 0);
        // The most important first (D-584): / stopped, ? asks you, ~ free; then * works.
        foreach (var (sign, count) in _sessions.Marks.Where(mark => mark.Count > 0))
        {
            var mark = AddMark(sign, count);
            if (sign == StateSigns.OfSession(TerminalActivity.Waiting))
            {
                _waitingMark = mark;
                _waitingMark.Cursor = System.Windows.Input.Cursors.Hand;
            }
        }
    }

    private FrameworkElement AddMark(StateSign sign, int count)
    {
        var mark = SessionMark(sign, count);
        if (Sessions.Children.Count > 0)
        {
            mark.Margin = new Thickness(10, 0, 0, 0);
        }

        Sessions.Children.Add(mark);
        return mark;
    }

    private static FrameworkElement SessionMark(StateSign sign, int count)
    {
        var (row, number) = SignMark.Counted(sign);
        number.Text = count.ToString(System.Globalization.CultureInfo.CurrentCulture);
        return row;
    }
}
