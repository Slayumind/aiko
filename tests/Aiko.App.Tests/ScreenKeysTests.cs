using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Aiko.Checks;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;
using Aiko.Core.Tests;

namespace Aiko.App.Tests;

/// Every key a screen of the Office offers does its action there. The screens and their actions are the
/// rows of spec/cases/input-map, so a new row without a proof here fails, and so does a screen that
/// stopped hearing one of its keys. The keys go to the scene in a real window off the screen.
public sealed class ScreenKeysTests : IDisposable
{
    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    /// The two branches are keys of the window, not of a screen: TerminalKeys, spec/cases/terminal-keys.
    private static readonly string[] OfWindow = ["agents", "office"];

    /// The query takes what is in the clipboard. A test leaves the clipboard of the person alone.
    private static readonly (string, string)[] WithClipboard = [("search", "paste")];

    /// What each key does, by its screen and its action.
    private static readonly Dictionary<(string Screen, string Action), Action<Stage>> Proofs = new()
    {
        [("dashboard", "new")] = stage => stage.NewDeckWithoutDecks(OfficePage.Dashboard),
        [("dashboard", "spendView")] = stage => stage.At(OfficePage.Dashboard).Turns(InputAction.SpendView),
        [("dashboard", "toSession")] = stage => stage.At(OfficePage.Dashboard).Press(InputAction.Pick).Press(InputAction.ToSession).True(stage.Sessions == 1),
        [("dashboard", "pick")] = stage => stage.At(OfficePage.Dashboard).Press(InputAction.Pick).True(stage.Selected == 4),
        [("dashboard", "switchView")] = stage => stage.At(OfficePage.Dashboard).Turns(InputAction.SwitchView),
        [("dashboard", "earlier")] = stage => stage.At(OfficePage.Dashboard).Changes(InputAction.Earlier),
        [("dashboard", "later")] = stage =>
        {
            var now = stage.At(OfficePage.Dashboard).Words;
            stage.Changes(InputAction.Earlier).Changes(InputAction.Later).True(stage.Words == now);
        },
        [("dashboard", "open")] = stage => stage.At(OfficePage.Dashboard).Press(InputAction.SwitchView).Press(InputAction.Pick).True(stage.Selected == 3).Press(InputAction.Open).Opens(OfficePage.Release),
        [("dashboard", "back")] = stage => stage.At(OfficePage.Dashboard).Press(InputAction.Pick).Press(InputAction.Back).True(stage.Selected is null),
        [("dashboard", "search")] = stage => stage.At(OfficePage.Dashboard).Press(InputAction.Search).Opens(OfficePage.Search),

        [("plan", "new")] = stage => stage.NewDeckWithoutDecks(OfficePage.Plan),
        [("plan", "toSession")] = stage => stage.At(OfficePage.Plan, "card:Main:1").Press(InputAction.ToSession).True(stage.Sessions == 1),
        [("plan", "pick")] = stage => stage.At(OfficePage.Plan).Press(InputAction.Pick).True(stage.Selected == 1).Press(InputAction.Pick).True(stage.Selected == 2),
        [("plan", "step")] = stage =>
        {
            stage.At(OfficePage.Plan, "card:Main:1").StepsACard();
            stage.At(OfficePage.Plan, "release:Main:2", month: true).StepsARelease();
        },
        [("plan", "switchView")] = stage => stage.At(OfficePage.Plan).Turns(InputAction.SwitchView),
        [("plan", "open")] = stage => stage.At(OfficePage.Plan, "deck:GAME").Press(InputAction.Open).Opens(OfficePage.Deck),
        [("plan", "newRelease")] = stage => stage.At(OfficePage.Plan, month: true).Press(InputAction.NewRelease).True(stage.PanelOf<OfficeReleasePage>() && stage.Selected is null),
        [("plan", "back")] = stage => stage.At(OfficePage.Plan, "card:Main:1").Press(InputAction.Back).True(stage.Selected is null),
        [("plan", "search")] = stage => stage.At(OfficePage.Plan).Press(InputAction.Search).Opens(OfficePage.Search),

        [("deck", "toSession")] = stage => stage.At(OfficePage.Deck).Press(InputAction.ToSession).True(stage.DeckSessions == 1),
        [("deck", "open")] = stage => stage.At(OfficePage.Deck, "release:2").Press(InputAction.Open).Opens(OfficePage.Release),
        [("deck", "switchView")] = stage => stage.At(OfficePage.Deck).Turns(InputAction.SwitchView),
        [("deck", "pick")] = stage => stage.At(OfficePage.Deck).Press(InputAction.Pick).True(stage.Selected is not null),
        [("deck", "step")] = stage =>
        {
            stage.At(OfficePage.Deck, "card:1").StepsACard();
            stage.At(OfficePage.Deck, "release:2", month: true).StepsARelease();
        },
        [("deck", "new")] = stage => stage.At(OfficePage.Deck).Press(InputAction.New).True(stage.Fields == 1),
        [("deck", "newRelease")] = stage => stage.At(OfficePage.Deck).Press(InputAction.NewRelease).True(stage.PanelOf<OfficeReleasePage>() && stage.Selected is null),
        [("deck", "edit")] = stage => stage.At(OfficePage.Deck).Press(InputAction.Edit).True(stage.Shows<OfficeNewDeckPanel>()),
        [("deck", "back")] = stage => stage.At(OfficePage.Deck, "card:1").Press(InputAction.Back).True(stage.Selected is null).Press(InputAction.Back).Opens(OfficePage.Plan),
        [("deck", "togglePanel")] = stage => stage.At(OfficePage.Deck).Press(InputAction.TogglePanel).True(stage.Toggles == 1),
        [("deck", "search")] = stage => stage.At(OfficePage.Deck).Press(InputAction.Search).Opens(OfficePage.Search),

        [("search", "toSession")] = stage => stage.Search("Draw", "Cards:Main:1").Press(InputAction.ToSession).True(stage.Sessions == 1),
        [("search", "pick")] = stage => stage.Search("Draw").Press(InputAction.Pick).True(stage.Selected == 1),
        [("search", "open")] = stage => stage.Search("Draw", "Cards:Main:1").Press(InputAction.Open).Opens(OfficePage.Deck).True(stage.Selected == 1),
        [("search", "switchView")] = stage => stage.Search("map").Changes(InputAction.SwitchView),
        [("search", "restore")] = stage => stage.Search("Old", "Archive:Main:9").Press(InputAction.Restore).True(stage.Card(9) is not null && stage.Archived.Count == 0),
        [("search", "delete")] = stage => stage.Search("Old", "Archive:Main:9").Press(InputAction.Delete).True(stage.Shows<HoldStrip>()),
        [("search", "hold")] = stage => stage.Search("Old", "Archive:Main:9").Press(InputAction.Delete).Hold().True(stage.Archived.Count == 0 && stage.Card(9) is null),
        [("search", "back")] = stage =>
        {
            // A query that finds nothing says so. The first Esc empties it, the next one goes back.
            stage.Search("no such words").True(stage.Words.Contains(Strings.SearchNothingOne, StringComparison.Ordinal));
            stage.Press(InputAction.Back).True(!stage.Words.Contains(Strings.SearchNothingOne, StringComparison.Ordinal)).Opens(OfficePage.Search);
        },

        [("card", "toSession")] = stage => stage.At(OfficePage.Deck, "card:2").Press(InputAction.ToSession).True(stage.Sessions == 1),
        [("card", "pick")] = stage => stage.At(OfficePage.Plan, "card:Main:1").Press(InputAction.Pick).True(stage.Selected == 2 && stage.PanelOf<OfficeCardPage>()),
        [("card", "step")] = stage => stage.At(OfficePage.Plan, "card:Main:1").StepsACard(),
        [("card", "open")] = stage =>
        {
            stage.At(OfficePage.Plan, "card:Main:2").Press(InputAction.Comment).Type("Half of it is done").Press(InputAction.Open);
            stage.True(stage.Card(2)!.Comments.Count == 1);
        },
        [("card", "done")] = stage =>
        {
            stage.At(OfficePage.Plan, "card:Main:1").Press(InputAction.Done).True(!stage.Card(1)!.Done);
            stage.At(OfficePage.Plan, "card:Main:2").Press(InputAction.Done).True(stage.Card(2)!.Done);
        },
        [("card", "comment")] = stage => stage.At(OfficePage.Plan, "card:Main:2").Press(InputAction.Comment).True(stage.Typing is { AcceptsReturn: true, Text: "" }),
        [("card", "edit")] = stage => stage.At(OfficePage.Plan, "card:Main:2").Press(InputAction.Edit).True(stage.Typing?.Text == "Name the towns"),
        [("card", "archive")] = stage => stage.At(OfficePage.Plan, "card:Main:2").Press(InputAction.Archive).True(stage.Card(2) is null && stage.Archived.Contains(2)),
        [("card", "delete")] = stage => stage.At(OfficePage.Plan, "card:Main:2").Press(InputAction.Delete).True(stage.Shows<HoldStrip>()).Press(InputAction.Back).True(!stage.Shows<HoldStrip>() && stage.Selected == 2),
        [("card", "hold")] = stage => stage.At(OfficePage.Plan, "card:Main:2").Press(InputAction.Delete).Hold().True(stage.Card(2) is null && !stage.Archived.Contains(2)),
        [("card", "back")] = stage => stage.At(OfficePage.Deck, "card:2").Press(InputAction.Back).True(stage.Selected is null).Opens(OfficePage.Deck),

        [("release", "toSession")] = stage => stage.At(OfficePage.Plan, "release:Main:1", month: true).Press(InputAction.ToSession).True(stage.ReleaseSessions == 1),
        [("release", "pick")] = stage => stage.At(OfficePage.Plan, "release:Main:1", month: true).Press(InputAction.Pick).True(stage.Selected == 2 && stage.PanelOf<OfficeReleasePage>()),
        [("release", "step")] = stage => stage.At(OfficePage.Plan, "release:Main:2", month: true).StepsARelease(),
        [("release", "open")] = stage => stage.At(OfficePage.Plan, "release:Main:1", month: true).Press(InputAction.Open).Opens(OfficePage.Release),
        [("release", "edit")] = stage => stage.At(OfficePage.Plan, "release:Main:1", month: true).Press(InputAction.Edit).True(stage.Typing?.Text == "First"),
        [("release", "delete")] = stage => stage.At(OfficePage.Plan, "release:Main:1", month: true).Press(InputAction.Delete).True(stage.Shows<HoldStrip>()),
        [("release", "hold")] = stage =>
        {
            // Space ships a release with every criterion ticked, and answers the question before a delete.
            stage.At(OfficePage.Plan, "release:Main:1", month: true).Hold().True(!stage.Release(1)!.Shipped);
            stage.At(OfficePage.Plan, "release:Main:2", month: true).Hold().True(stage.Release(2)!.Shipped);
            stage.At(OfficePage.Plan, "release:Main:1", month: true).Press(InputAction.Delete).Hold().True(stage.Release(1) is null);
        },
        [("release", "back")] = stage => stage.At(OfficePage.Plan, "release:Main:1", month: true).Press(InputAction.Back).True(stage.Selected is null),
        [("release", "today")] = stage => stage.At(OfficePage.Plan, "release:Main:1", month: true).Press(InputAction.Today).True(stage.Card(3)!.When == Horizon.Today),

        // No card of the shipped release says what changed: the key says so and leaves the clipboard alone.
        [("release", "copyNotes")] = stage => stage.At(OfficePage.Deck, "release:3", month: true).Press(InputAction.CopyNotes).True(stage.Words.Contains(Strings.OfficeNotesEmpty, StringComparison.Ordinal)),
    };

