using System.Windows;
using System.Windows.Controls;
using Aiko.Core.Series;

namespace Aiko.App;

/// The state sign left of a name (D-552): its characters in the colour of its tone, centred in the
/// column of marks, with the word of the state in its tip. One and two characters stand alike.
///
///     row.Children.Add(SignMark.Create(StateSign.Permission));          // "||" in Caution, tip "waits for permission"
///     row.Children.Add(SignMark.Create(StateSigns.Of(card.Done, card.Blocked)));
static class SignMark
{
    /// The column of marks: as wide as three characters of the small mono type, «[x]».
    public const double ColumnWidth = 22;

    public static TextBlock Create(StateSign sign, string size = "TextSmall")
    {
        var text = Widgets.Text(StateSigns.Text(sign), size, Tone(StateSigns.Tone(sign)), FontWeights.Normal);
        text.Width = ColumnWidth;
        text.TextAlignment = TextAlignment.Center;
        text.ToolTip = StateSigns.Word(sign);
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
}
