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

    /// The prompt of a command line, «>_»: the icon set has none in the thin line.
    public static PixelMark Prompt() => Line("M0,1 L4,5 L0,9 M6,9 L11,9");

    /// The line of the window bar that folds it into the taskbar.
    public static PixelMark Minimize() => Line("M0,5 L10,5");

    /// The square of the window bar; ShowMaximized changes it with Maximize.
    public static PixelMark Square() => new() { Data = Maximize(false), Stroke = Tokens.Brush("Muted"), VerticalAlignment = VerticalAlignment.Center };

    /// The square of the window bar, or two squares while the window fills the screen.
    public static Geometry Maximize(bool maximized) =>
        Geometry.Parse(maximized ? "M0,2.5 L7.5,2.5 L7.5,10 L0,10 Z M2.5,2.5 L2.5,0 L10,0 L10,7.5 L7.5,7.5" : "M0,0 L10,0 L10,10 L0,10 Z");

    /// The chevron of a list that opens below: a drop-down, a folded row of the checklist.
    public static PixelMark Chevron() => Line("M0,0 L4,4 L8,0");

    /// A microphone of 15 (D-315) in the line of every mark (D-506). The microphone of the icon
    /// set is drawn on a grid of 960 with thicker lines, so Glyph cannot bring its line to 1 px.
    public static PixelMark Microphone() =>
        Line("M7.5,1 A2.5,2.5 0 0 1 10,3.5 V6.5 A2.5,2.5 0 0 1 5,6.5 V3.5 A2.5,2.5 0 0 1 7.5,1 Z M3,7 A4.5,4.5 0 0 0 12,7 M7.5,11.5 V14 M5.5,14 H9.5");

    /// A mark of thin lines in a colour of the palette, one pixel wide at every zoom (D-506). Only
    /// the marks above draw with it; everything the icon set has is drawn by Glyph.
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
