using System.Text.Json;
using System.Text.RegularExpressions;
using Aiko.Core.Office;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests;

/// One key per action on every screen (D-567), by the rows of spec/cases/input-map. The twin of
/// InputMapTests.swift.
public partial class InputMapTests
{
    private static JsonElement Cases => SpecCases.Json("input-map");

    private static InputAction ActionOf(string name) => Enum.Parse<InputAction>(name, ignoreCase: true);

    [Fact]
    public void Every_action_has_the_key_of_the_cases()
    {
        var rows = Cases.GetProperty("keys").EnumerateArray().ToList();
        Assert.Equal(Enum.GetValues<InputAction>().Length, rows.Count);
        foreach (var row in rows)
        {
            Assert.Equal(row.GetProperty("key").GetString(), InputMap.Key(ActionOf(row.GetProperty("action").GetString()!)));
        }
    }

    [Fact]
    public void No_screen_has_two_actions_on_one_key()
    {
        foreach (var screen in Cases.GetProperty("screens").EnumerateObject())
        {
            var keys = screen.Value.EnumerateArray().Select(action => InputMap.Key(ActionOf(action.GetString()!))).ToList();
            Assert.True(keys.Count == keys.Distinct().Count(), $"{screen.Name}: {string.Join(", ", keys)}");
        }
    }

    [Fact]
    public void A_screen_finds_the_action_of_a_key_among_its_own()
    {
        Assert.Equal(InputAction.NewRelease, InputMap.ActionOf("R", [InputAction.Open, InputAction.NewRelease]));
        Assert.Equal(InputAction.Restore, InputMap.ActionOf("R", [InputAction.Restore, InputAction.Delete]));
        Assert.Null(InputMap.ActionOf("R", [InputAction.Open]));
    }

    [Fact]
    public void The_keys_lines_take_their_keys_from_the_map()
    {
        var mapped = Enum.GetValues<InputAction>().Select(InputMap.Key).ToHashSet();
        IEnumerable<KeyPair> lines =
        [
            .. PlanSelection.Keys(PlanScale.Day, PlanPick.OfDeck("SL")), .. PlanSelection.Keys(PlanScale.Month, PlanPick.OfDeck("SL")),
            .. DeckSelection.DeckKeys(selected: true),
            .. SessionKeys.For(ListMode.Browse, hasSession: true, folded: false, SessionKind.Agent).Select(k => k.Pair),
            .. SessionKeys.For(ListMode.Browse, hasSession: true, folded: false, SessionKind.Shell).Select(k => k.Pair),
            SettingsKeys.StartOver, SettingsKeys.AddFolder, SettingsKeys.AddFact, SettingsKeys.RemoveEnvironment, SettingsKeys.Rename("x"),
        ];
        Assert.All(lines, pair => Assert.Contains(pair.Key, mapped));
    }

    [Fact]
    public void The_same_action_has_the_same_key_on_the_plan_and_on_a_deck()
    {
        Assert.Equal(DeckSelection.DeckKeys(selected: false).Single(p => p.Verb == Strings.KeysNewRelease).Key, PlanSelection.Keys(PlanScale.Month, null).Single(p => p.Verb == Strings.KeysNewRelease).Key);
        // A new session has one key and one verb, «new agent», on a deck as in the list (D-609).
        Assert.Equal(InputMap.Key(InputAction.ToSession), DeckSelection.DeckKeys(selected: false).Single(p => p.Verb == Strings.KeysNewAgent).Key);
        Assert.Equal(Strings.KeysNewAgent, SessionKeys.For(ListMode.Browse, hasSession: false, folded: false)[1].Pair.Verb);
        Assert.Equal("Del", SettingsKeys.RemoveEnvironment.Key);
        Assert.Equal("F2", SettingsKeys.Rename("x").Key);
    }

