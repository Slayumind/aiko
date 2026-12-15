using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App.Tests;

/// A release dragged on a deck by months (D-595): what the owner lets go must reach office.json.
public sealed class ReleaseDragTests : IDisposable
{
    /// The step from one month to the next in a deck 1200 wide.
    private const double Column = 292;

    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void A_release_let_go_in_another_month_takes_that_month() => Window.Run(() =>
    {
        var office = Drag(row: 0, new Vector(-Column, 0));

        Assert.Equal([1], Releases(office, RoadmapColumn.ThisMonth));
        Assert.Equal([2], Releases(office, RoadmapColumn.NextMonth));
    });

    [Fact]
    public void A_release_let_go_in_an_empty_later_has_no_month() => Window.Run(() =>
    {
        var office = Drag(row: 1, new Vector(Column, 0));

        Assert.Equal([2], Releases(office, RoadmapColumn.Later));
    });

    [Fact]
    public void A_release_let_go_at_the_end_of_its_month_is_the_last_of_it() => Window.Run(() =>
    {
        var office = Drag(row: 0, new Vector(0, 300));

        Assert.Equal([2, 1], Releases(office, RoadmapColumn.NextMonth));
    });

    private static IEnumerable<int> Releases(OfficeData office, RoadmapColumn column) =>
        OfficeReleases.Column(office, column, OfficeStore.Today).Select(release => release.Number);

    /// The Office after a row of the deck was lifted, moved by this much and let go. The deck has two
    /// releases, both in the next month.
    private OfficeData Drag(int row, Vector by)
    {
        Motion.TurnOff();
        var folder = Path.Combine(_home.Root, "office");
        Directory.CreateDirectory(folder);
        var next = OfficeStore.Today.AddMonths(1).ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        File.WriteAllText(Path.Combine(folder, "office.json"), $$"""
            {
              "decks": [{ "code": "GAME", "name": "Game" }],
              "cards": [],
              "releases": [
                { "number": 1, "deck": "GAME", "name": "First", "month": "{{next}}", "order": 0 },
                { "number": 2, "deck": "GAME", "name": "Second", "month": "{{next}}", "order": 1 }
              ]
            }
            """);
        var store = new OfficeStore(new AikoEnvironment("Main", ["main"]) { OfficeFolder = folder }, Dispatcher.CurrentDispatcher);
        var scene = new OfficeScene([store]) { DeckScale = DeckScale.Month };
        try
        {
            scene.Go(new OfficePlace(OfficePage.Deck, "GAME", Environment: "Main"));
            scene.Measure(new Size(1200, 760));
            scene.Arrange(new Rect(0, 0, 1200, 760));
            scene.UpdateLayout();

            var layer = Window.All<Canvas>(scene).Single(canvas => canvas.Tag is ColumnDrag);
            Assert.True(((ColumnDrag)layer.Tag).Hold(row, by), "the row does not lift");
            ((UIElement)layer.Parent).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
            return OfficeDisk.Read(folder, OfficeStore.Today, out _).Office;
        }
        finally
        {
            scene.Leave();
        }
    }
}
