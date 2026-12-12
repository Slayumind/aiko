using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Aiko.App;

/// The light of one deck (D-595), one rule on every screen: what is not lit goes under a veil of
/// the ground, and only the opacity of the veil's brush is animated, over Motion.Hover. Nothing
/// under the veil is drawn again on the frames of the fade: with the software renderer a fading
/// layer of text or of divisions cost a frame of 60 Hz and more.
///
///     var veil = Spotlight.Veil();
///     drawingContext.DrawRectangle(veil, null, box);   // or new VeiledGroup(rows)
///     Spotlight.Fade(veil, veiled: true, animate: true);
static class Spotlight
{
    /// What the others keep of themselves in the light of one deck.
    public static readonly double Shaded = Tokens.Get<double>("ShadeShare");

    /// A veil of the ground, clear until a light comes.
    public static SolidColorBrush Veil() => new(Tokens.Colour("BackgroundColor")) { Opacity = 0 };

    /// The veil over what is not chosen while something else is (D-609): the same ground at the
    /// same strength as the light of a deck, already down. The screen fades as a whole into its new
    /// picture (Crossfade), so this veil never fades itself.
    public static SolidColorBrush ShadeBrush { get; } = Frozen(new SolidColorBrush(Tokens.Colour("BackgroundColor")) { Opacity = 1 - Shaded });

    /// Lays the veil over a row of a grid, across all its columns and rows.
    public static void Shade(Grid row)
    {
        var veil = new Rectangle { Fill = ShadeBrush, IsHitTestVisible = false };
        Grid.SetColumnSpan(veil, Math.Max(1, row.ColumnDefinitions.Count));
        Grid.SetRowSpan(veil, Math.Max(1, row.RowDefinitions.Count));
        row.Children.Add(veil);
    }

    private static SolidColorBrush Frozen(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }

    /// The veil comes over what is not lit, or goes.
    public static void Fade(SolidColorBrush veil, bool veiled, bool animate)
    {
        var to = veiled ? 1 - Shaded : 0;
        if (animate && Motion.IsOn)
        {
            veil.BeginAnimation(Brush.OpacityProperty, Motion.To(to, Motion.Hover, Motion.Standard));
            return;
        }

        veil.BeginAnimation(Brush.OpacityProperty, null);
        veil.Opacity = to;
    }
}

/// The rows of one deck in a column, with the veil of the light over them (Spotlight). A drag in
/// the column takes the rows one by one (ColumnDrag).
sealed class VeiledGroup : Grid
{
    public VeiledGroup()
    {
        Children.Add(Rows);
        Children.Add(new Rectangle { Fill = Veil, IsHitTestVisible = false });
    }

    public StackPanel Rows { get; } = new();

    public SolidColorBrush Veil { get; } = Spotlight.Veil();
}