    /// One key of a session on every screen (D-589): a new session from the list of sessions and
    /// from a deck with nothing selected is the same key as the session of a selected card.
    [Fact]
    public void A_session_has_one_key_everywhere()
    {
        var key = InputMap.Key(InputAction.ToSession);
        Assert.Equal(key, SessionKeys.For(ListMode.Browse, hasSession: false, folded: false)[1].Pair.Key);
        Assert.Equal(key, SessionKeys.For(ListMode.Browse, hasSession: true, folded: false)[1].Pair.Key);
        Assert.Equal(key, DeckSelection.DeckKeys(selected: false)[0].Key);
        Assert.Equal(key, KeyPairs.ToSession(false).Key);
    }

    /// Every hold is Space for half a second, to delete and to close alike (D-589).
    [Fact]
    public void Every_hold_is_one_gesture()
    {
        Assert.All([KeyPairs.HoldToDelete, KeyPairs.HoldToClose], pair => Assert.StartsWith(InputMap.Key(InputAction.Hold) + " ", pair.Key));
        Assert.Equal(KeyPairs.HoldToDelete.Key, KeyPairs.HoldToClose.Key);
    }

    /// Ctrl+Enter goes into the session of a selected card or release on every list, first in the
    /// line, and says when one runs already; nothing selected, no pair.
    [Fact]
    public void Every_list_offers_the_session_of_the_selected_first()
    {
        var dash = OfficeDashboard.Board([], DashScale.Week, 0, DateTimeOffset.UnixEpoch);
        var search = new SearchKey(SearchGroup.Cards, "Aiko", "1");
        IReadOnlyList<KeyPair>[] lines(bool? session) =>
        [
            PlanSelection.Keys(PlanScale.Day, session is null ? null : PlanPick.OfCard(new PlanKey("Aiko", 1)), session: session),
            DeckSelection.DeckKeys(selected: session is not null, session: session),
            SearchMoves.Keys(session is null ? null : search, asking: false, session),
            DashSelection.Keys(dash, session is null ? null : DashPick.OfItem(new PlanKey("Aiko", 1)), session),
        ];

        Assert.All(lines(false), line => Assert.Equal(KeyPairs.ToSession(false), line[0]));
        Assert.All(lines(true), line => Assert.Equal(KeyPairs.ToSession(true), line[0]));
        Assert.All(lines(null).Where((_, i) => i != 1), line => Assert.DoesNotContain(line, pair => pair.Key == InputMap.Key(InputAction.ToSession)));
        Assert.Equal(KeyPairs.ToSession(false), DocumentKeys.Card(new CardWindowState(0, false, false, false))[0].Pair);
        Assert.NotEqual(KeyPairs.ToSession(false).Verb, KeyPairs.ToSession(true).Verb);
    }

    /// The dashboard says only what can be done now (D-609): Enter while a card or a release is
    /// selected, Esc while anything is. It offered both always, and neither did anything.
    [Fact]
    public void The_dashboard_offers_Enter_and_Esc_only_with_a_selection()
    {
        var dash = OfficeDashboard.Board([], DashScale.Week, 0, DateTimeOffset.UnixEpoch);
        var keys = DashSelection.Keys(dash).Select(pair => pair.Key).ToList();
        Assert.DoesNotContain(InputMap.Key(InputAction.Open), keys);
        Assert.DoesNotContain(InputMap.Key(InputAction.Back), keys);

        var item = DashSelection.Keys(dash, DashPick.OfItem(new PlanKey("Aiko", 1))).Select(pair => pair.Key).ToList();
        Assert.Contains(InputMap.Key(InputAction.Open), item);
        Assert.Contains(InputMap.Key(InputAction.Back), item);

        var deck = DashSelection.Keys(dash, DashPick.OfDeck("AIKO")).Select(pair => pair.Key).ToList();
        Assert.DoesNotContain(InputMap.Key(InputAction.Open), deck);
        Assert.Contains(InputMap.Key(InputAction.Back), deck);
    }
    /// The card and the release in the panel offer only the actions of their screens in the cases
    /// (D-585): no pair ticks a current item, and ↑↓ select the neighbour row of the screen.
    [Fact]
    public void The_card_and_release_lines_offer_only_the_actions_of_their_screens()
    {
        IEnumerable<KeyPair> card = [.. new[] { false, true }.SelectMany(done => new[] { false, true }.SelectMany(deleting =>
            DocumentKeys.Card(new CardWindowState(2, done, false, deleting)).Select(k => k.Pair)))];
        IEnumerable<KeyPair> release = [.. new[] { false, true }.SelectMany(shipped => new[] { false, true }.SelectMany(deleting =>
            DocumentKeys.Release(new ReleaseWindowState(2, 1, shipped, false, false, deleting)).Select(k => k.Pair)))];

        Assert.All(card, pair => Assert.Contains(pair.Key.Split(' ')[0], ScreenKeys("card")));
        Assert.All(release, pair => Assert.Contains(pair.Key.Split(' ')[0], ScreenKeys("release")));
        Assert.Contains(InputMap.Key(InputAction.Pick), ScreenKeys("plan"));
        Assert.Contains(InputMap.Key(InputAction.Pick), ScreenKeys("deck"));
        Assert.Contains(InputMap.Key(InputAction.Pick), ScreenKeys("dashboard"));
    }

