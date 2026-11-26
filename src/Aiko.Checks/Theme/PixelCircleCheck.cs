using System.Windows;
using System.Windows.Media;
using Aiko.App;

namespace Aiko.Checks;

/// --try-pixel-circle: the circle of the "working" sign must stay round on the pixels. Its two arcs
/// end on the centres of pixels, so at a window zoom of 115% the ends can stand 9 or 10 pixels apart
/// while the radius was still 4. A chord shorter than the diameter made the shape wider than tall,
/// and only in the row whose place fell on such a fraction (AIKO-583).
static class PixelCircleCheck
{
    private static readonly double[] Scales = [1.0, 1.15, 1.25, 1.3, 1.5, 1.75, 2.0];

    public static int Run()
    {
        var circle = Geometry.Parse("M4,0 A4,4 0 1 1 4,8 A4,4 0 1 1 4,0 Z");
        var worst = 0.0;
        var worstAt = "";
        foreach (var scale in Scales)
        {
            for (var step = 0; step < 20; step++)
            {
                var origin = step / 20.0;
                var grid = new PixelGrid(origin, origin, scale, scale);
                var bounds = PixelMark.OnPixels(circle, grid).Bounds;

                // In pixels: a round mark is as wide as it is tall, give or take the one pixel the
                // ends may move by.
                var gap = Math.Abs(bounds.Width - bounds.Height) * scale;
                if (gap > worst)
                {
                    worst = gap;
                    worstAt = $"scale {scale}, origin {origin}: {bounds.Width * scale:0.00} x {bounds.Height * scale:0.00} px";
                }
            }
        }

        var round = worst <= 1.0;
        Log.Write($"--try-pixel-circle: round={round}, worst gap {worst:0.00} px at {worstAt}");
        return round ? 0 : 1;
    }
}
