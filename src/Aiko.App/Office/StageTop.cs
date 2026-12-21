using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Aiko.App;

/// The top of a stage (Keyline, the mockup .top.wraps): the head, its quiet words and the choices,
/// on one line while they fit. A part that does not fit goes to a new line, and the words take what
/// is left of their line, so the choices stand at the right edge. Parts stand Space14 apart, lines
/// Space4, and the parts of a line stand on one baseline: the last line of the head and of the
/// words (.kx-headline, align-items: last baseline).
///
///     var top = new StageTop { Grow = words };
///     top.Children.Add(head); top.Children.Add(words); top.Children.Add(choice);
sealed class StageTop : Panel
{
    private static double Across => Tokens.Get<double>("Space14");

    private static double Down => Tokens.Get<double>("Space4");

    /// The part that takes the rest of its line.
    public FrameworkElement? Grow { get; init; }

    private readonly List<List<(UIElement Part, double Width)>> _lines = [];

    protected override Size MeasureOverride(Size available)
    {
        var width = double.IsInfinity(available.Width) ? double.MaxValue : available.Width;
        _lines.Clear();
        var line = new List<(UIElement, double)>();
        var used = 0.0;
        foreach (UIElement part in InternalChildren)
        {
            part.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var wide = Math.Min(part.DesiredSize.Width, width);
            var at = line.Count == 0 ? 0 : used + Across;
            if (line.Count > 0 && at + wide > width)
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
            var taken = parts.Sum(p => p.Width) + (Across * (parts.Count - 1));
            for (var at = 0; at < parts.Count; at++)
            {
                if (ReferenceEquals(parts[at].Part, Grow) && !double.IsInfinity(available.Width))
                {
                    parts[at] = (parts[at].Part, parts[at].Width + Math.Max(0, width - taken));
                }

                parts[at].Part.Measure(new Size(parts[at].Width, double.PositiveInfinity));
            }

            height += (height > 0 ? Down : 0) + Tall(parts);
            widest = Math.Max(widest, parts.Sum(p => p.Width) + (Across * (parts.Count - 1)));
        }

        return new Size(Math.Min(widest, width), height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var top = 0.0;
        foreach (var parts in _lines)
        {
            var baseline = parts.Max(p => p.Part.DesiredSize.Height - Below(p.Part));
            var x = 0.0;
            foreach (var (part, width) in parts)
            {
                part.Arrange(new Rect(x, top + baseline - (part.DesiredSize.Height - Below(part)), width, part.DesiredSize.Height));
                x += width + Across;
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
        Panel { Children.Count: > 0 } panel when panel.Children[0] is TextBlock first => Below(first),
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
