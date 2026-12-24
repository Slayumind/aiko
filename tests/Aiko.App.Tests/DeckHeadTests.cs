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
    public void A_chosen_release_by_months_stands_on_the_plate_and_its_words_keep_their_place() => Window.Run(() =>
    {
        var month = OfficeStore.Today.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        var releases = $$"""[{ "number": 1, "deck": "GAME", "name": "First", "month": "{{month}}", "order": 0, "criteria": [{ "id": 1, "text": "Works" }] }]""";
        var free = Name(Deck(DeckScale.Month, 1000, releases), out _);

        OfficeDeckView.TryPick = "release:1";
        try
        {
            var chosen = Name(Deck(DeckScale.Month, 1000, releases), out var row);
            Assert.Equal(free, chosen);
            Assert.Equal(((System.Windows.Media.SolidColorBrush)Tokens.Brush("Raised")).Color, ((System.Windows.Media.SolidColorBrush)row.Background).Color);
        }
        finally
        {
            OfficeDeckView.TryPick = null;
        }

        // The row of the release: a grid with the name and, under it, the bar.
        static Point Name(OfficeScene scene, out System.Windows.Controls.Grid row)
        {
            row = Assert.Single(Window.All<System.Windows.Controls.Grid>(scene), grid => grid.ToolTip as string == "First" && Window.All<FlatBar>(grid).Any());
            var name = Assert.Single(Window.All<System.Windows.Controls.TextBlock>(row), text => text.Text == "First");
            var at = name.TranslatePoint(new Point(0, 0), scene);
            return new Point(Math.Round(at.X, 1), Math.Round(at.Y, 1));
        }
    });

    [Fact]
    public void A_release_by_months_has_no_empty_column_of_signs() => Window.Run(() =>
    {
        var today = OfficeStore.Today;
        var month = today.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        var scene = Deck(DeckScale.Month, 1000, $$"""[{ "number": 1, "deck": "GAME", "name": "First", "month": "{{month}}", "order": 0 }]""");

        double Left(string words) => Window.All<System.Windows.Controls.TextBlock>(scene).First(text => text.Text == words).TranslatePoint(default, scene).X;
        var head = Window.All<Head>(scene).First(h => h.Text == Strings.PlanHeadThisMonth).TranslatePoint(default, scene).X;
        Assert.Equal(head, Left("First"), 1.0);
    });

    [Fact]
    public void The_words_of_an_empty_month_stand_on_the_line_of_the_releases() => Window.Run(() =>
    {
        var month = OfficeStore.Today.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        var scene = Deck(DeckScale.Month, 1000, $$"""[{ "number": 1, "deck": "GAME", "name": "First", "month": "{{month}}", "order": 0 }]""");

        double Top(string words) => Window.All<System.Windows.Controls.TextBlock>(scene).First(text => text.Text == words).TranslatePoint(default, scene).Y;
        Assert.Equal(Top("First"), Top(Strings.DeckMonthEmpty), 0.1);
    });

    [Fact]
    public void The_words_of_an_empty_day_stand_on_the_line_of_the_groups() => Window.Run(() =>
    {
        var scene = Deck(DeckScale.Day, 1400, cards: """[{ "number": 1, "deck": "GAME", "title": "Plant", "when": "Today", "created": "2026-12-01T09:00:00+01:00" }]""");

        double Top(string words) => Window.All<System.Windows.Controls.TextBlock>(scene).First(text => text.Text == words).TranslatePoint(default, scene).Y;
        var group = Top(Strings.OfficeNoRelease);
        Assert.All(
            new[] { Strings.OfficeEmptyTomorrow, Strings.DeckEmptyWeek, Aiko.Core.Series.InputMap.Fill(Strings.DeckEmptyLater), Strings.DeckEmptyDone },
            words => Assert.Equal(group, Top(words), 0.1));
    });

    [Fact]
    public void An_empty_Shipped_asks_for_nothing_because_nothing_can_be_dragged_there() => Window.Run(() =>
    {
        var scene = Deck(DeckScale.Month, width: 1000, "[]");

        Assert.Equal(3, Window.All<System.Windows.Controls.TextBlock>(scene).Count(text => text.Text == Strings.DeckMonthEmpty));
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

    [Theory]
    [InlineData(468, false)]
    [InlineData(640, false)]
    [InlineData(748, false)]
    [InlineData(1108, false)]
    [InlineData(1700, true)]
    public void A_long_name_of_a_deck_is_cut_and_the_release_and_the_scale_are_whole(double width, bool said) => Window.Run(() =>
    {
        const string name = "A place for people and agents who plan and write one long story together, every day of the year";
        var month = OfficeStore.Today.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        var scene = Deck(DeckScale.Day, width, $$"""[{ "number": 1, "deck": "GAME", "name": "First of many", "month": "{{month}}", "order": 0 }]""", name);

        var top = Assert.Single(Window.All<StageTop>(scene));
        var texts = Window.All<System.Windows.Controls.TextBlock>(top).ToList();
        var cut = Assert.Single(texts, text => text.Text == name);
        Assert.Equal(TextTrimming.CharacterEllipsis, cut.TextTrimming);
        Assert.True(cut.ActualWidth >= 60, $"the name has {cut.ActualWidth}");

        // The release and the scale keep every letter, and so do the quiet words while they stand there:
        // words that left the line have a place of no width.
        bool Stands(FrameworkElement part) => System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot(part).Width > 0;
        foreach (var text in texts.Where(text => text != cut && Stands(text)))
        {
            Assert.True(text.ActualWidth >= Natural(text) - 0.5, $"«{Words(text)}» has {text.ActualWidth} of {Natural(text)}");
        }

        // One line, its parts apart, and nothing leaves the stage.
        var shown = top.Children.Cast<FrameworkElement>().Where(Stands).ToList();
        Assert.Equal(said ? 4 : 3, shown.Count);
        var parts = shown.Select(part => part.TransformToAncestor(scene).TransformBounds(new Rect(part.RenderSize))).ToList();
        Assert.All(parts, part => Assert.True(part.Right <= width - OfficeParts.Gutter + 0.5, $"a part ends at {part.Right}"));
        foreach (var (left, right) in parts.Zip(parts.Skip(1)))
        {
            Assert.True(right.Left - left.Right >= Tokens.Get<double>("Space14") - 0.5, $"the gap is {right.Left - left.Right}");
        }
    });

    [Theory]
    [InlineData(560)]
    [InlineData(600)]
    [InlineData(640)]
    [InlineData(680)]
    [InlineData(720)]
    [InlineData(760)]
    public void The_quiet_words_leave_before_a_name_of_a_deck_loses_a_letter(double width) => Window.Run(() =>
    {
        // As long as a real name of two words. A window of 640 folds the column, so its stage is 640 too.
        const string name = "Garden Diaries";
        var month = OfficeStore.Today.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        var scene = Deck(DeckScale.Day, width, $$"""[{ "number": 1, "deck": "GAME", "name": "First of many", "month": "{{month}}", "order": 0 }]""", name);

        var top = Assert.Single(Window.All<StageTop>(scene));
        var whole = Assert.Single(Window.All<System.Windows.Controls.TextBlock>(top), text => text.Text == name);
        Assert.True(whole.ActualWidth >= Natural(whole) - 0.5, $"the name has {whole.ActualWidth} of {Natural(whole)}");
    });

    [Theory]
    [InlineData(DeckScale.Day)]
    [InlineData(DeckScale.Month)]
    public void The_words_of_the_top_line_stand_on_one_baseline(DeckScale scale) => Window.Run(() =>
    {
        // The first word of the choice is chosen by days and not by months: one is a text, the other
        // a text in a holder that hears the mouse.
        var top = Assert.Single(Window.All<StageTop>(Deck(scale, 1000)));

        var lines = Window.All<System.Windows.Controls.TextBlock>(top)
            .Select(text => Math.Round(text.TranslatePoint(new Point(0, Baseline(text)), top).Y)).Distinct();
        Assert.Single(lines);
    });

    [Theory]
    [InlineData(600)]
    [InlineData(388)]
    [InlineData(330)]
    public void A_short_name_of_a_deck_stands_whole_with_the_scale_at_the_right(double width) => Window.Run(() =>
    {
        var month = OfficeStore.Today.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        var scene = Deck(DeckScale.Day, width, $$"""[{ "number": 1, "deck": "GAME", "name": "First", "month": "{{month}}", "order": 0 }]""");

        var top = Assert.Single(Window.All<StageTop>(scene));
        var name = Assert.Single(Window.All<System.Windows.Controls.TextBlock>(top), text => text.Text == "Game");
        Assert.True(name.ActualWidth >= Natural(name) - 0.5);
        var last = (FrameworkElement)top.Children[^1];
        Assert.Equal(width - OfficeParts.Gutter, last.TranslatePoint(new Point(last.ActualWidth, 0), scene).X, 1);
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

    /// The baseline of a text of one line, from its top. A line of a set height keeps the share of the font.
    private static double Baseline(System.Windows.Controls.TextBlock text) =>
        double.IsNaN(text.LineHeight) ? text.BaselineOffset : text.LineHeight * text.FontFamily.Baseline / text.FontFamily.LineSpacing;

    /// The width of a text with nothing cut.
    private static double Natural(System.Windows.Controls.TextBlock text)
    {
        var shape = new System.Windows.Media.FormattedText(
            Words(text), System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new System.Windows.Media.Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch), text.FontSize, System.Windows.Media.Brushes.Black, 1);
        return shape.WidthIncludingTrailingWhitespace;
    }

    private static string Words(System.Windows.Controls.TextBlock text) =>
        text.Inlines.Count == 0 ? text.Text : string.Concat(text.Inlines.OfType<System.Windows.Documents.Run>().Select(run => run.Text));

    private OfficeScene Deck(DeckScale scale, double width, string releases = "[]", string name = "Game", string cards = "[]")
    {
        Motion.TurnOff();
        var folder = Path.Combine(_home.Root, "office");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "office.json"), $$"""
            {
              "decks": [{ "code": "GAME", "name": "{{name}}" }],
              "cards": {{cards}},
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
