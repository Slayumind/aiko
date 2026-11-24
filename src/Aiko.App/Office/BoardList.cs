using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Aiko.Core.Office;

namespace Aiko.App;

enum BoardRowKind
{
    /// The "+" row of the backlog: a new card.
    Add,

    /// The name of a release, a goal or "No release", and the number of its cards in the column.
    Group,

    Card,
}

/// One row of a column of the deck screen. Make draws it: the list asks only for the rows that are
/// on screen (D-487), so a column of hundreds of cards scrolls without building them all.
sealed record BoardRow(BoardRowKind Kind, CardStatus Status, int? Group, OfficeCard? Card, Func<FrameworkElement> Make);

/// The place of a row in a virtual list: it draws the row it is given, again when the list reuses it
/// for another row.
public sealed class BoardRowHost : Decorator
{
    public BoardRowHost() => DataContextChanged += (_, e) => Child = (e.NewValue as BoardRow)?.Make();

    internal BoardRow? Row => DataContext as BoardRow;
}

/// A list that builds only the rows on screen and scrolls by pixels, with the thin scroll bar of
/// the window. The rows are BoardRow items.
static class BoardList
{
    public static ItemsControl Make()
    {
        var scroll = new FrameworkElementFactory(typeof(ScrollViewer), ScrollName);
        scroll.SetValue(FrameworkElement.StyleProperty, OfficeParts.StyleOf("QuietScroll"));
        scroll.SetValue(ScrollViewer.CanContentScrollProperty, true);
        scroll.SetValue(UIElement.FocusableProperty, false);
        scroll.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));

        var list = new ItemsControl
        {
            Template = new ControlTemplate(typeof(ItemsControl)) { VisualTree = scroll },
            ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel))),
            ItemTemplate = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(BoardRowHost)) },
            Focusable = false,
        };
        VirtualizingPanel.SetIsVirtualizing(list, true);
        VirtualizingPanel.SetVirtualizationMode(list, VirtualizationMode.Recycling);
        VirtualizingPanel.SetScrollUnit(list, ScrollUnit.Pixel);
        VirtualizingPanel.SetIsVirtualizingWhenGrouping(list, true);
        return list;
    }

    public static ScrollViewer? Scroll(ItemsControl list)
    {
        list.ApplyTemplate();
        return list.Template.FindName(ScrollName, list) as ScrollViewer;
    }

    /// Scrolls the list so that the row with this index stands at the top, as far as the list goes.
    public static void ShowAtTop(ItemsControl list, int index)
    {
        if (Scroll(list) is not { } scroll || index < 0)
        {
            return;
        }

        // From the bottom, the row comes into view at the top edge.
        scroll.ScrollToBottom();
        list.UpdateLayout();
        if (Panel(list) is { } panel)
        {
            panel.BringIndexIntoViewPublic(index);
        }
    }

    /// The row under a point of the list, with the element that draws it.
    public static (BoardRow Row, FrameworkElement Element)? RowAt(ItemsControl list, Point point)
    {
        if (point.X < 0 || point.Y < 0 || point.X > list.ActualWidth || point.Y > list.ActualHeight)
        {
            return null;
        }

        DependencyObject? hit = list.InputHitTest(point) as DependencyObject;
        while (hit is not null and not BoardRowHost)
        {
            hit = hit is Visual ? VisualTreeHelper.GetParent(hit) : LogicalTreeHelper.GetParent(hit);
        }

        return hit is BoardRowHost { Row: { } row, Child: FrameworkElement element } ? (row, element) : null;
    }

    private static VirtualizingStackPanel? Panel(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is VirtualizingStackPanel panel)
            {
                return panel;
            }

            if (Panel(child) is { } inner)
            {
                return inner;
            }
        }

        return null;
    }

    private const string ScrollName = "Scroll";
}
