using System.Windows;
using System.Windows.Media;

namespace Aiko.Checks;

/// The one walk through the drawn parts of a window, for the checks that look for a button, a
/// field or a list by what it shows.
static class Tree
{
    /// The part itself and every part drawn inside it, depth first.
    public static IEnumerable<DependencyObject> Walk(DependencyObject root)
    {
        yield return root;
        for (var at = 0; at < VisualTreeHelper.GetChildrenCount(root); at++)
        {
            foreach (var part in Walk(VisualTreeHelper.GetChild(root, at)))
            {
                yield return part;
            }
        }
    }

    /// The first part of the type that matches, the root included, or null.
    public static T? Find<T>(DependencyObject root, Func<T, bool> match)
        where T : DependencyObject =>
        Walk(root).OfType<T>().FirstOrDefault(match);
}
