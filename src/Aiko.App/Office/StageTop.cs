using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Aiko.App;

/// The top of a stage (Keyline, the mockup .top.wraps): the head, its quiet words and the choices,
/// on one line while they fit. A part that does not fit goes to a new line, and the words take what
/// is left of their line, so the choices stand at the right edge. Parts stand Space14 apart, lines
/// Space4, and the parts of a line stand on one baseline: the last line of the head and of the
/// words (.kx-headline, align-items: last baseline). A name that a person wrote can be any length:
/// beside a name set as Cut the quiet words leave first, whole or down to Fewer, because a count cut in the middle is
/// another count. Then the name is cut, down to CutFloor, and only then a part goes to a new line.
///
///     var top = new StageTop { Grow = words };
///     top.Children.Add(head); top.Children.Add(words); top.Children.Add(choice);
sealed class StageTop : Panel
{
    private static double Across => Tokens.Get<double>("Space14");

    private static double Down => Tokens.Get<double>("Space4");

    /// The part that takes the rest of its line.
    public FrameworkElement? Grow { get; init; }

    /// The start of the quiet words, such as the count alone: it comes in their place where the whole of
    /// them has no room beside the cut part, and leaves the same way.
    public FrameworkElement? Fewer { get; init; }

    /// The quiet words that have a place now: Grow, Fewer or none.
    private FrameworkElement? _words;

    /// The part that is cut once the quiet words have left, such as the name of a deck.
    public FrameworkElement? Cut { get; init; }

    /// The part that stands twice as far from the one before it, as the second of two choices. At the start
    /// of a line it stands at the edge, as any other part.
    public FrameworkElement? Apart { get; init; }

    /// Words with nothing in them take no gap and so no line: they only push the choices to the right edge.
    private double Before(UIElement part) => IsWords(part) && part.DesiredSize.Width == 0 ? 0 : ReferenceEquals(part, Apart) ? Across * 2 : Across;

    /// The width of a line: its parts and the gaps between them.
    private double Taken(List<(UIElement Part, double Width)> parts) => parts.Sum(p => p.Width) + parts.Skip(1).Sum(p => Before(p.Part));

    /// The least width of the cut part: an icon and the first letters of a name.
    internal const double CutFloor = 96;

    /// Widths that add up to the line exactly may miss it by the fractions of a double.
    private const double Slack = 0.01;

    private readonly List<List<(UIElement Part, double Width)>> _lines = [];

    protected override Size MeasureOverride(Size available)
    {
        var width = double.IsInfinity(available.Width) ? double.MaxValue : available.Width;
        _lines.Clear();
        foreach (UIElement part in InternalChildren)
        {
            part.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        }

        var cut = Give(width);
        var line = new List<(UIElement, double)>();
        var used = 0.0;
        foreach (UIElement part in InternalChildren)
        {
            if (IsWords(part) && !ReferenceEquals(part, _words))
            {
                continue;
            }

            var wide = ReferenceEquals(part, Cut) ? cut : Math.Min(part.DesiredSize.Width, width);

            var at = line.Count == 0 ? 0 : used + Before(part);
            if (line.Count > 0 && at + wide > width + Slack)
            {
                _lines.Add(line);
                line = [];
                at = 0;
            }

            line.Add((part, wide));
            used = at + wide;
        }

        if (line.Count > 0)
        {
            _lines.Add(line);
        }

        // The words take the rest of their line: the parts after them go to its right edge.
        var height = 0.0;
        var widest = 0.0;
        foreach (var parts in _lines)
        {
            var taken = Taken(parts);
            // A name takes the room of a line with no quiet words: no word is cut beside an empty place.
            var own = parts.FindIndex(p => ReferenceEquals(p.Part, Cut));
            if (own >= 0 && !double.IsInfinity(available.Width) && !parts.Exists(p => IsWords(p.Part)))
            {
                parts[own] = (parts[own].Part, parts[own].Width + Math.Max(0, width - taken));
            }

            for (var at = 0; at < parts.Count; at++)
            {
                if (IsWords(parts[at].Part) && !double.IsInfinity(available.Width))
                {
                    parts[at] = (parts[at].Part, parts[at].Width + Math.Max(0, width - taken));
                }

                parts[at].Part.Measure(new Size(parts[at].Width, double.PositiveInfinity));
            }

            height += (height > 0 ? Down : 0) + Tall(parts);
            widest = Math.Max(widest, Taken(parts));
        }

        return new Size(Math.Min(widest, width), height);
    }

    private bool IsWords(UIElement part) => ReferenceEquals(part, Grow) || ReferenceEquals(part, Fewer);

    /// Picks the quiet words and gives the width of the cut part, so that the others keep their place on
    /// the line.
    private double Give(double width)
    {
        _words = Grow;
        if (Cut is null)
        {
            return 0;
        }

        // A whole number up: a name must not lose a letter to the rounding of the layout.
        var natural = Math.Ceiling(Cut.DesiredSize.Width);
        var others = InternalChildren.Cast<UIElement>().Where(part => !ReferenceEquals(part, Cut) && !IsWords(part)).Sum(part => part.DesiredSize.Width + Before(part));
        _words = new[] { Grow, Fewer }.FirstOrDefault(words => words is not null && natural + Across + words.DesiredSize.Width + others <= width + Slack);
        return _words is null ? Math.Min(natural, Math.Max(CutFloor, width - others)) : natural;
    }

    protected override Size ArrangeOverride(Size final)
    {
        // Words with no room get no place: a panel has to put every part somewhere.
        foreach (var part in InternalChildren.Cast<UIElement>().Where(part => IsWords(part) && !ReferenceEquals(part, _words)))
        {
            part.Arrange(new Rect());
        }

        var top = 0.0;
        foreach (var parts in _lines)
        {
            var baseline = parts.Max(p => p.Part.DesiredSize.Height - Below(p.Part));
            var x = 0.0;
            foreach (var (at, (part, width)) in parts.Index())
            {
                x += at > 0 ? Before(part) : 0;
                part.Arrange(new Rect(x, top + baseline - (part.DesiredSize.Height - Below(part)), width, part.DesiredSize.Height));
                x += width;
            }

            top += Tall(parts) + Down;
        }

        return final;
    }

    /// The height of a line whose parts stand on one baseline.
    private static double Tall(List<(UIElement Part, double Width)> parts)
    {
        var baseline = parts.Max(p => p.Part.DesiredSize.Height - Below(p.Part));
        return baseline + parts.Max(p => Below(p.Part));
    }

    /// The room of a part under the baseline of its last line: the head knows its own; a text, or a
    /// choice made of texts, has the room of its type.
    private static double Below(UIElement part) => part switch
    {
        Head head => head.BelowBaseline,
        TextBlock text => Below(text),
        // A word that hears the mouse stands in a holder of its own.
        Border { Child: { } held } => Below(held),
        Panel { Children.Count: > 0 } panel => Below(panel.Children[0]),
        _ => 0,
    };

    private static double Below(TextBlock text)
    {
        // A line of a set height places its baseline at the share of the font: LineHeight times
        // Baseline over LineSpacing, as WPF lays BlockLineHeight.
        if (text.LineStackingStrategy == LineStackingStrategy.BlockLineHeight && !double.IsNaN(text.LineHeight))
        {
            var family = text.FontFamily;
            return text.LineHeight * (1 - (family.Baseline / family.LineSpacing));
        }

        var shape = new FormattedText(
            "x", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch), text.FontSize, Brushes.Black, 1);
        if (!double.IsNaN(text.LineHeight))
        {
            shape.LineHeight = text.LineHeight;
        }

        return shape.Height - shape.Baseline;
    }
}
