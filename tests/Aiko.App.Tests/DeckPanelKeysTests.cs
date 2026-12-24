using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App.Tests;

/// The keys of the open panel of a deck (AIKO-762), as its pairs in the keys line say: Enter creates
/// or saves, Esc closes and writes nothing. The keys go to the field of the name, where the keyboard
/// stands when the panel opens.
public sealed class DeckPanelKeysTests : IDisposable
{
    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Enter_creates_the_new_deck_and_closes_the_panel() => InPanel(edit: false, (scene, store, press) =>
    {
        Name(scene).Text = "Garden";

        Assert.True(press(Key.Enter));

        Assert.Equal(["Game", "Garden"], Saved(store));
        Assert.Empty(Window.All<OfficeNewDeckPanel>(scene));
    });

    [Fact]
    public void Esc_closes_the_panel_of_a_new_deck_and_writes_nothing() => InPanel(edit: false, (scene, store, press) =>
    {
        var before = File.ReadAllText(Office);
        Name(scene).Text = "Garden";

        Assert.True(press(Key.Escape));

        Assert.Equal(before, File.ReadAllText(Office));
        Assert.Equal(["Game"], Saved(store));
        Assert.Empty(Window.All<OfficeNewDeckPanel>(scene));
    });

    [Fact]
    public void Enter_saves_the_changed_deck_and_closes_the_panel() => InPanel(edit: true, (scene, store, press) =>
    {
        Name(scene).Text = "Board game";

        Assert.True(press(Key.Enter));

        Assert.Equal(["Board game"], Saved(store));
        Assert.Empty(Window.All<OfficeNewDeckPanel>(scene));
    });

    [Fact]
    public void Esc_closes_the_changed_deck_and_writes_nothing() => InPanel(edit: true, (scene, store, press) =>
    {
        var before = File.ReadAllText(Office);
        Name(scene).Text = "Board game";

        Assert.True(press(Key.Escape));

        Assert.Equal(before, File.ReadAllText(Office));
        Assert.Equal(["Game"], Saved(store));
        Assert.Empty(Window.All<OfficeNewDeckPanel>(scene));
        // Esc closed the panel, not the deck under it.
        Assert.Equal(OfficePage.Deck, scene.Place.Page);
    });

    [Fact]
    public void Enter_with_no_name_says_why_and_keeps_the_panel_open() => InPanel(edit: false, (scene, store, press) =>
    {
        Assert.True(press(Key.Enter));

        Assert.Equal(["Game"], Saved(store));
        var panel = Assert.Single(Window.All<OfficeNewDeckPanel>(scene));
        Assert.Contains(Window.All<TextBlock>(panel), text => text.Text == Strings.OfficeNewDeckNoName && text.IsVisible);
    });

    [Fact]
    public void The_focus_of_an_icon_or_a_colour_stands_around_it_whole() => InPanel(edit: false, (scene, _, _) =>
    {
        var reach = Tokens.Get<double>("FocusRing");
        var panel = Assert.Single(Window.All<OfficeNewDeckPanel>(scene));
        var content = (FrameworkElement)Window.All<ScrollViewer>(panel).First().Content;
        var room = new Rect(content.RenderSize);
        room.Inflate(content.Margin.Left, content.Margin.Top);
        var choices = Window.All<Button>(panel).ToList();
        Assert.Equal(OfficeDecks.Icons.Count + OfficeDecks.ChoiceColors.Count, choices.Count);
        foreach (var choice in choices)
        {
            // The room to the next one is outside the button: inside, the ring stands off the middle.
            Assert.Equal(default, ((FrameworkElement)choice.Content).Margin);

            // The scroll cuts what leaves its content, the ring too.
            var ring = choice.TransformToAncestor(content).TransformBounds(new Rect(choice.RenderSize));
            ring.Inflate(reach, reach);
            Assert.True(room.Contains(ring), $"the ring of {choice.ToolTip} is {ring} in {room}");
        }
    });

    [Fact]
    public void The_chosen_colour_carries_a_sign_and_no_line_around_it() => InPanel(edit: false, (scene, _, _) =>
    {
        // A line around a colour is the focus of the keyboard: two lines alike would not say which is chosen.
        var ground = Tokens.Colour("BackgroundColor");
        foreach (var colour in OfficeDecks.ChoiceColors)
        {
            Colour(scene, colour).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            scene.UpdateLayout();

            foreach (var other in OfficeDecks.ChoiceColors)
            {
                var face = Colour(scene, other);
                Assert.DoesNotContain(Window.All<Border>(face), line => line.BorderThickness.Left > 0);
                var signs = Window.All<System.Windows.Shapes.Path>(face).ToList();
                Assert.Equal(other == colour ? 1 : 0, signs.Count);
                foreach (var sign in signs)
                {
                    Assert.Equal(ground, ((SolidColorBrush)sign.Fill).Color);
                    var middle = sign.TranslatePoint(new Point(sign.ActualWidth / 2, sign.ActualHeight / 2), face);
                    Assert.Equal(face.ActualWidth / 2, middle.X, 0.5);
                    Assert.Equal(face.ActualHeight / 2, middle.Y, 0.5);
                }
            }
        }
    });

    private static Button Colour(OfficeScene scene, string name) =>
        Assert.Single(Window.All<Button>(Assert.Single(Window.All<OfficeNewDeckPanel>(scene))), button => Equals(button.ToolTip, name));

    private string Office => Path.Combine(_home.Root, "office", "office.json");

    private static TextBox Name(OfficeScene scene) => Window.All<TextBox>(Assert.Single(Window.All<OfficeNewDeckPanel>(scene))).First();

    /// The names of the decks, from the file on the disk and not from what the store remembers.
    private static List<string> Saved(OfficeStore store) =>
        [.. new OfficeStore(store.Environment, Dispatcher.CurrentDispatcher).Office.Decks.Select(deck => deck.Name)];

    /// A deck in a window nobody sees, with the panel open. press sends a key to the name, the preview
    /// first, as a real press goes, and says whether somebody took it.
    private void InPanel(bool edit, Action<OfficeScene, OfficeStore, Func<Key, bool>> test) => Window.Run(() =>
    {
        Motion.TurnOff();
        Directory.CreateDirectory(Path.GetDirectoryName(Office)!);
        File.WriteAllText(Office, """{ "decks": [{ "code": "GAME", "name": "Game" }], "cards": [], "releases": [] }""");
        var store = new OfficeStore(new AikoEnvironment("Main", ["main"]) { OfficeFolder = Path.GetDirectoryName(Office) }, Dispatcher.CurrentDispatcher);
        var scene = new OfficeScene([store]);
        OfficeDeckView.TryEdit = edit;
        try
        {
            scene.Go(new OfficePlace(OfficePage.Deck, "GAME", Environment: "Main"));
        }
        finally
        {
            OfficeDeckView.TryEdit = false;
        }

        using var window = new HwndSource(new HwndSourceParameters("deck panel") { WindowStyle = 0, Width = 1000, Height = 700 }) { RootVisual = scene };
        if (!edit)
        {
            scene.NewDeck(store);
        }

        scene.UpdateLayout();
        test(scene, store, key =>
        {
            var name = Name(scene);
            var preview = new KeyEventArgs(Keyboard.PrimaryDevice, window, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            name.RaiseEvent(preview);
            scene.UpdateLayout();
            return preview.Handled;
        });
    });
}