    private static readonly string[] Screens = [.. Proofs.Keys.Select(key => key.Screen).Distinct()];

    [Fact]
    public void Every_action_of_a_screen_has_a_proof()
    {
        var offered = Rows().Where(row => !OfWindow.Contains(row.Action) && !WithClipboard.Contains(row));

        Assert.Equal(offered.Order(), Proofs.Keys.Order());
    }

    public static TheoryData<string, string> Keys()
    {
        var keys = new TheoryData<string, string>();
        foreach (var (screen, action) in Proofs.Keys)
        {
            keys.Add(screen, action);
        }

        return keys;
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void A_key_does_its_action(string screen, string action) => Window.Run(() => Window.Behind(() =>
    {
        using var stage = new Stage(Path.Combine(_home.Root, "office"));
        Proofs[(screen, action)](stage);
    }));

    /// The states of the screens whose keys lines differ.
    private static readonly Dictionary<string, Action<Stage>> States = new()
    {
        ["dashboard"] = stage => stage.At(OfficePage.Dashboard),
        ["dashboard, a card"] = stage => stage.At(OfficePage.Dashboard).Press(InputAction.Pick),
        ["dashboard, a shipped release"] = stage => stage.At(OfficePage.Dashboard).Press(InputAction.SwitchView).Press(InputAction.Pick),
        ["dashboard, spend"] = stage => stage.At(OfficePage.Dashboard).Press(InputAction.SpendView),
        ["plan"] = stage => stage.At(OfficePage.Plan),
        ["plan, a card"] = stage => stage.At(OfficePage.Plan, "card:Main:2"),
        ["plan, a release"] = stage => stage.At(OfficePage.Plan, "release:Main:1", month: true),
        ["plan, months"] = stage => stage.At(OfficePage.Plan, month: true),
        ["deck"] = stage => stage.At(OfficePage.Deck),
        ["deck, a card"] = stage => stage.At(OfficePage.Deck, "card:2"),
        ["deck, a card done"] = stage => stage.At(OfficePage.Deck, "card:4"),
        ["deck, a release"] = stage => stage.At(OfficePage.Deck, "release:1", month: true),
        ["deck, a shipped release"] = stage => stage.At(OfficePage.Deck, "release:3", month: true),
        ["deck, a reached goal"] = stage => stage.At(OfficePage.Deck, "release:4", month: true, deck: "HOME"),
        ["a release whole"] = stage => stage.At(OfficePage.Deck, "release:1", month: true).Press(InputAction.Open),
        ["a shipped release whole"] = stage => stage.At(OfficePage.Deck, "release:3", month: true).Press(InputAction.Open),
        ["search"] = stage => stage.Search("map"),
        ["search, nothing found"] = stage => stage.Search("no such words"),
        ["search, a card"] = stage => stage.Search("map", "Cards:Main:1"),
        ["search, a card of the archive"] = stage => stage.Search("Old", "Archive:Main:9"),
    };

    public static TheoryData<string> Lines() => [.. States.Keys];

    /// The stage of a window of 720 with its column open is 468 wide, and there is no room for the columns
    /// beside a panel. A window of 640 folds the column, so its stage has the room.
    [Theory]
    [InlineData(468, false)]
    [InlineData(640, true)]
    [InlineData(700, true)]
    public void A_selection_on_a_narrow_dashboard_takes_the_place_of_the_columns_and_Esc_gives_it_back(double width, bool beside) => Window.Run(() => Window.Behind(() =>
    {
        using var stage = new Stage(Path.Combine(_home.Root, "office"));
        stage.At(OfficePage.Dashboard).Wide(width).True(stage.Shows<DashPlot>());

        stage.Press(InputAction.Pick).True(stage.Selected is not null && stage.Shows<DashPlot>() == beside);
        stage.Press(InputAction.Back).True(stage.Selected is null && stage.Shows<DashPlot>());
    }));

    /// A pair of the keys line says what its key does: a press of the key and a click on the pair end in
    /// the same place, with the same words on the screen, and it is not the place they began in: the line
    /// offers only what can be done now (D-609). The key that folds the column is the window's.
    [Theory]
    [MemberData(nameof(Lines))]
    public void A_key_does_what_its_pair_says(string state) => Window.Run(() => Window.Behind(() =>
    {
        using var pressed = new Stage(Path.Combine(_home.Root, "pressed"));
        using var clicked = new Stage(Path.Combine(_home.Root, "clicked"));
        States[state](pressed);
        var line = pressed.Pairs;
        foreach (var arrows in new[] { InputAction.Pick, InputAction.Step }.Where(action => line.Any(pair => pair.Key == InputMap.Key(action))))
        {
            States[state](pressed);
            var before = pressed.Now;
            Assert.True(pressed.Press(arrows).Now != before || pressed.Press(arrows, turn: -1).Now != before, $"{InputMap.Key(arrows)} is in the line and does nothing");
        }

        var pairs = line.Where(pair => !pair.Holds && InputKeys.KeyOf(pair) is not null && pair.Key != InputMap.Key(InputAction.TogglePanel)).ToList();
        Assert.NotEmpty(pairs);
        foreach (var pair in pairs)
        {
            States[state](pressed);
            States[state](clicked);
            var before = pressed.Now;
            Assert.True(pressed.Press(pair).Now == clicked.Click(pair).Now, $"{pair.Key} {pair.Verb}: the key gives\n{pressed.Now}\n\nand the click gives\n{clicked.Now}");
            Assert.True(pair.Tone == KeyTone.Closed || pressed.Now != before, $"{pair.Key} {pair.Verb} is in the line and does nothing");
        }
    }));

    public static TheoryData<string, double> Widths()
    {
        var widths = new TheoryData<string, double>();
        foreach (var state in States.Keys)
        {
            foreach (var width in new[] { 228.0, 468, 640, 1108 })
            {
                widths.Add(state, width);
            }
        }

        return widths;
    }

    /// Words that do not fit end with an ellipsis. 468 is the stage of a window of 720 beside its column, 228
    /// that of the narrowest one.
    [Theory]
    [MemberData(nameof(Widths))]
    public void No_word_is_broken_at_the_edge_of_its_place(string state, double width) => Window.Run(() => Window.Behind(() =>
    {
        using var stage = new Stage(Path.Combine(_home.Root, "office"));
        States[state](stage);

        Assert.Empty(stage.Wide(width).Broken);
    }));

    /// The board of the narrowest window beside its panel is a column and a half wide: a step to another
    /// column scrolls it sideways, and the words of the row keep the gutters of the page.
    [Theory]
    [InlineData("deck")]
    [InlineData("plan")]
    public void A_row_brought_into_sight_keeps_the_gutters(string screen) => Window.Run(() => Window.Behind(() =>
    {
        using var stage = new Stage(Path.Combine(_home.Root, "office"));
        (screen == "plan" ? stage.At(OfficePage.Plan, "card:Main:1") : stage.At(OfficePage.Deck, "card:1")).Wide(480);

        // This week is the last column of the Plan: the board ends there, closer to the thin scroll bar.
        var least = screen == "plan" ? OfficeParts.Gutter - OfficeParts.BarRoom : stage.RoomOfColumn("Name the towns").Right;

        foreach (var (turn, title) in new[] { (1, "Name the towns"), (1, "Start the game"), (1, "Name the game"), (1, "Light the map"), (-1, "Name the game") })
        {
            stage.Press(InputAction.Pick, turn);
            var (left, right) = stage.RoomOfColumn(title);
            Assert.True(left >= OfficeParts.Gutter - 0.5, $"{title}: {left:0} at the left");
            Assert.True(right >= least - 0.5, $"{title}: {right:0} at the right, not {least:0}");
        }
    }));

    private static IEnumerable<(string Screen, string Action)> Rows()
    {
        var cases = SpecCases.Json("input-map");
        return cases.GetProperty("screens").EnumerateObject().Where(screen => Screens.Contains(screen.Name))
            .SelectMany(screen => screen.Value.EnumerateArray().Select(action => (screen.Name, action.GetString()!)));
    }

    /// One Office in a window off the screen, and the keys that go into it.
    private sealed class Stage : IDisposable
    {
        private readonly string _folder;
        private OfficeStore _store;
        private OfficeScene _scene;
        private System.Windows.Window? _window;

        public Stage(string folder)
        {
            Motion.TurnOff();
            _folder = folder;
            (_store, _scene) = (null!, null!);
        }

        public int Sessions { get; private set; }

        public int ReleaseSessions { get; private set; }

        public int DeckSessions { get; private set; }

        public int Toggles { get; private set; }

        public string Words => string.Join("\n", Seen<TextBlock>().Select(Window.Words));

        /// All a key can change: the place, what the window was asked for and the words.
        public string Now => $"{_scene.Place} · {Selected} · {Sessions} {ReleaseSessions} {DeckSessions} {Toggles} · {(Typing is null ? "no field" : "a field")} {Typing?.Text}\n{Words}";

        public IReadOnlyList<KeyPair> Pairs => [.. _scene.ScreenKeys!.PairsForCheck];

        public IReadOnlyList<string> Broken => Window.Broken(_window!);

        public int Fields => Seen<TextBox>().Count();

        public TextBox? Typing => Keyboard.FocusedElement as TextBox;

        public int? Selected => Seen<OfficeDocumentPage>().Select(page => Numbers.Cast<int?>().FirstOrDefault(number => page.Shows(_store, number))).FirstOrDefault();

        public IReadOnlyList<int> Archived => [.. _store.Archive.Cards.Select(card => card.Number)];

        private static readonly int[] Numbers = [.. Enumerable.Range(1, 9)];

        public OfficeCard? Card(int number) => _store.Office.FindCard(number);

        public OfficeRelease? Release(int number) => _store.Office.FindRelease(number);

        public bool Shows<T>()
            where T : UIElement => Seen<T>().Any();

        public bool PanelOf<T>()
            where T : OfficeDocumentPage => Window.All<StageSplit>(_scene).Single().Panel is T;

        /// A fresh Office with its screen open, and the thing of the door selected.
        public Stage At(OfficePage page, string? pick = null, bool month = false, string deck = "GAME")
        {
            Open(Full());
            try
            {
                OfficePlanView.TryPick = OfficeDeckView.TryPick = pick;
                OfficePlanView.TryScale = month ? PlanScale.Month : PlanScale.Day;
                _scene.PlanScale = OfficePlanView.TryScale;
                _scene.DeckScale = month ? DeckScale.Month : DeckScale.Day;

                // The screen behind it, so Esc has where to go back to.
                _scene.Go(new OfficePlace(page == OfficePage.Plan ? OfficePage.Dashboard : OfficePage.Plan));
                OfficePlanView.TryPick = OfficeDeckView.TryPick = pick;
                _scene.Go(page == OfficePage.Deck ? new OfficePlace(page, deck, Environment: "Main") : new OfficePlace(page));
            }
            finally
            {
                OfficePlanView.TryPick = OfficeDeckView.TryPick = null;
                OfficePlanView.TryScale = PlanScale.Day;
            }

            return Settled();
        }

        public Stage Search(string query, string? pick = null)
        {
            Open(Full());
            try
            {
                OfficeSearchView.TryPick = pick;
                OfficeSearchView.TryQuery = query;
                _scene.Go(new OfficePlace(OfficePage.Search));
            }
            finally
            {
                OfficeSearchView.TryPick = OfficeSearchView.TryQuery = null;
            }

            return Settled();
        }

        /// N makes the first deck on any screen of an Office that has none (D-602).
        public void NewDeckWithoutDecks(OfficePage page)
        {
            Open("""{ "decks": [], "cards": [], "releases": [] }""");
            _scene.Go(new OfficePlace(page));
            Settled().Press(InputAction.New).True(Shows<OfficeNewDeckPanel>());
        }

        public Stage Press(InputAction action, int turn = 1)
        {
            KeyDoor.Press(action, _scene, turn);
            return Settled();
        }

        public Stage Press(KeyPair pair)
        {
            var (key, modifiers) = InputKeys.KeyOf(pair)!.Value;
            KeyDoor.Press(key, modifiers, _scene);
            return Settled();
        }

        public Stage Click(KeyPair pair)
        {
            var part = Window.All<Border>(_scene.KeysHost).Single(border => border.Cursor == Cursors.Hand && string.Concat(Window.All<TextBlock>(border).Select(text => text.Text)) == pair.Key + pair.Verb);
            part.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
            return Settled();
        }

        /// Space held for its half a second.
        public Stage Hold()
        {
            KeyDoor.Press(Key.Space, ModifierKeys.None, _scene);
            PointerDoor.Pump(TimeSpan.FromMilliseconds(700));
            KeyDoor.Up(Key.Space, _scene);
            return Settled();
        }

        public Stage Type(string words)
        {
            Assert.NotNull(Typing);
            Typing.Text = words;
            return this;
        }

        public Stage Changes(InputAction action)
        {
            var before = Words;
            Press(action);
            Assert.NotEqual(before, Words);
            return this;
        }

        /// The key shows the other view, and once more the first one.
        public void Turns(InputAction action)
        {
            var before = Words;
            Changes(action).Press(action);
            Assert.Equal(before, Words);
        }

        /// Shift+→ and Shift+← along the row of horizons: the card stays selected, and at the start of
        /// the row nothing moves.
        public void StepsACard()
        {
            Press(InputAction.Step).True(Card(1)!.When == Horizon.Tomorrow && Selected == 1);
            Press(InputAction.Step, turn: -1).True(Card(1)!.When == Horizon.Today && Selected == 1);
            Press(InputAction.Step, turn: -1).True(Card(1)!.When == Horizon.Today && Selected == 1);
        }

        /// The same along the months.
        public void StepsARelease()
        {
            var (now, next) = (Month(0), Month(1));
            Press(InputAction.Step).True(Release(2)!.Month == next && Selected == 2);
            Press(InputAction.Step, turn: -1).True(Release(2)!.Month == now && Selected == 2);
            Press(InputAction.Step, turn: -1).True(Release(2)!.Month == now && Selected == 2);
        }

        public Stage Opens(OfficePage page)
        {
            Assert.Equal(page, _scene.Place.Page);
            return this;
        }

        public Stage True(bool so, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(so))] string? what = null)
        {
            Assert.True(so, what);
            return this;
        }

