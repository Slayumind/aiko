using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Aiko.App;

/// Hand-drawn marks in the thin line of the window: the sound of a question, the window cross and
/// more. The states of a session are signs of the one table (SignMark, D-571).
static class Marks
{
    /// The sound of a question of the agent: a speaker with two waves, in the thin lines of the
    /// other marks. The icon set has no speaker (D-396).
    public static FrameworkElement Sound() =>
        Line("M0.5,3.5 L2.5,3.5 L5,1 L5,9 L2.5,6.5 L0.5,6.5 Z M7,3.3 Q8.1,5 7,6.7 M8.6,1.8 Q10.6,5 8.6,8.2", "Ink");

    /// The cross that closes a window: the main window and the window of a card or a release draw
    /// the same one, a hand mark of 10 in the thin line of the window.
    public static PixelMark WindowClose() => Line("M0,0 L10,10 M10,0 L0,10");

    /// A mark of thin lines in a colour of the palette, one pixel wide at every zoom (D-506).
    public static PixelMark Line(string data, string tone = "Muted") => new()
    {
        Data = Geometry.Parse(data),
        Stroke = Tokens.Brush(tone),
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// A mark in the square of the notice marks. It is drawn larger there, and its line stays
    /// one pixel.
    public static FrameworkElement Fit(FrameworkElement mark)
    {
        mark.HorizontalAlignment = HorizontalAlignment.Center;
        mark.VerticalAlignment = VerticalAlignment.Center;
        mark.LayoutTransform = new ScaleTransform(1.25, 1.25);
        return new Grid { Width = 18, Height = 18, VerticalAlignment = VerticalAlignment.Center, Children = { mark } };
    }
}
