using Aiko.Core.Series;

namespace Aiko.App;

/// The widths of the side panels (D-560). The widths go to terminal.json through the window that
/// owns this. Without a window, as in a check, it keeps them in memory only.
sealed class PaneMemory(Func<Pane, double?>? saved = null, Action<Pane, double>? save = null)
{
    private readonly Dictionary<Pane, double> _widths = [];

    /// The width the person gave the panel, or null for its default.
    public double? Saved(Pane pane) => _widths.TryGetValue(pane, out var width) ? width : saved?.Invoke(pane);

    /// A drag of the line ended at this width.
    public void Save(Pane pane, double width)
    {
        _widths[pane] = width;
        save?.Invoke(pane, width);
    }
}
