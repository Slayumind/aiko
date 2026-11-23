using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Aiko.Core.Office;

namespace Aiko.App;

/// The parts of the look that several Office screens share: the colour and the icon of a deck, and
/// the chip (D-476, D-494).
static class OfficeLook
{
    /// The brush of a deck colour (D-476). A name the window does not know is drawn muted.
    public static Brush DeckBrush(string color) => Tokens.Brush(color switch
    {
        "coral" => "DeckCoral",
        "olive" => "DeckOlive",
        "lime" => "DeckLime",
        "teal" => "DeckTeal",
        "cyan" => "DeckCyan",
        "sky" => "DeckSky",
        "steel" => "DeckSteel",
        "indigo" => "DeckIndigo",
        "orchid" => "DeckOrchid",
        "lavender" => "DeckLavender",
        "rose" => "DeckRose",
        "foreground" => "Ink",
        _ => "Muted",
    });

    /// The icon of a deck in its colour. A key that is not in the set is drawn as modules.
    public static FrameworkElement DeckIcon(OfficeDeck deck, GlyphSize size) =>
        Glyph.Draw(IconSet.Paths.ContainsKey(deck.Icon) ? deck.Icon : "modules", size, DeckBrush(deck.Color));

    /// The one chip of the window (D-494): Raised ground, Ink text 11, 18 high, 6 inside, no line.
    public static FrameworkElement Chip(string text) => new Border
    {
        Background = Tokens.Brush("Raised"),
        Height = 18,
        Padding = new Thickness(6, 0, 6, 0),
        VerticalAlignment = VerticalAlignment.Center,
        Child = Widgets.Mono(text, "Ink"),
    };

    /// One line of text that may be cut with an ellipsis, with a chip 8 to the right of it. The chip
    /// stays whole and right after the text, also when the text is cut (D-494).
    public static FrameworkElement WithChip(TextBlock text, string? chip)
    {
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        text.TextWrapping = TextWrapping.NoWrap;
        if (chip is null)
        {
            return text;
        }

        var row = new ChipRow();
        row.Children.Add(text);
        row.Children.Add(Chip(chip));
        return row;
    }

    /// Lays out a text and its chip: the chip takes its width first, the text gets the rest.
    private sealed class ChipRow : Panel
    {
        private const double Gap = 8;

        protected override Size MeasureOverride(Size availableSize)
        {
            var chip = Children[1];
            chip.Measure(availableSize);
            var room = Math.Max(0, availableSize.Width - chip.DesiredSize.Width - Gap);
            Children[0].Measure(new Size(room, availableSize.Height));
            return new Size(
                Children[0].DesiredSize.Width + Gap + chip.DesiredSize.Width,
                Math.Max(Children[0].DesiredSize.Height, chip.DesiredSize.Height));
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var text = Children[0];
            var chip = Children[1];
            var textWidth = Math.Min(text.DesiredSize.Width, Math.Max(0, finalSize.Width - chip.DesiredSize.Width - Gap));
            text.Arrange(new Rect(0, (finalSize.Height - text.DesiredSize.Height) / 2, textWidth, text.DesiredSize.Height));
            chip.Arrange(new Rect(textWidth + Gap, (finalSize.Height - chip.DesiredSize.Height) / 2, chip.DesiredSize.Width, chip.DesiredSize.Height));
            return finalSize;
        }
    }
}
