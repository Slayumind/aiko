using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.Checks;

/// --snapshot-island-sheet: every state of the island in one picture, on a light and a dark desktop.
/// The names are made up. The island is a small window at the edge of the screen, so its states are
/// hard to catch by hand.
static class IslandSheet
{
    private const string LongName = "Самая длинная рабочая среда отдела обучения";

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

    /// --try-island-moves: the first frame of each move that plays once on the island. A snapshot has
    /// motion off, so this is a door of its own; with animations off in Windows both stand at rest.
    public static void WriteMoves(string path)
    {
        var rows = new StackPanel { Background = new SolidColorBrush(Desktops[0]) };
        rows.Children.Add(Row("at rest", Moved(_ => { }), dark: true));
        rows.Children.Add(Row("it lands", Moved(island => island.Snap()), dark: true));
        rows.Children.Add(Row("82 to 90", Moved(island => island.Glitch(["Work"])), dark: true));
        Snapshot.Write(rows, path);
    }

    private static IEnumerable<(string Name, IslandPanel Island)> States()
    {
        IReadOnlyList<CardState> two = CardSnapshot.Example();
        var some = new SessionCounts(Working: 2, Waiting: 1, Done: 1, Stopped: 1, FirstWaiting: "a2");

        yield return ("folded, nobody waits", Island(two));
        yield return ("open, 42 and 82", Island(two, open: true));
        yield return ("open, 0 and 75", Island(At(0, 75), open: true));
        yield return ("open, 90 and 100", Island(At(90, 100), open: true));
        yield return ("folded, no data and 0", Island(At(null, 0)));
        yield return ("open, no data and 0", Island(At(null, 0), open: true));
        yield return ("one environment", Island([CardSnapshot.At("Personal", 42)]));
        yield return ("nothing set up", Island([]));
        yield return ("1 waits", Island(two, sessions: SessionCounts.None with { Waiting = 1 }));
        yield return ("9 free", Island(two, sessions: SessionCounts.None with { Done = 9 }));
        yield return ("12 wait, 3 work", Island(two, sessions: SessionCounts.None with { Waiting = 12, Working = 3 }));
        yield return ("all four signs", Island(two, sessions: some));
        yield return ("all four signs, open", Island(two, open: true, sessions: some));
        yield return ("a long name, open", Island([CardSnapshot.At(LongName, 42), CardSnapshot.At("Work", 82)], open: true));
        yield return ("left edge", Island(two, ScreenEdge.Left, sessions: some));
        yield return ("right edge", Island(two, ScreenEdge.Right, sessions: some));
        yield return ("bottom edge", Island(two, ScreenEdge.Bottom, sessions: some));
        yield return ("in hand", Island(two, docked: false, sessions: some));
        var face = Island(two);
        face.SetFace(IconFrame.WholeFace, FaceDrawing.For(AikoFace.Done, FaceGround.Dark, 18));
        face.MarkForMeasure();
        yield return ("a face", face);
    }

    /// The island in the first frame of a move that plays once. The copies of a broken word are drawn
    /// in the layer over the island, so it stands in one of its own here.
    private static AdornerDecorator Moved(Action<IslandPanel> move)
    {
        var island = Island(At(42, 90), open: true);
        var layer = new AdornerDecorator { Child = island };
        layer.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        layer.Arrange(new Rect(layer.DesiredSize));
        layer.UpdateLayout();
        move(island);
        return layer;
    }

    private static IReadOnlyList<CardState> At(int? first, int? second) =>
        [CardSnapshot.At("Personal", first), CardSnapshot.At("Work", second)];

    private static IslandPanel Island(
        IReadOnlyList<CardState> cards,
        ScreenEdge edge = ScreenEdge.Top,
        bool open = false,
        bool docked = true,
        SessionCounts? sessions = null)
    {
        var island = new IslandPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        island.Show(cards, edge, docked);
        island.Unfold(open, animate: false);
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
