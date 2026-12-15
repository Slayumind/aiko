using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App.Tests;

/// The names in the words of a card open what they name in the same panel, and closing it brings the
/// card back (D-644).
public sealed class CardLinksTests : IDisposable
{
    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Theory]
    [InlineData("the description")]
    [InlineData("the checklist")]
    [InlineData("the comment")]
    public void A_card_opens_from_the_words_and_closing_it_brings_the_first_back(string place) => Window.Run(() =>
        OnCard((scene, _) =>
        {
            Click(scene, "GAME-2", place switch { "the description" => 0, "the checklist" => 1, _ => 2 });
            Assert.Equal(2, Number(scene));

            Close(scene);

            Assert.Equal(1, Number(scene));
        }));

    [Fact]
    public void A_click_on_a_name_does_not_tick_the_line_it_stands_in() => Window.Run(() =>
        OnCard((scene, store) =>
        {
            Click(scene, "GAME-2", 1);

            Assert.Equal(1, Checklist.Open(store.Office.FindCard(1)!.Description));
        }));

    [Fact]
    public void A_decision_opens_in_the_panel_and_leads_on() => Window.Run(() =>
        OnCard((scene, _) =>
        {
            WaitFor(scene, "D-1");
            Click(scene, "D-1");
            var page = Assert.IsType<OfficeDecisionPage>(Panel(scene));
            Assert.Contains(Window.All<TextBlock>(page), text => text.Text == "Play by night");

            Click(scene, "GAME-3");
            Assert.Equal(3, Number(scene));

            Close(scene);
            Assert.IsType<OfficeDecisionPage>(Panel(scene));
            Close(scene);
            Assert.Equal(1, Number(scene));
        }));

    [Fact]
    public void Another_selected_card_takes_the_panel_from_an_opened_one() => Window.Run(() =>
        OnCard((scene, store) =>
        {
            Click(scene, "GAME-2");

            scene.OpenCard(store, 3);

            Assert.Equal(3, Number(scene));
            Close(scene);
            Assert.Null(Panel(scene));
        }));

    [Fact]
    public void The_cards_that_name_this_one_stand_in_its_properties() => Window.Run(() =>
        OnCard((scene, store) =>
        {
            scene.OpenCard(store, 2);
            var line = Window.All<TextBlock>(Panel(scene)!).Single(text => text.Text == "The card");

            line.RaiseEvent(Let());

            Assert.Equal(1, Number(scene));
            Close(scene);
            Assert.Equal(2, Number(scene));
        }));

    private static int? Number(OfficeScene scene) => (Panel(scene) as OfficeCardPage)?.Work.Number;

    private static OfficeDocumentPage? Panel(OfficeScene scene)
    {
        scene.Measure(new Size(1400, 900));
        scene.Arrange(new Rect(0, 0, 1400, 900));
        scene.UpdateLayout();
        return Window.All<StageSplit>(scene).Single().Panel as OfficeDocumentPage;
    }

    private static void Click(OfficeScene scene, string name, int which = 0) =>
        Names(scene, name)[which].RaiseEvent(Let());

    private static List<Run> Names(OfficeScene scene, string name) =>
        [.. Window.All<TextBlock>(Panel(scene)!).SelectMany(text => text.Inlines.OfType<Run>()).Where(run => run.Text == name && run.ToolTip is not null)];

    private static MouseButtonEventArgs Let() =>
        new(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.MouseUpEvent };

    private static void Close(OfficeScene scene)
    {
        Panel(scene)!.Close();
        Pump();
    }

    /// The decisions of the deck are read on a thread of their own.
    private static void WaitFor(OfficeScene scene, string name)
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        while (Names(scene, name).Count == 0 && DateTime.UtcNow < until)
        {
            Thread.Sleep(20);
            Pump();
        }
    }

    private static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    /// A deck of three cards with a log of decisions in its folder, the first card in the panel.
    private void OnCard(Action<OfficeScene, OfficeStore> test)
    {
        Motion.TurnOff();
        var folder = Path.Combine(_home.Root, "office");
        var game = Path.Combine(_home.Root, "game");
        Directory.CreateDirectory(folder);
        Directory.CreateDirectory(game);
        File.WriteAllText(Path.Combine(game, "DECISIONS.md"), "## D-1 · 2026-12-01 · Play by night\nSee GAME-3.\n");
        File.WriteAllText(Path.Combine(folder, "office.json"), $$"""
            {
              "schema": 2,
              "decks": [{ "code": "GAME", "name": "Game", "folders": ["{{game.Replace('\\', '/')}}"] }],
              "cards": [
                { "number": 1, "deck": "GAME", "title": "The card", "description": "After GAME-2, by D-1.\n\n- [ ] Ask in GAME-2", "when": "Later", "created": "2026-12-01T09:00:00+01:00",
                  "comments": [{ "at": "2026-12-02T09:00:00+01:00", "author": "agent", "body": "GAME-2 waits" }] },
                { "number": 2, "deck": "GAME", "title": "The second", "when": "Later", "created": "2026-12-01T09:00:00+01:00" },
                { "number": 3, "deck": "GAME", "title": "The third", "when": "Later", "created": "2026-12-01T09:00:00+01:00" }
              ]
            }
            """);
        var store = new OfficeStore(new AikoEnvironment("Main", ["main"]) { OfficeFolder = folder }, Dispatcher.CurrentDispatcher);
        var scene = new OfficeScene([store]);
        try
        {
            scene.OpenCard(store, 1);
            test(scene, store);
        }
        finally
        {
            scene.Leave();
        }
    }
}
