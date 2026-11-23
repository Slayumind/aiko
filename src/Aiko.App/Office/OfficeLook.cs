using System.Globalization;
using System.Windows.Media;
using System.Windows.Shapes;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App;

/// What every Office screen draws the same way: the colour and the icon of a deck, a number of
/// cards in words, and dates in the language of the window.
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

    /// "48 карточек", "1 card".
    public static string Cards(int count) => string.Format(CountForms.Of(count) switch
    {
        CountForm.One => Strings.OfficeCardsOne,
        CountForm.Few => Strings.OfficeCardsFew,
        _ => Strings.OfficeCardsMany,
    }, count);

    /// Month names and dates follow the language of the window, not of Windows: "ноябрь 2026".
    public static CultureInfo Culture => Strings.Language == StringLanguage.Russian ? Russian : English;

    private static readonly CultureInfo Russian = new("ru-RU");

    private static readonly CultureInfo English = new("en-US");
}
