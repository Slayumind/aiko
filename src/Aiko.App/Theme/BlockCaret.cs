using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Aiko.App;

/// The block caret of the series (mock-ss-2, the query of the search): a cell of ink one
/// character wide in place of the thin line of a TextBox, with the character under it in the
/// ground colour, as a terminal draws it. It stands where the caret is, at the end of a
/// selection. It is for a field that lives only while it has the keys, as the new name
/// of a session, so it shows as long as the field does. It does not blink: nothing in the window
/// moves while nothing changes.
///
///     line.Children.Add(BlockCaret.Around(field));
static class BlockCaret
{
    /// Where a TextBox starts its text inside its padding, the room of its own caret.
    private const double TextInset = 2;

    /// The field in a cell with its block caret over it.
    public static FrameworkElement Around(TextBox field)
    {
        field.CaretBrush = Brushes.Transparent;
        var under = new TextBlock
        {
            FontFamily = field.FontFamily,
            FontSize = field.FontSize,
            Foreground = Tokens.Brush("Background"),
        };
        var block = new Border
        {
            Background = Tokens.Brush("Ink"),
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
            Width = CellWidth(field),
            Child = under,
        };
        var layer = new Canvas { IsHitTestVisible = false, ClipToBounds = true, Children = { block } };
        var cell = new Grid { Children = { field, layer } };

        // The type is mono: the caret stands a whole number of cells from the start of the text,
        // which a TextBox keeps 2 inside its padding. Counted, not asked of the box, so it stands
        // in the first frame too, before the box has laid out its text.
        void Place()
        {
            var index = field.SelectionStart + field.SelectionLength;
            var height = Math.Ceiling(field.FontFamily.LineSpacing * field.FontSize);
            var left = field.BorderThickness.Left + field.Padding.Left + TextInset + (index * block.Width) - field.HorizontalOffset;
            var top = (field.ActualHeight - height) / 2;
            var corner = field.TranslatePoint(new Point(left, top), layer);
            Canvas.SetLeft(block, corner.X);
            Canvas.SetTop(block, corner.Y);
            block.Height = height;
            under.Text = index < field.Text.Length ? field.Text[index].ToString() : "";
            block.Visibility = Visibility.Visible;
        }

        void Later() => field.Dispatcher.BeginInvoke(Place, System.Windows.Threading.DispatcherPriority.Render);

        field.SelectionChanged += (_, _) => Later();
        field.TextChanged += (_, _) => Later();
        field.SizeChanged += (_, _) => Place();
        return cell;
    }

    /// One character of the field's type: the type is mono, so every cell is as wide.
    private static double CellWidth(TextBox field) => new FormattedText(
        "0",
        CultureInfo.CurrentCulture,
        FlowDirection.LeftToRight,
        new Typeface(field.FontFamily, field.FontStyle, field.FontWeight, field.FontStretch),
        field.FontSize,
        Brushes.Black,
        1.0).WidthIncludingTrailingWhitespace;
}
