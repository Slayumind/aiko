using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.Checks;

/// --snapshot-island-sheet: every state of the island in one picture, on a light and a dark desktop.
/// The island is a small window at the edge of the screen, so its states are
/// hard to catch by hand.
static class IslandSheet
{
    private static readonly Color[] Desktops = [Color.FromRgb(0x20, 0x28, 0x38), Color.FromRgb(0xE4, 0xE7, 0xEC)];

    public static void Write(string path)
    {
        var sheet = new Grid();
        for (var column = 0; column < Desktops.Length; column++)
        {
            sheet.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var rows = new StackPanel { Background = new SolidColorBrush(Desktops[column]) };
            foreach (var (name, island) in States())
            {
                rows.Children.Add(Row(name, island, dark: column == 0));
            }

            var slot = IslandSlot.Contour(ScreenEdge.Top);
            (slot.Width, slot.Height) = (198, 34);
            rows.Children.Add(Row("the slot of the landing", slot, dark: column == 0));

            Grid.SetColumn(rows, column);
            sheet.Children.Add(rows);
        }

        Snapshot.Write(sheet, path);
    }

    private static IEnumerable<(string Name, IslandPanel Island)> States()
    {
        var some = new SessionCounts(Working: 2, Waiting: 1, Done: 1, Stopped: 1, FirstWaiting: "a2");

        foreach (var face in Enum.GetValues<AikoFace>())
        {
            yield return ($"nobody waits, {face}", Island(face: face));
        }

        yield return ("1 waits", Island(SessionCounts.None with { Waiting = 1 }));
        yield return ("9 free", Island(SessionCounts.None with { Done = 9 }));
        yield return ("12 wait, 3 work", Island(SessionCounts.None with { Waiting = 12, Working = 3 }));
        yield return ("all four signs", Island(some));
        yield return ("all four signs, tired", Island(some, face: AikoFace.Tired));
        yield return ("left edge", Island(some, ScreenEdge.Left));
        yield return ("right edge", Island(some, ScreenEdge.Right));
        yield return ("bottom edge", Island(some, ScreenEdge.Bottom));
        yield return ("in hand", Island(some, docked: false));
        yield return ("in hand, nobody waits", Island(docked: false));
    }

    private static IslandPanel Island(
        SessionCounts? sessions = null,
        ScreenEdge edge = ScreenEdge.Top,
        bool docked = true,
        AikoFace face = AikoFace.Fresh)
    {
        var island = new IslandPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        island.StandAt(edge, docked);
        island.ShowFace(face, animate: false);
        island.ShowSessions(sessions ?? SessionCounts.None);
        return island;
    }

    private static UIElement Row(string name, FrameworkElement island, bool dark)
    {
        var words = new TextBlock
        {
            Text = name,
            Width = 170,
            FontFamily = Tokens.Mono,
            FontSize = Tokens.Get<double>("TextTiny"),
            Foreground = dark ? Brushes.White : Brushes.Black,
            VerticalAlignment = VerticalAlignment.Center,
        };
        return new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 6, 12, 6), MinWidth = 440, Children = { words, island } };
    }
}
