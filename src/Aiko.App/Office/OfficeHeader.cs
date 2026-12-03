using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The row at the top of an Office screen and of the card: what the screen holds on the left, its
/// actions as icons on the right (D-473), a hairline under it. The name of a section is its tab in
/// the title bar (D-535), so a row has only what the section needs; Today has none.
static class OfficeHeader
{
    /// The whole bar: 44 high with its line, the page gutter inside on the left and 6 on the right.
    /// The left part takes the room the actions leave. Its actions are IconAction of the bar size.
    public static FrameworkElement Bar(UIElement left, params UIElement[] actions)
    {
        var row = new DockPanel { LastChildFill = true };
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var action in actions)
        {
            right.Children.Add(action);
        }

        DockPanel.SetDock(right, Dock.Right);
        row.Children.Add(right);
        row.Children.Add(left);

        var bar = new DockPanel();
        var line = new Rule();
        DockPanel.SetDock(line, Dock.Bottom);
        bar.Children.Add(line);
        bar.Children.Add(new Border { Height = 43, Padding = new Thickness(OfficeParts.Gutter, 0, 6, 0), Child = row });
        return bar;
    }

    /// "Decks / [icon] name" of a deck. "Decks" goes back to the list.
    public static FrameworkElement Crumb(OfficeScene scene, FrameworkElement icon, string name)
    {
        var crumb = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var back = Text(Strings.OfficeDecks + " /", "TextBody", "QuietText", FontWeights.Normal);
        back.Cursor = Cursors.Hand;
        FadeOnHover(back);
        back.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            scene.Go(new OfficePlace(OfficePage.Decks));
        };
        crumb.Children.Add(back);
        icon.Margin = new Thickness(8, 0, 8, 0);
        icon.VerticalAlignment = VerticalAlignment.Center;
        crumb.Children.Add(icon);
        crumb.Children.Add(Text(name, "TextBody", "Ink", FontWeights.Medium));
        return crumb;
    }
}
