using System.Windows;
using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App.Tests;

/// The search keeps its place at the right end of the keys line: a narrow window loses the pairs
/// before it, never the search (DESIGN, «Строка клавиш»).
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public sealed class KeysLineSearchTests
{
    [Fact]
    public void A_narrow_line_keeps_the_search_and_loses_the_pairs_before_it() => Window.Run(() =>
    {
        var line = Laid(width: 420);

        Assert.True(Shown(line, Strings.KeysSearch));
        Assert.False(Shown(line, "the last pair"));
    });

    [Fact]
    public void The_search_stands_at_the_right_end_of_a_wide_line() => Window.Run(() =>
    {
        var line = Laid(width: 1600);

        var search = Text(line, Strings.KeysSearch);
        var right = search.TranslatePoint(new Point(search.ActualWidth, 0), line).X;
        Assert.Equal(line.ActualWidth - Tokens.Get<double>("PageGutter"), right, 1);
    });

    private static KeysLine Laid(double width)
    {
        var line = new KeysLine();
        line.Show(
        [
            new KeyAction(new KeyPair("Ctrl+B", "the first pair"), () => { }),
            new KeyAction(new KeyPair("Ctrl+Enter", "a long second pair of the line"), () => { }),
            new KeyAction(KeyPairs.Search, () => { }),
            new KeyAction(new KeyPair("Ctrl+Shift+Space", "the last pair"), () => { }),
        ]);
        line.Width = width;
        return Window.Laid(line, width);
    }

    private static TextBlock Text(KeysLine line, string words) => Window.All<TextBlock>(line).Single(text => text.Text == words);

    /// Whether the words stand inside the line and inside the row that holds them: a pair that does
    /// not fit is put past the right edge of its row, which cuts it away.
    private static bool Shown(KeysLine line, string words)
    {
        var text = Text(line, words);
        FrameworkElement box = line;
        for (var parent = System.Windows.Media.VisualTreeHelper.GetParent(text); parent is not null && parent != line; parent = System.Windows.Media.VisualTreeHelper.GetParent(parent))
        {
            if (parent is WholeRow row)
            {
                box = row;
                break;
            }
        }

        var right = text.TranslatePoint(new Point(text.ActualWidth, 0), box).X;
        return right <= box.ActualWidth;
    }
}
