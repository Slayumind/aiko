using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using Aiko.Core.Series;

namespace Aiko.App;

/// The state sign left of a name (D-552): its characters in the colour of its tone, centred in the
/// column of marks, with the word of the state in its tip. One and two characters stand alike.
///
/// The characters of the font are not of one size: «*» and «~» are small, «-» is a dot, «||» runs
/// below the line. So «* ~ || x -» are drawn as lines with the stem of the type, all as high as
/// «?» and standing on the line of the text (D-562). «?», «!», «#» and the checkboxes stay text.
///
///     row.Children.Add(SignMark.Create(StateSign.Permission));          // "||" in Caution, tip "waits for permission"
///     row.Children.Add(SignMark.Create(StateSigns.Of(card.Done, card.Blocked)));
static class SignMark
{
    /// The column of marks: as wide as three characters of the small mono type, «[x]».
    public const double ColumnWidth = 22;

    /// The height of a capital of Geist Mono, from its base line, as a share of the size of the type.
    private const double CapShare = 0.72;

    /// The stem of Geist Mono Regular as a share of the size of the type.
    private const double StemShare = 0.083;

    /// A drawn sign is this much as wide as it is high.
    private const double WidthShare = 0.66;

    public static TextBlock Create(StateSign sign, string size = "TextSmall")
    {
        var characters = StateSigns.Text(sign);
        var text = Widgets.Text(Drawn(characters) ? "" : characters, size, Tone(StateSigns.Tone(sign)), FontWeights.Normal);
        text.Width = ColumnWidth;
        text.TextAlignment = TextAlignment.Center;
        text.ToolTip = StateSigns.Word(sign);
        if (Drawn(characters))
        {
            text.Inlines.Add(new InlineUIContainer(Lines(characters, text)) { BaselineAlignment = BaselineAlignment.Baseline });
        }

        return text;
    }

    /// The token of a tone of the signs.
    public static string Tone(SignTone tone) => tone switch
    {
        SignTone.Muted => "Muted",
        SignTone.Caution => "Caution",
        SignTone.Positive => "Positive",
        _ => "QuietText",
    };

    private static bool Drawn(string characters) => characters is "*" or "~" or "||" or "x" or "-";

    /// The sign as lines in a box as high as a capital, its bottom on the base line. The lines take
    /// the colour of the text, so a hover that changes it changes them too.
    private static FrameworkElement Lines(string characters, TextBlock text)
    {
        var height = Math.Round(text.FontSize * CapShare);
        var width = Math.Round(height * WidthShare);
        var stem = text.FontSize * StemShare;
        var path = new Path
        {
            Data = Outline(characters, width, height, stem / 2),
            StrokeThickness = stem,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Width = width + stem,
            Height = height,
        };
        path.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new Binding(nameof(TextBlock.Foreground)) { Source = text });

        // The lines reach half a stem past the box, so the box grows by it on each side.
        path.RenderTransform = new TranslateTransform(stem / 2, 0);
        return path;
    }

    /// inset: half a stem, so the round ends of the bars of «||» stay inside the height.
    private static Geometry Outline(string characters, double w, double h, double inset)
    {
        var mid = h / 2;
        var geometry = new StreamGeometry();
        using (var draw = geometry.Open())
        {
            void Segment(double x1, double y1, double x2, double y2)
            {
                draw.BeginFigure(new Point(x1, y1), false, false);
                draw.LineTo(new Point(x2, y2), true, true);
            }

            switch (characters)
            {
                case "*":
                    var r = h * 0.40;
                    foreach (var angle in new[] { 90.0, 30.0, 150.0 })
                    {
                        var dx = r * Math.Cos(angle * Math.PI / 180);
                        var dy = r * Math.Sin(angle * Math.PI / 180);
                        Segment((w / 2) - dx, mid - dy, (w / 2) + dx, mid + dy);
                    }

                    break;
                case "~":
                    // One wave: up on the left, down on the right.
                    var lift = h * 0.13;
                    draw.BeginFigure(new Point(0, mid), false, false);
                    draw.BezierTo(new Point(w * 0.18, mid - (lift * 2)), new Point(w * 0.32, mid - (lift * 2)), new Point(w / 2, mid), true, true);
                    draw.BezierTo(new Point(w * 0.68, mid + (lift * 2)), new Point(w * 0.82, mid + (lift * 2)), new Point(w, mid), true, true);
                    break;
                case "||":
                    Segment(w * 0.25, inset, w * 0.25, h - inset);
                    Segment(w * 0.75, inset, w * 0.75, h - inset);
                    break;
                case "x":
                    Segment(0, mid - (h * 0.36), w, mid + (h * 0.36));
                    Segment(w, mid - (h * 0.36), 0, mid + (h * 0.36));
                    break;
                default:
                    Segment(0, mid, w, mid);
                    break;
            }
        }

        geometry.Freeze();
        return geometry;
    }
}
