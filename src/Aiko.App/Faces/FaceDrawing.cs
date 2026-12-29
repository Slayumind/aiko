using System.Windows;
using System.Windows.Media;
using Aiko.Core;

namespace Aiko.App;

/// Turns the shapes of Aiko.Core.FaceArt into a WPF drawing. Vector all the way, so one face serves
/// a 16 px tray icon and a 44 px picture in a window.
static class FaceDrawing
{
    public static DrawingImage For(AikoFace face, FaceGround ground, double pixels) =>
        Image(FaceArt.Draw(face, ground, pixels));

    public static DrawingImage For(AikoMood mood, FaceGround ground, double pixels) =>
        Image(FaceArt.Draw(mood, ground, pixels));

    private static DrawingImage Image(FacePicture picture)
    {
        var view = new Rect(picture.Frame.Left, picture.Frame.Top, picture.Frame.Size, picture.Frame.Size);
        var root = new DrawingGroup { ClipGeometry = new RectangleGeometry(view) };

        // An empty square as big as the view box: without it the image shrinks to what is drawn,
        // and every face would sit at a different size and place.
        root.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(view)));

        foreach (var shape in picture.Shapes)
        {
            root.Children.Add(Drawing(shape));
        }

        var image = new DrawingImage(root);
        image.Freeze();
        return image;
    }

    private static GeometryDrawing Drawing(FaceShape shape)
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

        return new GeometryDrawing(fill, pen, geometry);
    }

    private static SolidColorBrush Brush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
