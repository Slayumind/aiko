using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The bar at the top of every Office screen, as in the mockups: what the screen is on the left,
/// the screen's actions as icons on the right (D-473), a hairline under it.
static class OfficeHeader
{
    /// The whole bar: 44 high, 20 inside on the left and 6 on the right.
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
        bar.Children.Add(new Border { Height = 43, Padding = new Thickness(20, 0, 6, 0), Child = row });
        return bar;
    }

    /// The name of a screen with a number after it in quiet text: "Decks 6".
    public static FrameworkElement Title(string text, int? count = null)
    {
        var title = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        title.Children.Add(Text(text, "TextBody", "Ink", FontWeights.Medium));
        if (count is { } number)
        {
            var quiet = Text(number.ToString(System.Globalization.CultureInfo.CurrentCulture), "TextBody", "QuietText", FontWeights.Normal);
            quiet.Margin = new Thickness(8, 0, 0, 0);
            title.Children.Add(quiet);
        }

        return title;
    }

    /// An action of the bar: an icon of 16 in a square of 38, muted, with the Raised ground and Ink
    /// under the mouse. The tip says what it does.
    public static Button Action(string icon, string tip, Action click)
    {
        var ink = new SolidColorBrush(Tokens.Colour("MutedColor"));
        var ground = new Border { Background = Tokens.Brush("Raised"), Opacity = 0 };
        var face = new Grid { Width = 38, Height = 38, Background = Brushes.Transparent };
        face.Children.Add(ground);
        face.Children.Add(Glyph.Draw(icon, GlyphSize.Medium, ink));

        var button = new Button { Content = face, Cursor = Cursors.Hand, Template = Bare(), FocusVisualStyle = FocusRing(), ToolTip = tip };
        button.MouseEnter += (_, _) => Hover(ground, ink, true);
        button.MouseLeave += (_, _) => Hover(ground, ink, false);
        button.Click += (_, _) => click();
        Motion.SetPress(button, true);
        return button;
    }

    private static void Hover(UIElement ground, SolidColorBrush ink, bool on)
    {
        ground.BeginAnimation(UIElement.OpacityProperty, Motion.To(on ? 1 : 0, Motion.Or0(Motion.Hover), Motion.Standard));
        ink.BeginAnimation(SolidColorBrush.ColorProperty, Motion.To(Tokens.Colour(on ? "InkColor" : "MutedColor"), Motion.Or0(Motion.Hover)));
    }
}
