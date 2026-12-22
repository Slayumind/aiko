using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Aiko.App;

namespace Aiko.Checks;

/// Draws a piece of Aiko into a file. Every surface floats above the desktop, so nothing here is
/// ever seen in a window of its own: this is how it gets looked at after a change.
static class Snapshot
{
    public static void Write(FrameworkElement content, string path, double scale = 2)
    {
        scale = ScaleAsked() ?? scale;

        // The panel background goes under it, otherwise the shadow would hang over nothing.
        var ground = new Border { Background = Tokens.Brush("Background"), Child = PointerDoor.Wanted ? new System.Windows.Documents.AdornerDecorator { Child = content } : content };

        // The parts that draw on whole pixels ask the screen for its scale. Here the picture is the
        // screen, so it gets the scale of the picture, and a line of one pixel stays one pixel.
        VisualTreeHelper.SetRootDpi(ground, new DpiScale(scale, scale));
        DrawAgain(ground);
        ground.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        ground.Arrange(new Rect(ground.DesiredSize));
        ground.UpdateLayout();
        // Parts of the new look draw again once their final place on the pixels is known.
        ground.UpdateLayout();
        if (PointerDoor.Wanted)
        {
            PointerDoor.Open(ground);
            ground.UpdateLayout();
        }

        // Twice the size by default, so the small numbers stay readable on the picture.
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(ground.DesiredSize.Width * scale),
            (int)Math.Ceiling(ground.DesiredSize.Height * scale),
            96 * scale,
            96 * scale,
            PixelFormats.Pbgra32);
        bitmap.Render(ground);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    /// A screen may have drawn its parts before it came here, with the scale of this computer.
    private static void DrawAgain(DependencyObject root)
    {
        foreach (var element in Tree.Walk(root).OfType<UIElement>())
        {
            element.InvalidateMeasure();
            element.InvalidateVisual();
        }
    }

    /// AIKO_TRY_SCALE=1.25 draws any snapshot as a screen at 125% would show it, for a look at how
    /// thin lines fall on the pixels at 100, 125 and 150%.
    private static double? ScaleAsked() =>
        double.TryParse(Environment.GetEnvironmentVariable("AIKO_TRY_SCALE"), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var scale) && scale > 0 ? scale : null;
}
