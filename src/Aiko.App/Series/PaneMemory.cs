using Aiko.Core.Series;

namespace Aiko.App;

/// The widths of the side panels and which of them are folded (D-560). The widths go to
/// terminal.json through the window that owns this; the folds live as long as the window, as the
/// fold of the list of sessions does (D-558). Without a window, as in a check, it keeps both in
/// memory only.
sealed class PaneMemory(Func<Pane, double?>? saved = null, Action<Pane, double>? save = null)
{
    private readonly Dictionary<Pane, double> _widths = [];
    private readonly HashSet<Pane> _folded = [];

    /// The width the person gave the panel, or null for its default.
    public double? Saved(Pane pane) => _widths.TryGetValue(pane, out var width) ? width : saved?.Invoke(pane);

    /// A drag of the line ended at this width.
    public void Save(Pane pane, double width)
    {
        _widths[pane] = width;
        save?.Invoke(pane, width);
    }

    public bool Folded(Pane pane) => _folded.Contains(pane);

    public void Fold(Pane pane, bool folded)
    {
        if (folded)
        {
            _folded.Add(pane);
        }
        else
        {
            _folded.Remove(pane);
        }
    }
}
