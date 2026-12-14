using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App.Tests;

/// A click on a card in the panel of its release opens the card, in whatever scale the deck stands.
public sealed class CardFromReleaseTests : IDisposable
{
    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Theory]
    [InlineData(DeckScale.Day)]
    [InlineData(DeckScale.Month)]
    public void A_card_of_the_release_in_the_panel_opens(DeckScale scale) => Window.Run(() =>
        OnRelease(scale, (scene, store) =>
        {
            Click(scene, "The card");

            Assert.Equal(1, OpenCard(scene, store));
            Assert.Equal(scale, scene.DeckScale);
        }));

    [Fact]
    public void A_card_opens_again_after_its_release_was_selected() => Window.Run(() =>
        OnRelease(DeckScale.Day, (scene, store) =>
        {
            Click(scene, "The card");
            scene.OpenRelease(store, 1);
            Assert.Null(OpenCard(scene, store));

            Click(scene, "The card");

            Assert.Equal(1, OpenCard(scene, store));
        }));

    /// «[декабрь] январь позже»: a word in a line, not the head of a column.
    [Fact]
    public void The_month_of_a_release_says_later_in_lower_case() => Window.Run(() =>
        OnRelease(DeckScale.Day, (scene, _) =>
        {
            Lay(scene);
            var words = Window.All<TextBlock>(Split(scene).Panel!).Select(text => text.Text.Trim('[', ']', ' ')).ToList();

            Assert.Contains(Strings.OfficeWhenLater, words);
            Assert.DoesNotContain(Strings.OfficeLater, words);
        }));

    /// The number of the card whose page is in the panel, or null.
    private static int? OpenCard(OfficeScene scene, OfficeStore store)
    {
        Lay(scene);
        return Split(scene).Panel is OfficeCardPage page && page.Shows(store, 1) ? 1 : null;
    }

    /// The button let go over the line of the card in the page of the release. WPF makes the event of
    /// the left button from MouseUp on every element of the way up.
    private static void Click(OfficeScene scene, string title)
    {
        Lay(scene);
        var page = Assert.IsType<OfficeReleasePage>(Split(scene).Panel);
        var line = Window.All<TextBlock>(page).Single(text => text.Text == title);
        line.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.MouseUpEvent });
    }

    private static StageSplit Split(OfficeScene scene) => Window.All<StageSplit>(scene).Single();

    private static void Lay(OfficeScene scene)
    {
        scene.Measure(new Size(1400, 900));
        scene.Arrange(new Rect(0, 0, 1400, 900));
        scene.UpdateLayout();
    }

    /// A deck with one release of one card, the release selected and in the panel.
    private void OnRelease(DeckScale scale, Action<OfficeScene, OfficeStore> test)
    {
        Motion.TurnOff();
        var folder = Path.Combine(_home.Root, "office");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "office.json"), """
            {
              "decks": [{ "code": "GAME", "name": "Game" }],
              "cards": [{ "number": 1, "deck": "GAME", "title": "The card", "release": 1, "created": "2026-12-01T09:00:00+01:00" }],
              "releases": [{ "number": 1, "deck": "GAME", "name": "First", "order": 0 }]
            }
            """);
        var store = new OfficeStore(new AikoEnvironment("Main", ["main"]) { OfficeFolder = folder }, Dispatcher.CurrentDispatcher);
        var scene = new OfficeScene([store]) { DeckScale = scale };
        try
        {
            scene.Go(OfficeScene.PlaceOf(store.Office, "Main", WorkKind.Release, 1));
            test(scene, store);
        }
        finally
        {
            scene.Leave();
        }
    }
}
