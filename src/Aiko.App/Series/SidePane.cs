using System.Windows;
using Aiko.Core.Series;

namespace Aiko.App;

/// A side panel of the window whose width the person sets (D-560): the list of sessions at the left and
/// the panel of a screen at the right take their width, their handle and their slide from here. The room
/// slides and cuts; its inside keeps its width, so it is cut, not squeezed.
///
///     var side = new SidePane(Pane.Plan, onRight: true, room, inside, () => memory, () => ActualWidth, Place);
///     side.Stand(side.Width, slide: true);
sealed class SidePane
{
    private readonly Pane _pane;
    private readonly FrameworkElement _inside;
    private readonly Func<PaneMemory> _memory;
    private readonly Func<double> _window;
    private readonly Action<bool> _place;
    private readonly SlidingWidth _slide;

    /// memory: where the width is kept. window: the width the rule measures against. place: the owner puts
    /// the panel at its width again, sliding or at once: the owner alone knows whether it is folded.
    public SidePane(
        Pane pane, bool onRight, FrameworkElement room, FrameworkElement inside, Func<PaneMemory> memory, Func<double> window, Action<bool> place)
    {
        _pane = pane;
        _inside = inside;
        _memory = memory;
        _window = window;
        _place = place;
        _slide = new SlidingWidth(room);
        Handle = new PaneDivider(onRight) { StartWidth = () => room.ActualWidth };
        Handle.Dragging += to => Drag(to, dropped: false);
        Handle.Dropped += to => Drag(to, dropped: true);
        Handle.Reset += Reset;
    }

    /// The line of the panel under the mouse. The owner puts it over the edge of the room.
    public PaneDivider Handle { get; }

    /// The width in this window: the one the person gave the panel, kept by the rule.
    public double Width => PaneWidths.Shown(_pane, _memory().Saved(_pane), _window());

    /// The line was let go past the edge: the panel folds away or goes, as the owner decides.
    public event Action? Folded;

    /// The panel stands or slides to a width; folded, its room is gone and its inside keeps the width.
    public void Stand(double width, bool slide, bool folded = false)
    {
        _inside.Width = width;
        _slide.To(folded ? 0 : width, slide);
    }

    internal void Drag(double width, bool dropped)
    {
        var drop = PaneWidths.Dropped(width, _window());
        if (!dropped)
        {
            if (!drop.Folded)
            {
                _inside.Width = drop.Width;
            }

            _slide.To(drop.Width, slide: false);
        }
        else if (drop.Folded)
        {
            Folded?.Invoke();
        }
        else
        {
            _memory().Save(_pane, drop.Width);
            _place(false);
        }
    }

    internal void Reset()
    {
        _memory().Save(_pane, PaneWidths.Default(_pane));
        _place(true);
    }
}
