using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Aiko.App;

/// A part of a screen that is drawn again changes softly: the old picture lies over the new one for
/// a moment and fades over Motion.Screen, the time of every change of the screen (D-609). A selection brightens its row and fades the
/// rest this way instead of jumping (D-566). The ghost takes no clicks.
///
///     var fade = new Crossfade(grid, column: 0);
///     fade.Keep(area);           // before the content of area changes
///     area.Content = drawn;
sealed class Crossfade
{
    private readonly Image _ghost = new()
    {
        IsHitTestVisible = false,
        Stretch = Stretch.Fill,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
        Visibility = Visibility.Collapsed,
    };

    public Crossfade(Panel host, int column = 0)
    {
        Grid.SetColumn(_ghost, column);
        host.Children.Add(_ghost);
    }

    /// Takes the picture of the area as it is now and lets it fade over what comes next. Nothing
    /// happens while the area is not on the screen yet, or when motion is off.
    public void Keep(FrameworkElement area)
    {
        if (!Motion.IsOn || !area.IsLoaded || area.ActualWidth < 1 || area.ActualHeight < 1)
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(area);
        var size = new Size(area.ActualWidth, area.ActualHeight);
        var picture = new RenderTargetBitmap(
            (int)Math.Ceiling(size.Width * dpi.DpiScaleX),
            (int)Math.Ceiling(size.Height * dpi.DpiScaleY),
            dpi.PixelsPerInchX,
            dpi.PixelsPerInchY,
            PixelFormats.Pbgra32);

        // Through a brush, so the picture starts at the corner of the area and not at its place in
        // the window. The brush takes exactly the box of the area, one to one: left to itself it
        // stretches what is drawn inside over the whole picture, and a short text in a wide panel
        // came out stretched across it for the moment of the fade.
        var brush = new VisualBrush(area)
        {
            Stretch = Stretch.None,
            AlignmentX = AlignmentX.Left,
            AlignmentY = AlignmentY.Top,
            ViewboxUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(size),
            ViewportUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(size),
        };
        var drawn = new DrawingVisual();
        using (var context = drawn.RenderOpen())
        {
            context.DrawRectangle(brush, null, new Rect(size));
        }

        picture.Render(drawn);
        picture.Freeze();

        _ghost.Source = picture;
        _ghost.Width = size.Width;
        _ghost.Height = size.Height;
        _ghost.Visibility = Visibility.Visible;
        var fade = new DoubleAnimation(1, 0, Motion.Screen) { EasingFunction = Motion.Standard };
        fade.Completed += (_, _) =>
        {
            // A newer picture may have started its own fade meanwhile.
            if (ReferenceEquals(_ghost.Source, picture))
            {
                _ghost.Visibility = Visibility.Collapsed;
                _ghost.Source = null;
            }
        };
        _ghost.BeginAnimation(UIElement.OpacityProperty, fade);
    }
}
