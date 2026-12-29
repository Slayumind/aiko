using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The island: one ring per environment. Folded it shows nothing else and stays out of the way.
/// Unfolded, on a hover or for a moment when a limit crosses a threshold, a percentage slides out
/// beside each ring (D-161), so the card is needed less often.
///
/// It does carry the numbers in its tooltip. A ring and a colour say nothing to a screen reader,
/// and nothing at all to somebody who cannot tell the green from the red.
public partial class IslandPanel : UserControl
{
    private const double RingSize = 18;

    private readonly List<UnfoldPanel> _labels = [];
    private readonly Dictionary<string, TextBlock> _percents = [];
    private bool _unfolded;

    /// Opens or closes the percentages. The window around the panel follows the size while it moves.
    public void Unfold(bool open, bool animate = true)
    {
        _unfolded = open;
        foreach (var label in _labels)
        {
            label.SetOpen(open, animate);
        }
    }

    public bool IsUnfolded => _unfolded;

    private readonly IslandFaceAnimator _faces;

    public IslandPanel()
    {
        InitializeComponent();
        _faces = new IslandFaceAnimator(Rings, Face, FaceFit);
    }

    public void ShowFace(System.Windows.Media.ImageSource face) => _faces.Show(face);

    public void HideFace() => _faces.Hide();

    /// For a snapshot: the face fully there, without the way to it.
    public void SetFace(IconFrame frame, System.Windows.Media.ImageSource? face) => _faces.Set(frame, face);

    /// A line on every side but the one at the screen: there the island reads as a part of the edge.
    internal static Thickness FreeSides(ScreenEdge edge) => edge switch
    {
        ScreenEdge.Top => new Thickness(1, 0, 1, 1),
        ScreenEdge.Bottom => new Thickness(1, 1, 1, 0),
        ScreenEdge.Left => new Thickness(0, 1, 1, 1),
        _ => new Thickness(1, 1, 0, 1),
    };

    /// Docked means pressed against the edge. In hand the island is a whole thing of its own: every
    /// corner cut and a hairline all round, with its rings already laid out for the edge below.
    public void Show(IReadOnlyList<CardState> cards, ScreenEdge edge, bool docked = true)
    {
        // The island is one row at every edge, the same as along the top.
        DrawSessions();

        Body.BorderThickness = docked ? FreeSides(edge) : new Thickness(1);

        // The missing line goes into the padding, so the rings do not move by a pixel on landing.
        var line = Body.BorderThickness;
        var depth = IslandPlacement.IsHorizontal(edge) ? TopPadding : SidePadding;
        Body.Padding = new Thickness(12 - line.Left, depth - line.Top, 12 - line.Right, depth - line.Bottom);

        // Around the face the room is the same on every side: the island closes in on the side where
        // its padding is wider, and the face overlaps that padding.
        var across = Body.Padding.Left + Body.Padding.Right + line.Left + line.Right;
        var along = Body.Padding.Top + Body.Padding.Bottom + line.Top + line.Bottom;
        FaceFit.Target = new Size(
            Math.Max(0, RingSize - Math.Max(0, across - along)),
            Math.Max(0, RingSize - Math.Max(0, along - across)));

        _cards = cards;
        WriteTip();

        Rings.Children.Clear();
        _labels.Clear();
        _percents.Clear();
        foreach (var card in cards)
        {
            var row = card.IconRow;
            var item = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = Gap(Rings.Children.Count == 0),
            };
            // Open, each ring says whose it is: the letter of its environment before it (D-421).
            item.Children.Add(Unfolding(EnvironmentInitial.Of(card.Environment), before: true, "Muted"));
            item.Children.Add(new RingGauge(row?.Percent, row?.Tone ?? LimitTone.Unknown, RingSize));
            // No numbers yet: the place stays empty, and the tip says it in words.
            if (row is { } known)
            {
                var percent = Unfolding($"{known.Percent}%", before: false, "Ink");
                _percents[card.Environment] = (TextBlock)percent.Child;
                item.Children.Add(percent);
            }

            Rings.Children.Add(item);
        }

        // With nothing set up at all the island still shows one thin ring, so it is visible and
        // says "waiting" instead of disappearing.
        if (Rings.Children.Count == 0)
        {
            Rings.Children.Add(new RingGauge(null, LimitTone.Unknown, RingSize));
        }

        MarkForMeasure();
    }

    /// Every element from the rings and the percentages up to this panel is marked for measuring.
    /// Otherwise a measure of the panel stops at the first element that did not change, and hands
    /// back the old size: an unfolding percentage would not have widened the window.
    public void MarkForMeasure()
    {
        foreach (var start in _labels.Cast<UIElement>().Append(Rings))
        {
            for (DependencyObject? element = start; element is not null && element != this; element = System.Windows.Media.VisualTreeHelper.GetParent(element))
            {
                (element as UIElement)?.InvalidateMeasure();
            }
        }

        InvalidateMeasure();
    }

    /// The percents of these environments crossed a step of their limit: each breaks once.
    public void Glitch(IEnumerable<string> environments)
    {
        foreach (var environment in environments)
        {
            if (_percents.TryGetValue(environment, out var percent))
            {
                Spice.Glitch(percent);
            }
        }
    }

    /// A word that unfolds with the island: after the ring or, with before, in front of it.
    private UnfoldPanel Unfolding(string text, bool before, string tone)
    {
        var words = new TextBlock
        {
            Text = text,
            FontFamily = Tokens.Mono,
            FontSize = Tokens.Get<double>("TextTiny"),
            Foreground = Tokens.Brush(tone),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = before ? new Thickness(0, 0, 6, 0) : new Thickness(6, 0, 0, 0),
        };

        var label = new UnfoldPanel
        {
            Child = words,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        label.SetOpen(_unfolded, animate: false);
        _labels.Add(label);
        return label;
    }

    private SessionCounts _sessions = SessionCounts.None;
    private FrameworkElement? _waitingMark;

    /// The sessions after the rings (D-364, D-409). The window around the panel follows the size.
    public void ShowSessions(SessionCounts sessions)
    {
        _sessions = sessions;
        DrawSessions();
        WriteTip();
        MarkForMeasure();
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

    /// Room above and below the rings. Along a side both lines of the island show, and it looks
    /// lower than along the top at the same height, so it is a little taller there.
    private const double TopPadding = 8;
    private const double SidePadding = 10;

    /// The signs of the list of sessions, alone, each with its number (D-571, D-584), the
    /// most important first: «/» stopped, «?» the agent asks you, «~» free, then «*» works; each in a field of 12 with its number 4
    /// units after it; 12 units after the rings, in the same row. With no session to count the island
    /// is as it was.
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

    private static Thickness Gap(bool first) => first ? new Thickness(0) : new Thickness(8, 0, 0, 0);
}
