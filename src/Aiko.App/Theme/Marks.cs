using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Aiko.App;

/// The marks of the states of a session, drawn the same in the list, the island and the notices.
static class Marks
{
    /// The sign of "waits for you": two thin bars, so they read as a quiet mark and not as a pause
    /// button (D-299). Their line is the line of the window (D-506).
    public static FrameworkElement Pause() => Line("M0.5,0.5 L0.5,9.5 M4.5,0.5 L4.5,9.5", "Caution");

    /// The sound of a question of the agent: a speaker with two waves, in the thin lines of the
    /// other marks. The icon set has no speaker (D-396).
    public static FrameworkElement Sound() =>
        Line("M0.5,3.5 L2.5,3.5 L5,1 L5,9 L2.5,6.5 L0.5,6.5 Z M7,3.3 Q8.1,5 7,6.7 M8.6,1.8 Q10.6,5 8.6,8.2", "Ink");

    /// The sign of "works": a small ring, 8 across from line to line. The ring of the icon set is
    /// a third of its square, so at the smallest size of an icon its line would be 1.5 px.
    public static FrameworkElement Circle(string tone) => Line("M4,0 A4,4 0 1 1 4,8 A4,4 0 1 1 4,0 Z", tone);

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
