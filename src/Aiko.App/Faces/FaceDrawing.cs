using System.Windows;
using System.Windows.Media;
using Aiko.Core;

namespace Aiko.App;

/// Draws the shapes of Aiko.Core.FaceArt with WPF. Vector all the way, so one face serves a 16 px tray
/// icon and a 44 px picture in a window.
static class FaceDrawing
{
    public static DrawingImage For(AikoMood mood, double pixels) => Image(FaceArt.Draw(mood, pixels));

    /// A face on its way to another one (FaceBlend), in this place. The head stays whole; the features
    /// and the signs of the old face go as the new ones come. picture: what to draw for a face, so an icon
    /// can have its own square and its own detail.
    public static void Draw(DrawingContext context, Rect place, FaceBlend blend, Func<AikoFace, FacePicture> picture)
    {
        var next = picture(blend.To);
        Paint(context, place, next.Frame, () =>
        {
            Draw(context, next.Head);
            if (!blend.IsWhole)
            {
                Features(context, picture(blend.From), 1 - blend.Share);
            }

            Features(context, next, blend.Share);
        });
    }

    private static DrawingImage Image(FacePicture picture)
    {
        var place = new Rect(0, 0, picture.Frame.Size, picture.Frame.Size);
        var root = new DrawingGroup();
        using (var context = root.Open())
        {
            // An empty square as big as the frame: without it the image shrinks to what is drawn, and
            // every face would sit at a different size and place.
            context.DrawRectangle(Brushes.Transparent, null, place);
            Paint(context, place, picture.Frame, () =>
            {
                Draw(context, picture.Head);
                Features(context, picture, 1);
            });
        }

        var image = new DrawingImage(root);
        image.Freeze();
        return image;
    }

    /// The square of the drawing put into the place, and nothing outside it.
    private static void Paint(DrawingContext context, Rect place, FaceFrame frame, Action shapes)
    {
        var scale = place.Width / frame.Size;
        context.PushClip(new RectangleGeometry(place));
        context.PushTransform(new MatrixTransform(scale, 0, 0, scale, place.X - (frame.Left * scale), place.Y - (frame.Top * scale)));
        shapes();
        context.Pop();
        context.Pop();
    }

    private static void Features(DrawingContext context, FacePicture picture, double share)
    {
        context.PushOpacity(share);
        foreach (var shape in picture.Features)
        {
            Draw(context, shape);
        }

        context.Pop();
    }

    private static void Draw(DrawingContext context, FaceShape shape)
    {
        // F1 is the non-zero fill rule, the one SVG uses. WPF's own default is even-odd.
        var geometry = Geometry.Parse("F1 " + shape.Data);
        var fill = shape.Fill is null ? null : Brush(shape.Fill);
        var pen = shape.Stroke is null
            ? null
            : new Pen(Brush(shape.Stroke), shape.Width)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round,
            };

        context.DrawGeometry(fill, pen, geometry);
    }

    private static SolidColorBrush Brush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
