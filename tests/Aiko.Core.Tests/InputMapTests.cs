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
            .. PlanSelection.Keys(PlanScale.Day, selected: true), .. PlanSelection.Keys(PlanScale.Month, selected: true),
            .. DeckSelection.DeckKeys(selected: true), .. DeckSelection.RegisterKeys(selected: true),
            .. SessionKeys.For(ListMode.Browse, hasSession: true, folded: false).Select(k => k.Pair), .. SessionKeys.Input(SessionKind.Claude).Select(k => k.Pair),
            SettingsKeys.StartOver, SettingsKeys.AddFolder, SettingsKeys.AddFact, SettingsKeys.RemoveEnvironment, SettingsKeys.Rename("x"),
        ];
        Assert.All(lines, pair => Assert.Contains(pair.Key, mapped));
    }

    [Fact]
    public void The_same_action_has_the_same_key_on_the_plan_and_on_a_deck()
    {
        Assert.Equal(DeckSelection.DeckKeys(selected: false).Single(p => p.Verb == Strings.KeysNewRelease).Key, PlanSelection.Keys(PlanScale.Month, selected: false).Single(p => p.Verb == Strings.KeysNewRelease).Key);
        Assert.Equal(SessionKeys.NewKey, DeckSelection.DeckKeys(selected: false).Single(p => p.Verb == Strings.DeckKeySession).Key);
        Assert.Equal("Del", SettingsKeys.RemoveEnvironment.Key);
        Assert.Equal("F2", SettingsKeys.Rename("x").Key);
    }

    /// The core writes no key by hand outside the map: a pair names an action.
    [Fact]
    public void No_file_of_the_core_writes_a_key_by_hand()
    {
        var core = Path.Combine(SpecCases.Repository(), "src", "Aiko.Core");
        var found = Directory.EnumerateFiles(core, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Where(path => Path.GetFileName(path) != "InputMap.cs" && Path.GetFileName(path) != "TerminalKeys.cs")
            .Where(path => HandKey().IsMatch(File.ReadAllText(path)))
            .Select(Path.GetFileName);
        Assert.Empty(found);
    }

    /// A pair or a held pair with a quoted key: new("N", …), new KeyPair("Esc", …), Held("Enter", ….
    [GeneratedRegex(@"(new(\s*KeyPair)?|Held)\(""(Enter|Esc|Tab|Del|Space|F2|/|←|→|↑↓|[A-Z]|Ctrl\+[^""]*|Shift\+[^""]*)""")]
    private static partial Regex HandKey();
}
