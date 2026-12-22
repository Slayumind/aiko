using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using Aiko.Core.Series;

namespace Aiko.App;

/// The state sign left of a name (D-552, D-571): in a row it stands in quiet brackets, «[~]», in the
/// column of marks, its character in the colour of its tone; in a count on the island and the tabs
/// it stands alone. The word of the state is in its tip.
///
/// The characters of the font are not of one size: «*» and «~» are small, «-» is a dot. So
/// «* ~ / -» are drawn as lines with the stem of the type, all as high as «?» and standing on the
/// line of the text (D-562). «?», «!», «#», «x» and the space stay text.
///
///     row.Children.Add(SignMark.Create(StateSign.AsksYou));             // "[?]" in Caution
///     row.Children.Add(SignMark.Create(StateSigns.OfWork(card.Done, card.Blocked)));
///     var (count, number) = SignMark.Counted(StateSign.Stopped);        // "/ 2" on the island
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

    /// The sign of a row: in brackets, centred in the column of marks.
    public static TextBlock Create(StateSign sign, string size = "TextSmall")
    {
        var text = Bare(sign, size);
        text.Inlines.InsertBefore(text.Inlines.FirstInline, Bracket("[", size));
        text.Inlines.Add(Bracket("]", size));
        text.Width = ColumnWidth;
        text.TextAlignment = TextAlignment.Center;
        return text;
    }

    /// The sign before the title of a card or a release, «[x]» when it is done or shipped: the
    /// same sign as in its row, in the size of the title and as wide as itself. It starts hidden;
    /// the page shows it once it knows the state, so a new card or release never shows «[x]».
    public static TextBlock Title(StateSign sign)
    {
        var text = Create(sign, "TextTitle");
        text.Width = double.NaN;
        text.Visibility = Visibility.Collapsed;
        return text;
    }

    /// The sign alone, as wide as itself, for a count.
    public static TextBlock Bare(StateSign sign, string size = "TextSmall")
    {
        var characters = StateSigns.Text(sign);
        var text = Widgets.Text("", size, Tone(StateSigns.Tone(sign)), FontWeights.Normal);
        text.ToolTip = StateSigns.Word(sign);
        text.Inlines.Add(Drawn(characters)
            ? new InlineUIContainer(Lines(characters, text)) { BaselineAlignment = BaselineAlignment.Baseline }
            : new Run(characters));
        return text;
    }

    /// The sign alone on a filled square, such as a colour that is chosen: in the tone of the ground
    /// under it, its drawing in the middle. A text would stand by its line and not by its letter.
    public static Path On(StateSign sign, string tone, string size = "TextBody")
    {
        var letter = new FormattedText(
            StateSigns.Text(sign), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(Tokens.Mono, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal), Tokens.Get<double>(size), Brushes.Black, 1)
            .BuildGeometry(default);
        var drawn = letter.Bounds;
        letter.Transform = new TranslateTransform(-drawn.X, -drawn.Y);
        return new Path
        {
            Data = letter,
            Fill = Tokens.Brush(tone),
            Width = drawn.Width,
            Height = drawn.Height,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        };
    }

    /// A sign with a number after it, for counts of sessions on the island and on the tabs. The sign
    /// stands in a square of the small icon size, so a number keeps its place for every sign.
    public static (StackPanel Row, TextBlock Number) Counted(StateSign sign)
    {
        var mark = Bare(sign);
        mark.HorizontalAlignment = HorizontalAlignment.Center;
        mark.VerticalAlignment = VerticalAlignment.Center;
        var number = new TextBlock
        {
            FontFamily = Tokens.Mono,
            FontSize = Tokens.Get<double>("TextTiny"),
            Foreground = Tokens.Brush("Ink"),
            MinWidth = 7,
            Margin = new Thickness(4, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var square = (double)GlyphSize.Small;
        row.Children.Add(new Grid { Width = square, Height = square, Children = { mark } });
        row.Children.Add(number);
        return (row, number);
    }

    /// The sign and the word of its state after it, as the card of limits says what an environment
    /// does: «* работает».
    public static FrameworkElement WithWord(StateSign sign, string word)
    {
        var mark = Bare(sign);
        mark.VerticalAlignment = VerticalAlignment.Center;
        var tone = Tone(StateSigns.Tone(sign));
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                mark,
                new TextBlock
                {
                    Text = word,
                    Margin = new Thickness(5, 0, 0, 0),
                    FontFamily = Tokens.Mono,
                    FontSize = Tokens.Get<double>("TextSmall"),
                    Foreground = Tokens.Brush(tone),
                    VerticalAlignment = VerticalAlignment.Center,
                },
            },
        };
    }

    /// The token of a tone of the signs.
    public static string Tone(SignTone tone) => tone switch
    {
        SignTone.Caution => "Caution",
        SignTone.Positive => "Positive",
        SignTone.Critical => "Destructive",
        _ => "QuietText",
    };

    /// The brackets keep the quiet colour whatever the sign and the hover: only the sign speaks.
    private static Run Bracket(string text, string size) => new(text) { Foreground = Tokens.Brush("QuietText"), FontSize = Tokens.Get<double>(size) };

    private static bool Drawn(string characters) => characters is "*" or "~" or "/" or "-";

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

    /// inset: half a stem, so the round ends of «/» stay inside the height.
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
                case "/":
                    Segment(w * 0.2, h - inset, w * 0.8, inset);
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
