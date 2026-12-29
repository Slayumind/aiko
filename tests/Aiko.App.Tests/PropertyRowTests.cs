using System.Windows;
using System.Windows.Controls;

namespace Aiko.App.Tests;

/// The rows «key value» of a card and of a release.
public sealed class PropertyRowTests
{
    [Fact]
    public void The_key_and_every_kind_of_value_stand_on_one_base_line() => Window.Run(() =>
    {
        UIElement[] values =
        [
            DocumentParts.Line("none", "Muted"),
            new BracketChoice(["today", "later"], 0),
            new BracketChoice(["today", "later"], 0) { TakesKeyboard = true },
            DocumentParts.Deck(null, "Garden", null),
        ];
        foreach (var value in values)
        {
            var row = Window.Laid(DocumentParts.Property("When", value), 400);
            var lines = Window.All<TextBlock>(row).Select(text => text.TranslatePoint(new Point(0, text.BaselineOffset), row).Y).ToList();
            Assert.True(lines.Count > 1);
            Assert.All(lines, line => Assert.Equal(lines[0], line, 0.1));
        }
    });
}
