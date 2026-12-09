using Aiko.Core.Terminal;

namespace Aiko.App;

/// The token of a limit in percent (D-597), the same on the chip of an environment and over its
/// decks in the column of the Office.
static class PercentTones
{
    public static string Token(PercentTone tone) => tone switch
    {
        PercentTone.Strong => "LimitStrong",
        PercentTone.Soft => "LimitSoft",
        _ => "Ink",
    };
}