    private static HashSet<string> ScreenKeys(string screen) =>
        [.. Cases.GetProperty("screens").GetProperty(screen).EnumerateArray().Select(action => InputMap.Key(ActionOf(action.GetString()!)))];

    /// The Office has no windows of its own (D-579): a card and a release stand in the panel of the
    /// screen, and the window has one keys line.
    [Fact]
    public void The_Office_opens_no_window_of_its_own()
    {
        var office = Path.Combine(SpecCases.Repository(), "src", "Aiko.App", "Office");
        var found = Directory.EnumerateFiles(office, "*.cs", SearchOption.AllDirectories)
            .Where(path => Regex.IsMatch(File.ReadAllText(path), @":\s*(System\.Windows\.)?Window\b|new Window\b"))
            .Select(Path.GetFileName);
        Assert.Empty(found);
    }

    /// The core writes no key by hand outside the map: a pair names an action.
    [Fact]
    public void No_file_of_the_core_writes_a_key_by_hand()
    {
        var core = Path.Combine(SpecCases.Repository(), "src", "Aiko.Core");
        var found = SourceGuard.Files(core)
            .Where(path => Path.GetFileName(path) != "InputMap.cs")
            .Where(path => HandKey().IsMatch(File.ReadAllText(path)))
            .Select(Path.GetFileName);
        Assert.Empty(found);
    }

    /// The window reacts to a key only through the map (D-576): no file of the window compares a key
    /// of the keyboard by hand. The files left out turn keys into the keys of another table.
    [Fact]
    public void No_file_of_the_window_reads_a_key_by_hand()
    {
        string[] translators =
        [
            // The one adapter from the keyboard to the map.
            "InputKeys.cs",

            // Keys passed on to the program in the terminal, by the table of the core (EditorKeys).
            "TerminalEditor.Keys.cs",

            // The keys of a Windows drop-down list: F4, Home, End, the pages.
            "DropDown.cs",
        ];
        var app = Path.Combine(SpecCases.Repository(), "src", "Aiko.App");
        var found = SourceGuard.Files(app)
            .Where(path => !translators.Contains(Path.GetFileName(path)))
            .SelectMany(path => File.ReadLines(path).Select((line, at) => (Path.GetFileName(path), line, at + 1)))
            .Where(entry => RawKey().IsMatch(entry.line))
            .Select(entry => $"{entry.Item1}:{entry.Item3}");
        Assert.Empty(found);
    }

    /// Ctrl and Shift are asked for in one place (InputKeys.Held), so a test of the window says them
    /// itself: tests failed at random while the person at the computer typed (22.12).
    [Fact]
    public void Only_the_adapter_asks_which_modifiers_are_held() =>
        SourceGuard.NoneMatch(@"Keyboard\.Modifiers|KeyboardDevice\.Modifiers|Keyboard\.IsKeyDown", SourceGuard.Files(SourceGuard.Folder("src", "Aiko.App")).Where(path => Path.GetFileName(path) != "InputKeys.cs"));

