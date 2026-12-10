using System.Windows.Media;

namespace Aiko.App;

/// The colours of the terminal, from the palette of slayumind (D-295). The real terminal and the
/// blocks of a command line both draw from here, so a block looks like the terminal.
internal static class TerminalColors
{
    /// The sixteen colours, 0xRRGGBB, each a token: black, red, green, yellow, blue, magenta, cyan
    /// and white, then their bright twins. Bright black is the quiet text, the one grey between
    /// muted and raised that text can be read in.
    public static readonly uint[] Ansi =
    [
        .. new[]
        {
            "Background", "Destructive", "Positive", "Caution", "DeckSky", "DeckOrchid", "DeckCyan", "Muted",
            "QuietText", "DeckCoral", "DeckLime", "Caution", "DeckSky", "DeckLavender", "DeckTeal", "Ink",
        }.Select(name => Hex(Tokens.Colour(name + "Color"))),
    ];

    /// The text of the terminal and the ground of its selection.
    public static uint Text => Hex(Tokens.Colour("InkColor"));

    public static uint Selection => Hex(Tokens.Colour("BarTrackColor"));

    /// The ground of the terminal is the surface of every other panel.
    public static Color Ground => Tokens.Colour("BackgroundColor");

    public static uint Hex(Color colour) => ((uint)colour.R << 16) | ((uint)colour.G << 8) | colour.B;
}
