using System.Windows;
using System.Windows.Controls;

namespace Aiko.App;

/// The sessions of an environment on its tab: stopped, asking, free and working, each a sign of the
/// list of sessions with its number, the most important first, `/ 1 ? 1 ~ 2 * 3` (D-567, D-571,
/// D-584, D-587). A mark unfolds and
/// folds as the marks of the island do. It is kept between the drawings of the tab, so the motion
/// goes on when the tab is drawn anew.
sealed class TabMarks
{
    private readonly Dictionary<Aiko.Core.Series.StateSign, (UnfoldPanel Panel, TextBlock Number)> _marks = [];
    private bool _shown;

    public TabMarks()
    {
        foreach (var (sign, _) in Aiko.Core.Terminal.SessionCounts.None.Marks)
        {
            _marks[sign] = Mark(sign);
        }
    }

    public StackPanel Root { get; } = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

    public void Show(Aiko.Core.Terminal.SessionCounts sessions)
    {
        foreach (var (sign, count) in sessions.Marks)
        {
            Set(_marks[sign], count);
        }

        _shown = true;
    }

    private void Set((UnfoldPanel Panel, TextBlock Number) mark, int count)
    {
        // A mark that folds keeps its number until it is gone.
        if (count > 0)
        {
            mark.Number.Text = count.ToString(System.Globalization.CultureInfo.CurrentCulture);
        }

        if (mark.Panel.IsOpen != count > 0 || !_shown)
        {
            mark.Panel.SetOpen(count > 0, animate: _shown);
        }
    }

    /// The sign of the list alone, without brackets: a count has no column of marks.
    private (UnfoldPanel, TextBlock) Mark(Aiko.Core.Series.StateSign sign)
    {
        var (row, number) = SignMark.Counted(sign);
        row.Margin = new Thickness(8, 0, 0, 0);
        var panel = new UnfoldPanel { Child = row, VerticalAlignment = VerticalAlignment.Center };
        Root.Children.Add(panel);
        return (panel, number);
    }
}