    /// A field gives the keyboard back to the window (InputKeys.LeaveField), never to nobody: after
    /// Keyboard.ClearFocus the window hears no key until a click (sandbox, 12.12).
    [Fact]
    public void No_field_leaves_the_window_without_the_keyboard() =>
        SourceGuard.NoneMatch(@"ClearFocus\(", SourceGuard.Files(SourceGuard.Folder("src", "Aiko.App")));

    /// An answer of the checklist goes through Answered, which writes it at once in the settings: an
    /// answer that only moved on was lost when the settings closed (upgrade in the sandbox, 12.12).
    [Fact]
    public void No_answer_of_the_checklist_waits_for_the_last_button() =>
        SourceGuard.NoneMatch(@"_(access|commands|persona|office|stats)\w+ = [^;]+;\s+MoveOn\(\)", SourceGuard.Files(SourceGuard.Folder("src", "Aiko.App", "Settings")));

    /// A text names a key as {key:action}; every such hole names an action of the map (D-576).
    [Fact]
    public void Every_key_in_a_text_comes_from_the_map()
    {
        Assert.Equal("Search · " + InputMap.Key(InputAction.Search), InputMap.Fill("Search · {key:search}"));
        Assert.Equal(InputMap.Key(InputAction.Back) + " close", InputMap.Fill("{key:Back} close"));
        var strings = File.ReadAllText(Path.Combine(SpecCases.Repository(), "tools", "strings.json"));
        var holes = KeyHole().Matches(strings).Select(hole => hole.Groups[1].Value).Distinct().ToList();
        Assert.NotEmpty(holes);
        Assert.All(holes, name => Assert.True(Enum.TryParse<InputAction>(name, ignoreCase: true, out _), name));
    }

    /// A key of the keyboard compared by hand: Key.Enter, Key.F, System.Windows.Input.Key.Escape.
    /// Also a key named as a string, name == "C", and a virtual key of a function key or Tab kept
    /// in a constant: the window caught F2 and Tab past the map, and C by its name.
    [GeneratedRegex(@"(?:(?<![\w.])|(?<=Input\.))Key\.(Enter|Escape|Tab|Up|Down|Left|Right|Delete|Back|System|Space|F\d+|Home|End|PageUp|PageDown|[A-Z]|D\d|Oem\w+|NumPad\d|Add|Subtract)\b|\bname\s*==\s*""[A-Z0-9]""|Virtual(F\d+|Tab|Return|Escape)\b")]
    private static partial Regex RawKey();

    [GeneratedRegex(@"\{key:(\w+)\}")]
    private static partial Regex KeyHole();

    /// A pair or a held pair with a quoted key: new("N", …), new KeyPair("Esc", …), Held("Enter", ….
    [GeneratedRegex(@"(new(\s*KeyPair)?|Held)\(""(Enter|Esc|Tab|Del|Space|F2|/|←|→|↑↓|[A-Z]|Ctrl\+[^""]*|Shift\+[^""]*)""")]
    private static partial Regex HandKey();

    /// Every window that shows the settings gives them its keys. The window of the first run showed
    /// the checklist and gave it none: no Enter, no ↑↓, only the mouse (sandbox, 11.12).
    [Fact]
    public void Every_window_with_the_settings_gives_them_its_keys()
    {
        var app = SourceGuard.Folder("src", "Aiko.App");
        var files = SourceGuard.Files(app).ToList();
        var hosts = files.Where(path => File.ReadAllText(path).Contains("new SettingsPanel(", StringComparison.Ordinal))
            .Select(path => Path.GetFileName(path).Split('.')[0])
            .Distinct();
        var deaf = hosts.Where(host =>
        {
            var text = string.Concat(files.Where(path => Path.GetFileName(path).Split('.')[0] == host).Select(File.ReadAllText));
            return !text.Contains("KeyDownInWindow(e)", StringComparison.Ordinal) || !text.Contains("KeyUpInWindow(e)", StringComparison.Ordinal);
        }).ToList();
        Assert.True(deaf.Count == 0, string.Join(", ", deaf));
    }
}