        public void Dispose()
        {
            _window?.Close();
            _store?.Dispose();
        }

        private IEnumerable<T> Seen<T>()
            where T : UIElement => Window.All<T>(_window!).Where(part => part.IsVisible);

        /// The room left and right of the column of a row in its board, the board scrolled as it is.
        public (double Left, double Right) RoomOfColumn(string title)
        {
            var board = Window.All<StageSplit>(_scene).Single().Stage!;
            var row = Window.All<TextBlock>(board).Single(text => Window.Words(text) == title);
            DependencyObject part = row;
            while (part is not ScrollContentPresenter)
            {
                part = System.Windows.Media.VisualTreeHelper.GetParent(part);
                if (part is StackPanel { Parent: Grid } column)
                {
                    row.Tag = column;
                }
            }

            var (sight, place) = ((FrameworkElement)part, (FrameworkElement)row.Tag);
            var left = place.TranslatePoint(default, sight).X;
            return (left, sight.ActualWidth - left - place.ActualWidth);
        }

        /// The stage as wide as this. The keys line goes under the column of the decks too, so it is never
        /// narrower than the window can be.
        public Stage Wide(double width)
        {
            (_window!.Width, _scene.Width) = (Math.Max(width, Aiko.Core.Terminal.WindowPlace.MinWidth), width);
            return Settled();
        }

