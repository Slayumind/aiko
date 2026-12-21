using System.IO;
using System.Windows;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App.Tests;

/// The heads of a deck are the heads of the Plan (AIKO-762): the name of a horizon or a month in the
/// set, small while a column is narrower than the room of a full head.
public sealed class DeckHeadTests : IDisposable
{
    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Theory]
    [InlineData(DeckScale.Day, 5)]
    [InlineData(DeckScale.Month, 4)]
    public void Every_column_of_a_deck_has_a_head_of_the_set(DeckScale scale, int columns) => Window.Run(() =>
    {
        var scene = Deck(scale, width: 1000);

        var heads = Window.All<Head>(scene).ToList();
        Assert.Equal(columns, heads.Count);
        // Five or four columns in a stage of 1000 are narrower than a full head.
        Assert.All(heads, head => Assert.True(head.Small));
    });

    [Theory]
    [InlineData(DeckScale.Day, 4)]
    [InlineData(DeckScale.Month, 3)]
    public void Every_column_but_the_finished_one_has_a_bar(DeckScale scale, int bars) => Window.Run(() =>
    {
        var scene = Deck(scale, width: 1000);

        // Done and Shipped have no bar: a bar is the work in hand.
        Assert.Equal(bars, Window.All<FlatBar>(scene).Count());
    });

    [Theory]
    [InlineData(DeckScale.Day)]
    [InlineData(DeckScale.Month)]
    public void The_heads_of_all_columns_stand_on_one_line(DeckScale scale) => Window.Run(() =>
    {
        // Small heads are lower than the month named over a count: that is where they slip.
        var scene = Deck(scale, width: 1000);

        // By months the first two name their month over the count and the others do not.
        var bottoms = Window.All<Head>(scene).Select(head => Math.Round(head.TranslatePoint(new Point(0, head.ActualHeight), scene).Y, 1)).Distinct();
        Assert.Single(bottoms);
    });

    [Fact]
    public void The_first_month_names_itself_over_its_count() => Window.Run(() =>
    {
        var scene = Deck(DeckScale.Month, width: 1000);

        var month = DateWords.Month(OfficeStore.Today.Month);
        Assert.Contains(Window.All<System.Windows.Controls.TextBlock>(scene), text => text.Text == month);
        Assert.Contains(Window.All<Head>(scene), head => head.Text == Strings.PlanHeadThisMonth);
    });

    [Fact]
    public void The_panel_of_a_new_deck_lies_on_a_scrim_over_the_stage() => Window.Run(() =>
    {
        var scene = Deck(DeckScale.Day, width: 1000);
        scene.NewDeck(scene.Stores[0]);
        scene.UpdateLayout();

        var panel = Assert.Single(Window.All<OfficeNewDeckPanel>(scene));
        var under = (System.Windows.Controls.Panel)System.Windows.Media.VisualTreeHelper.GetParent(panel);
        Assert.Equal(((System.Windows.Media.SolidColorBrush)Tokens.Brush("Scrim")).Color, ((System.Windows.Media.SolidColorBrush)under.Background).Color);
        Assert.Equal(((System.Windows.Media.SolidColorBrush)Tokens.Brush("Background")).Color, ((System.Windows.Media.SolidColorBrush)panel.Background).Color);
    });

    [Fact]
    public void The_release_of_the_month_stands_in_the_top_line_with_no_dot_before_it() => Window.Run(() =>
    {
        var month = OfficeStore.Today.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        var scene = Deck(DeckScale.Day, width: 1000, $$"""[{ "number": 1, "deck": "GAME", "name": "First", "month": "{{month}}", "order": 0 }]""");

        // The words of the line are in its runs.
        var line = Assert.Single(Window.All<System.Windows.Controls.TextBlock>(scene), text => Words(text).Contains("First", StringComparison.Ordinal));
        Assert.StartsWith("First", Words(line), StringComparison.Ordinal);
    });

    [Fact]
    public void Three_columns_fit_whole_where_the_plan_shows_three() => Window.Run(() =>
    {
        // The stage of a window of 1000 beside the column of 252, as on the mockup.
        var scene = Deck(DeckScale.Day, width: 748);

        var third = Window.All<Head>(scene).ElementAt(2);
        var line = (FrameworkElement)System.Windows.Media.VisualTreeHelper.GetParent(third);
        var right = line.TranslatePoint(new Point(line.ActualWidth, 0), scene).X;
        Assert.True(right <= 748, $"the third column ends at {right}");
    });

    [Fact]
    public void The_keys_line_under_the_panel_of_a_deck_offers_only_create_and_cancel() => Window.Run(() =>
    {
        var scene = Deck(DeckScale.Day, width: 1000);
        scene.NewDeck(scene.Stores[0]);
        var keys = Window.Laid(scene.ScreenKeys!, 1000);

        var said = string.Join("|", Window.All<System.Windows.Controls.TextBlock>(keys).Select(Words));
        Assert.Contains(Strings.KeysCreate, said, StringComparison.Ordinal);
        Assert.Contains(Aiko.Core.Series.KeyPairs.Cancel.Verb, said, StringComparison.Ordinal);
        Assert.DoesNotContain(Strings.DeckKeyNewCard, said, StringComparison.Ordinal);
        // Nothing of the pairs stays in the panel itself: a pair stands in one place.
        var panel = string.Join("|", Window.All<System.Windows.Controls.TextBlock>(Assert.Single(Window.All<OfficeNewDeckPanel>(scene))).Select(Words));
        Assert.DoesNotContain(Strings.KeysCreate, panel, StringComparison.Ordinal);
    });

    private static string Words(System.Windows.Controls.TextBlock text) =>
        text.Inlines.Count == 0 ? text.Text : string.Concat(text.Inlines.OfType<System.Windows.Documents.Run>().Select(run => run.Text));

    private OfficeScene Deck(DeckScale scale, double width, string releases = "[]")
    {
        Motion.TurnOff();
        var folder = Path.Combine(_home.Root, "office");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "office.json"), $$"""
            {
              "decks": [{ "code": "GAME", "name": "Game" }],
              "cards": [],
              "releases": {{releases}}
            }
            """);
        var store = new OfficeStore(new AikoEnvironment("Main", ["main"]) { OfficeFolder = folder }, Dispatcher.CurrentDispatcher);
        var scene = new OfficeScene([store]) { DeckScale = scale };
        scene.Go(new OfficePlace(OfficePage.Deck, "GAME", Environment: "Main"));
        scene.Measure(new Size(width, 700));
        scene.Arrange(new Rect(0, 0, width, 700));
        scene.UpdateLayout();
        return scene;
    }
}
