using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Aiko.App;

/// The rows of a list that floats over the window (DESIGN, «Подложка — от края до края»): a menu,
/// a drop-down, the choice of a repeat, the choices of the field. One height, the words ListInset
/// from the edges, and the ground of a lit row from edge to edge: the panel has no inner padding.
/// Each list had its own height and air before (D-609).
static class FloatingList
{
    public static double RowHeight => Tokens.Get<double>("ListRow");

    public static double Inset => Tokens.Get<double>("ListInset");

    /// The air of a row: the words Inset from the edges, nothing above or under.
    public static Thickness RowPadding => new(Inset, 0, Inset, 0);

    /// A row of one line, its words in the middle of its height.
    public static Border Row(FrameworkElement words)
    {
        words.VerticalAlignment = VerticalAlignment.Center;
        return new Border { Height = RowHeight, Padding = RowPadding, Cursor = Cursors.Hand, Child = words };
    }
}