        private Stage Settled()
        {
            _window!.UpdateLayout();
            _window.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            _window.UpdateLayout();
            return this;
        }

        private void Open(string office)
        {
            Dispose();
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, recursive: true);
            }

            Directory.CreateDirectory(_folder);
            File.WriteAllText(Path.Combine(_folder, OfficeFile.OfficeName), office);
            File.WriteAllText(Path.Combine(_folder, OfficeFile.ArchiveName), """
                { "cards": [{ "number": 9, "deck": "GAME", "title": "Old map", "when": "Later", "created": "2026-11-01T09:00:00+01:00", "archivedAt": "2026-11-05T09:00:00+01:00" }] }
                """);
            _store = new OfficeStore(new AikoEnvironment("Main", ["main"]) { OfficeFolder = _folder }, Dispatcher.CurrentDispatcher);
            _scene = new OfficeScene([_store]) { ColumnToggle = () => Toggles++ };
            _scene.SessionAsked += (_, _) => Sessions++;
            _scene.ReleaseSessionAsked += (_, _) => ReleaseSessions++;
            _scene.DeckSessionAsked += (_, _) => DeckSessions++;
            var host = new DockPanel();
            DockPanel.SetDock(_scene.KeysHost, Dock.Bottom);
            host.Children.Add(_scene.KeysHost);
            host.Children.Add(_scene);
            _window = new System.Windows.Window { Left = -10000, Top = -10000, Width = 1400, Height = 900, ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None, Content = host };

            // The window hands its keys to the Office wherever its keyboard is, and a key no screen takes
            // comes back to it: its Esc goes back a screen (TerminalHost).
            _window.PreviewKeyDown += (_, e) => e.Handled |= _scene.KeyDownInWindow(e);
            _window.KeyDown += (_, e) =>
            {
                if (!e.Handled && InputKeys.IsKey(e.Key, InputAction.Back) && _scene.CanGoBack)
                {
                    _scene.Back();
                }
            };
            Window.ShowWhole(_window);
        }

        private static string Month(int ahead) => OfficeStore.Today.AddDays(1 - OfficeStore.Today.Day).AddMonths(ahead).ToString("yyyy-MM", CultureInfo.InvariantCulture);

        /// Two cards of today, one of the week and one done today; a release with an open criterion, one
        /// ready to ship and a shipped one; a reached goal of an area.
        private static string Full()
        {
            var day = OfficeStore.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var now = OfficeStore.Now.ToString("O", CultureInfo.InvariantCulture);
            return $$"""
                {
                  "day": "{{day}}",
                  "decks": [{ "code": "GAME", "name": "Game", "folders": ["C:/work/game"] }, { "code": "HOME", "name": "Home", "kind": "Area" }],
                  "cards": [
                    { "number": 1, "deck": "GAME", "title": "Draw the map", "description": "- [ ] The map is drawn", "when": "Today", "order": 1, "created": "2026-12-01T09:00:00+01:00" },
                    { "number": 2, "deck": "GAME", "title": "Name the towns", "when": "Today", "order": 2, "created": "2026-12-01T09:00:00+01:00" },
                    { "number": 3, "deck": "GAME", "title": "Light the map", "when": "Week", "order": 3, "release": 1, "created": "2026-12-01T09:00:00+01:00" },
                    { "number": 4, "deck": "GAME", "title": "Start the game", "when": "Done", "order": 4, "created": "2026-12-01T09:00:00+01:00", "doneAt": "{{now}}" },
                    { "number": 5, "deck": "GAME", "title": "Name the game", "when": "Done", "order": 5, "created": "2026-12-01T09:00:00+01:00", "doneAt": "{{now}}" }
                  ],
                  "releases": [
                    { "number": 1, "deck": "GAME", "name": "First", "month": "{{Month(0)}}", "order": 0, "criteria": [{ "id": 1, "text": "It starts" }] },
                    { "number": 2, "deck": "GAME", "name": "Second", "month": "{{Month(0)}}", "order": 1, "criteria": [{ "id": 1, "text": "It saves", "done": true }] },
                    { "number": 3, "deck": "GAME", "name": "Zero", "month": "{{Month(0)}}", "order": 2, "shippedAt": "{{now}}" },
                    { "number": 4, "deck": "HOME", "name": "Rested", "month": "{{Month(0)}}", "order": 3, "shippedAt": "{{now}}" }
                  ]
                }
                """;
        }
    }
}
