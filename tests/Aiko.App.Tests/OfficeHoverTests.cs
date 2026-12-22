using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.Checks;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App.Tests;

/// Everything that answers a click says so under the mouse (Keyline, «Choice and hover»): its words or
/// its icon grow one step brighter. The test walks every part with a hand for a pointer on the screens
/// of the Office, so a new row with no hover is found with no list to keep.
public sealed class OfficeHoverTests : IDisposable
{
    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Theory]
    [InlineData("plan", null)]
    [InlineData("plan", "release:Main:1")]
    [InlineData("plan-month", null)]
    [InlineData("plan-month", "release:Main:1")]
    [InlineData("deck", null)]
    [InlineData("deck", "card:1")]
    [InlineData("deck", "release:1")]
    [InlineData("deck-month", null)]
    [InlineData("deck-month", "release:1")]
    public void What_answers_a_click_grows_brighter_under_the_mouse(string screen, string? pick) => Window.Run(() =>
    {
        using var window = new HwndSource(new HwndSourceParameters("hover") { WindowStyle = 0, Width = 1400, Height = 900 });
        var scene = Office(screen, pick);
        window.RootVisual = scene;
        scene.UpdateLayout();

        var deaf = new List<string>();
        // A chosen row and a chosen word have their name in ink: nothing is brighter, and they stay.
        var ink = Tokens.Colour("InkColor");
        var asked = Tree.Walk(scene).OfType<FrameworkElement>()
            .Where(part => part.ReadLocalValue(FrameworkElement.CursorProperty) == Cursors.Hand && part.IsVisible && !Colours(part).Contains(ink) && Colours(part).Exists(colour => Hover.Step(colour) is not null))
            .Select(part => (Part: part, Before: Colours(part))).ToList();
        // The card or the release is on the screen, not only the heads over an empty place.
        Assert.Contains(screen.EndsWith("-month", StringComparison.Ordinal) ? "First" : "Draw the map", Words(scene), StringComparison.Ordinal);
        Assert.NotEmpty(asked);
        foreach (var (part, _) in asked)
        {
            PointerDoor.Enter(part);
        }

        // A few frames of the fade are enough, but on a busy machine they come late.
        var until = DateTime.UtcNow.AddSeconds(5);
        do
        {
            PointerDoor.Pump(TimeSpan.FromMilliseconds(60));
        }
        while (asked.Exists(row => Colours(row.Part).SequenceEqual(row.Before)) && DateTime.UtcNow < until);

        foreach (var (part, before) in asked)
        {
            if (Colours(part).SequenceEqual(before))
            {
                deaf.Add($"{part.GetType().Name} «{Words(part)}»");
            }
        }

        Assert.True(deaf.Count == 0, string.Join(", ", deaf.Distinct()));
    });

    /// The colours of the words and the icons of a part, as they are now.
    private static List<Color> Colours(DependencyObject part) =>
        [.. Tree.Walk(part).SelectMany(each => each switch
        {
            TextBlock text => [text.Foreground, .. text.Inlines.OfType<Run>().Select(run => run.Foreground)],
            GlyphMark glyph => new[] { glyph.Brush },
            _ => [],
        }).OfType<SolidColorBrush>().Select(brush => brush.Color)];

    private static string Words(DependencyObject part) =>
        string.Join(" ", Tree.Walk(part).OfType<TextBlock>().Select(text => text.Inlines.Count == 0 ? text.Text : string.Concat(text.Inlines.OfType<Run>().Select(run => run.Text))));

    private OfficeScene Office(string screen, string? pick)
    {
        Motion.TurnOff();
        var month = OfficeStore.Today.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        var today = OfficeStore.Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var folder = Path.Combine(_home.Root, "office");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "office.json"), $$"""
            {
              "decks": [{ "code": "GAME", "name": "Game" }],
              "cards": [
                { "number": 1, "deck": "GAME", "title": "Draw the map", "created": "2026-12-01T09:00:00+01:00", "when": "Today", "day": "{{today}}", "release": 1, "checklist": [{ "id": 1, "text": "The map is drawn" }] },
                { "number": 2, "deck": "GAME", "title": "Name the towns", "created": "2026-12-01T09:00:00+01:00", "when": "Week" }
              ],
              "releases": [{ "number": 1, "deck": "GAME", "name": "First", "goal": "A first game", "month": "{{month}}", "order": 0, "created": "2026-12-01T09:00:00+01:00", "criteria": [{ "id": 1, "text": "It starts" }] }]
            }
            """);
        var store = new OfficeStore(new AikoEnvironment("Main", ["main"]) { OfficeFolder = folder }, Dispatcher.CurrentDispatcher);
        var byMonth = screen.EndsWith("-month", StringComparison.Ordinal);
        try
        {
            OfficePlanView.TryPick = OfficeDeckView.TryPick = pick;
            OfficePlanView.TryScale = byMonth ? PlanScale.Month : PlanScale.Day;
            var scene = new OfficeScene([store]) { DeckScale = byMonth ? DeckScale.Month : DeckScale.Day };
            scene.Go(screen.StartsWith("deck", StringComparison.Ordinal) ? new OfficePlace(OfficePage.Deck, "GAME", Environment: "Main") : new OfficePlace(OfficePage.Plan));
            return scene;
        }
        finally
        {
            OfficePlanView.TryPick = OfficeDeckView.TryPick = null;
            OfficePlanView.TryScale = PlanScale.Day;
        }
    }
}
