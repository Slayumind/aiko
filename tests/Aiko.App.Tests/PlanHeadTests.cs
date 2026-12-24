using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App.Tests;

/// The heads of the columns of the Plan (Cyberlution): the horizon is a head of the set, the count
/// at its right, and over a day that holds more than its norm the norm is named, so the colour of the
/// count has its reason.
public sealed class PlanHeadTests : IDisposable
{
    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Every_column_names_its_horizon_with_a_head() => Window.Run(() =>
    {
        var scene = Plan(today: 1, norm: 2, width: 1200);

        Assert.Equal(3, Window.All<Head>(scene).Count(head => head.Text.Length > 0));
    });

    [Fact]
    public void The_words_of_an_empty_column_stand_on_the_line_of_the_decks() => Window.Run(() =>
    {
        var scene = Plan(today: 1, norm: 2, width: 1400);

        // «Game» of the stage: the column of decks at its left is no part of the scene.
        double Top(string words) => Window.All<TextBlock>(scene).First(text => text.Text == words).TranslatePoint(default, scene).Y;
        Assert.Equal(Top("Game"), Top(Strings.OfficeEmptyTomorrow), 0.1);
        Assert.Equal(Top("Game"), Top(PlanLook.EmptyWords(PlanScale.Day, 2, 0)), 0.1);
    });

    [Fact]
    public void An_over_full_day_names_its_norm_over_the_count() => Window.Run(() =>
    {
        var scene = Plan(today: 3, norm: 2, width: 1200);

        var norm = Assert.Single(Window.All<TextBlock>(scene), text => text.Text == string.Format(CultureInfo.CurrentCulture, Strings.PlanNorm, 2));
        var count = Assert.Single(Window.All<TextBlock>(scene), text => text.Text == PlanLook.CountOf(0, 3));
        Assert.Equal(((SolidColorBrush)Tokens.Brush("Caution")).Color, ((SolidColorBrush)count.Foreground).Color);
        Assert.True(norm.TranslatePoint(new Point(0, 0), scene).Y < count.TranslatePoint(new Point(0, 0), scene).Y, "the norm stands over the count");
    });

    [Fact]
    public void A_day_within_its_norm_names_no_norm() => Window.Run(() =>
    {
        var scene = Plan(today: 2, norm: 2, width: 1200);

        Assert.DoesNotContain(Window.All<TextBlock>(scene), text => text.Text == string.Format(CultureInfo.CurrentCulture, Strings.PlanNorm, 2));
    });

    [Fact]
    public void Narrow_columns_take_the_small_head_and_wide_ones_the_full() => Window.Run(() =>
    {
        Assert.All(Window.All<Head>(Plan(today: 1, norm: 2, width: 900)).Where(head => head.Text.Length > 0), head => Assert.True(head.Small));
        Assert.All(Window.All<Head>(Plan(today: 1, norm: 2, width: 1400)).Where(head => head.Text.Length > 0), head => Assert.False(head.Small));
    });

    [Fact]
    public void A_month_names_itself_over_its_count_not_in_its_head() => Window.Run(() =>
    {
        OfficePlanView.TryScale = PlanScale.Month;
        try
        {
            var scene = Plan(today: 1, norm: 2, width: 1400);
            var month = DateWords.Month(OfficeStore.Today.Month);

            Assert.Contains(Window.All<Head>(scene), head => head.Text == Strings.PlanHeadThisMonth);
            Assert.DoesNotContain(Window.All<Head>(scene), head => head.Text.Contains(month, StringComparison.OrdinalIgnoreCase));
            Assert.Contains(Window.All<TextBlock>(scene), text => text.Text == month);
        }
        finally
        {
            OfficePlanView.TryScale = PlanScale.Day;
        }
    });

    [Fact]
    public void A_picked_column_lights_itself_and_opens_no_panel() => Window.Run(() =>
    {
        OfficePlanView.TryPick = "column:0";
        try
        {
            var scene = Plan(today: 3, norm: 5, width: 1400);

            Assert.Contains(Window.All<Head>(scene), head => head.Text == BracketChoice.Bracketed(OfficeLook.WhenName(OfficeDay.Near[0]), true));
            Assert.DoesNotContain(Window.All<TextBlock>(scene), text => text.Text.StartsWith(OfficeLook.WhenName(OfficeDay.Near[0]) + " · ", StringComparison.Ordinal));
        }
        finally
        {
            OfficePlanView.TryPick = null;
        }
    });

