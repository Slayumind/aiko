using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The bar at the top of every Office screen and of the card, as in the mockups: what the screen
/// is on the left, its actions as icons on the right (D-473), a hairline under it.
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

    /// The name of a screen with a number after it in quiet text: "Decks 6".
    public static FrameworkElement Title(string text, int? count = null)
    {
        var title = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        title.Children.Add(Text(text, "TextBody", "Ink", FontWeights.Medium));
        if (count is { } number)
        {
            var quiet = Text(number.ToString(OfficeLook.Culture), "TextBody", "QuietText", FontWeights.Normal);
            quiet.Margin = new Thickness(8, 0, 0, 0);
            title.Children.Add(quiet);
        }

        return title;
    }

    /// "Decks / [icon] name" of a screen under the deck list. "Decks" goes back to the list. after
    /// stands 12 to the right of the name, such as the number of cards in the archive.
    public static FrameworkElement Crumb(OfficeScene scene, FrameworkElement icon, string name, UIElement? after = null)
    {
        var crumb = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var back = Text(Strings.OfficeDecks + " /", "TextBody", "QuietText", FontWeights.Normal);
        back.Cursor = Cursors.Hand;
        back.MouseEnter += (_, _) => back.Foreground = Tokens.Brush("Ink");
        back.MouseLeave += (_, _) => back.Foreground = Tokens.Brush("QuietText");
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
        if (after is FrameworkElement more)
        {
            more.Margin = new Thickness(12, 0, 0, 0);
            more.VerticalAlignment = VerticalAlignment.Center;
            crumb.Children.Add(more);
        }

        return crumb;
    }

    /// The crumb of a screen named by a plain icon: focus, roadmap, archive.
    public static FrameworkElement Crumb(OfficeScene scene, string icon, string name, UIElement? after = null) =>
        Crumb(scene, Glyph.Draw(icon, GlyphSize.Medium, "Ink"), name, after);
}
