using System.Windows.Controls;
using Aiko.Core.Office;

namespace Aiko.App.Tests;

/// The list of decks beside a chart names its colours, so the rest has the grey of its bar there; in
/// every other list it stays Muted.
public sealed class LegendIconTests
{
    [Fact]
    public void The_rest_has_the_colour_of_its_bar_in_a_legend_only() => Window.Run(() =>
    {
        var look = new PlanLook([]);
        Assert.Equal(Tone(look.BarBrush("")), Tone(((GlyphMark)look.LegendIcon("")).Brush));
        Assert.Equal(Tone(Tokens.Brush("Muted")), Tone(((GlyphMark)look.DeckIcon("")).Brush));
    });

    private static System.Windows.Media.Color Tone(System.Windows.Media.Brush? brush) => ((System.Windows.Media.SolidColorBrush)brush!).Color;
}
