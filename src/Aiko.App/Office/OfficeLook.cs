using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App;

/// What every Office screen draws the same way: the colour and the icon of a deck, the chip
/// (D-476, D-494), a number of cards in words, and dates in the language of the window.
static class OfficeLook
{
    /// The brush of one of the thirteen deck colours (D-476). An unknown name is muted.
    public static Brush DeckBrush(string? color) => Tokens.Brush(color?.ToLowerInvariant() switch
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

    /// The icon of a deck in its colour. A key that is not in the set falls back to the plain one.
    public static Path DeckIcon(OfficeDeck? deck, GlyphSize size) =>
        Glyph.Draw(deck is not null && IconSet.Paths.ContainsKey(deck.Icon) ? deck.Icon : "modules", size, DeckBrush(deck?.Color));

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

    /// "48 карточек", "1 card".
    public static string Cards(int count) => string.Format(Form(count) switch
    {
        CountForm.One => Strings.OfficeCardsOne,
        CountForm.Few => Strings.OfficeCardsFew,
        _ => Strings.OfficeCardsMany,
    }, count);

    /// Month names and dates follow the language of the window, not of Windows: "ноябрь 2026".
    public static CultureInfo Culture => Strings.Language == StringLanguage.Russian ? Russian : English;

    /// The Russian forms count by the last digits (21 карточка); English has "one" only for 1.
    private static CountForm Form(int count) =>
        Strings.Language == StringLanguage.Russian ? CountForms.Of(count) : count == 1 ? CountForm.One : CountForm.Many;

    private static readonly CultureInfo Russian = new("ru-RU");

    private static readonly CultureInfo English = new("en-US");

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