    [Fact]
    public void A_picked_card_stands_bright_on_its_plate() => Window.Run(() =>
    {
        OfficePlanView.TryPick = "card:Main:2";
        try
        {
            var scene = Plan(today: 3, norm: 5, width: 1400);
            var title = Assert.Single(Window.All<TextBlock>(scene), text => text.Text == "Card 2");

            var veils = new List<string>();
            for (DependencyObject? at = title; at is not null && at != scene; at = VisualTreeHelper.GetParent(at))
            {
                if (at is UIElement element && element.Opacity < 1)
                {
                    veils.Add($"{at.GetType().Name} opacity {element.Opacity}");
                }

                if (at is Grid grid)
                {
                    veils.AddRange(grid.Children.OfType<System.Windows.Shapes.Rectangle>()
                        .Where(rectangle => rectangle.Fill is SolidColorBrush { Opacity: > 0 })
                        .Select(rectangle => $"veil of {grid.GetType().Name} at {((SolidColorBrush)rectangle.Fill).Opacity}"));
                }
            }

            Assert.Empty(veils);
            var plate = Assert.Single(Window.All<Panel>(scene), panel => panel.Background is SolidColorBrush brush
                && brush.Color == ((SolidColorBrush)Tokens.Brush("Raised")).Color && Window.All<TextBlock>(panel).Contains(title));

            // D-628: the plate fills its place to the edge. Its place is the whole column, and half
            // of the gap beyond it on both sides.
            var column = (FrameworkElement)VisualTreeHelper.GetParent(plate);
            var reach = Tokens.Get<double>("Space10");
            var left = plate.TranslatePoint(new Point(0, 0), column).X;
            Assert.Equal(-reach, left, 1);
            Assert.Equal(column.ActualWidth + 2 * reach, plate.ActualWidth, 1);
        }
        finally
        {
            OfficePlanView.TryPick = null;
        }
    });

    [Fact]
    public void A_narrow_top_line_cuts_its_words_before_the_choice_of_the_scale() => Window.Run(() =>
    {
        var scene = Plan(today: 3, norm: 5, width: 420);
        var words = Assert.Single(Window.All<TextBlock>(scene), text => text.Text.StartsWith(OfficeLook.Cards(3), StringComparison.Ordinal));
        var choice = Assert.Single(Window.All<BracketChoice>(scene));

        var wordsRight = words.TranslatePoint(new Point(words.ActualWidth, 0), scene).X;
        var choiceLeft = choice.TranslatePoint(new Point(0, 0), scene).X;
        Assert.True(wordsRight <= choiceLeft - Tokens.Get<double>("Space14") + 0.5, $"words end at {wordsRight}, the choice starts at {choiceLeft}");
        Assert.Equal(TextTrimming.CharacterEllipsis, words.TextTrimming);
    });

    /// The Plan of one environment with this many cards for today and this daily norm.
    private OfficeScene Plan(int today, int norm, double width)
    {
        Motion.TurnOff();
        var folder = Path.Combine(_home.Root, "office" + today + norm + (int)width);
        Directory.CreateDirectory(folder);
        var day = OfficeStore.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var cards = string.Join(",\n", Enumerable.Range(1, today).Select(number =>
            $$"""{ "number": {{number}}, "deck": "GAME", "title": "Card {{number}}", "when": "Today", "created": "2026-12-01T09:00:00+01:00" }"""));
        File.WriteAllText(Path.Combine(folder, "office.json"), $$"""
            {
              "day": "{{day}}",
              "dailyNorm": {{norm}},
              "decks": [{ "code": "GAME", "name": "Game" }],
              "cards": [{{cards}}]
            }
            """);
        var store = new OfficeStore(new AikoEnvironment("Main", ["main"]) { OfficeFolder = folder }, Dispatcher.CurrentDispatcher);
        var scene = new OfficeScene([store]);
        scene.Go(new OfficePlace(OfficePage.Plan));
        scene.Measure(new Size(width, 760));
        scene.Arrange(new Rect(0, 0, width, 760));
        scene.UpdateLayout();
        return scene;
    }
}
