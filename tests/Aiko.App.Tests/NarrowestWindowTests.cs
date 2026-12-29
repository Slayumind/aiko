using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// The window is 480 at its narrowest (WindowPlace.MinWidth), and with the column open its stage is 228.
/// Nothing goes past the edge there, and no word or count breaks into another one.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public sealed class NarrowestWindowTests : IDisposable
{
    /// The stage beside the open column in the narrowest window.
    private const double Stage = WindowPlace.MinWidth - 252;

    /// A page of the settings beside its menu, and a step of the first run beside the list of steps.
    private const double SettingsPage = 230;
    private const double FirstRunPage = 170;

    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Theory]
    [InlineData(PlanScale.Day)]
    [InlineData(PlanScale.Month)]
    public void The_head_of_the_plan_loses_its_words_whole_and_its_name_last(PlanScale scale) => Window.Run(() =>
    {
        OfficePlanView.TryScale = scale;
        try
        {
            var seen = new HashSet<string>();
            var scene = Office(OfficePage.Plan, Stage);
            for (var width = Stage; width <= 700; width += 4)
            {
                Lay(scene, width);
                var top = Assert.Single(Window.All<StageTop>(scene));
                var texts = top.Children.OfType<TextBlock>().ToList();
                var words = texts.Skip(1).Where(text => LaidWidth(text) > 0).ToList();
                foreach (var text in words)
                {
                    Assert.True(LaidWidth(text) >= Natural(text) - 0.5, $"{text.Text} is cut at {width}");
                    Assert.True(texts[0].ActualWidth >= Natural(texts[0]) - 0.5, $"the name is cut at {width} beside {text.Text}");
                }

                Assert.True(words.Count <= 1, $"{words.Count} counts at {width}");
                seen.Add(words.Count == 0 ? "" : words[0].Text);
            }

            // The whole words, the count alone and nothing: each has its widths.
            Assert.Equal(3, seen.Count);
        }
        finally
        {
            OfficePlanView.TryScale = PlanScale.Day;
        }
    });

    [Theory]
    [InlineData(Stage)]
    [InlineData(480)]
    [InlineData(1000)]
    public void The_panel_of_a_new_deck_keeps_the_edge_of_the_page(double width) => Window.Run(() =>
    {
        var scene = Office(OfficePage.Plan, width);
        scene.NewDeck(scene.Stores[0]);
        scene.UpdateLayout();

        var panel = Assert.Single(Window.All<OfficeNewDeckPanel>(scene));
        var under = (FrameworkElement)System.Windows.Media.VisualTreeHelper.GetParent(panel);
        var place = panel.TransformToAncestor(under).TransformBounds(new Rect(panel.RenderSize));
        Assert.True(place.Left >= OfficeParts.Gutter && place.Right <= under.ActualWidth - OfficeParts.Gutter, $"{place} in {under.ActualWidth}");
        Assert.Equal(place.Left, under.ActualWidth - place.Right, 1);
        Assert.True(place.Width <= 520);
        Assert.Empty(Window.Broken(panel));
    });

    [Fact]
    public void The_question_before_quitting_keeps_to_the_stage() => Window.Run(() =>
    {
        Motion.TurnOff();
        var question = StopQuestion.For(StopReason.Quit);
        var panel = new TerminalPanel { Width = WindowPlace.MinWidth, Height = 560 };
        var view = new TerminalView([new("Main", true, SessionCounts.None, null)], null, [], "Main", null, null, MainView.NoSessions,
            new AskView(question.Title, question.Body, question.Stop, question.Keep), null, DateTimeOffset.Now);
        panel.Show(view);
        Window.Laid(panel, WindowPlace.MinWidth);
        Assert.True(panel.ToggleColumnWhenNarrow());
        Window.Laid(panel, WindowPlace.MinWidth);

        var strip = Assert.Single(Window.All<HoldStrip>(panel));
        var cover = Assert.Single(Window.All<Grid>(panel), grid => grid.Background == Tokens.Brush("Scrim") && grid.IsAncestorOf(strip));
        var place = strip.TransformToAncestor(cover).TransformBounds(new Rect(strip.RenderSize));
        Assert.True(place.Left >= 0 && place.Right <= cover.ActualWidth, $"{place} in {cover.ActualWidth}");
        Assert.Empty(Window.Broken(cover));
    });

    [Theory]
    [InlineData(Stage)]
    [InlineData(480)]
    [InlineData(1000)]
    public void The_decks_of_the_search_stand_in_one_line(double width) => Window.Run(() =>
    {
        OfficeSearchView.TryQuery = "Card";
        try
        {
            var scene = Office(OfficePage.Search, width);

            // The deck is the text of a card row before its last one, beside the icon.
            var decks = Window.All<TextBlock>(scene).Where(text => text.Text == "Game" && Window.Shown(text)).Select(text => Math.Round(text.TranslatePoint(default, scene).X, 1)).ToList();
            Assert.Equal(4, decks.Count);
            Assert.Single(decks.Distinct());
        }
        finally
        {
            OfficeSearchView.TryQuery = null;
        }
    });

    [Theory]
    [InlineData(FirstRunPage, true)]
    [InlineData(299, true)]
    [InlineData(300, false)]
    [InlineData(600, false)]
    public void A_narrow_account_frame_has_the_value_under_its_name(double width, bool under) => Window.Run(() =>
    {
        var frame = new AccountFrame { Agent = AgentCatalog.Claude };
        var mail = frame.Row("mail");
        frame.Fill(mail, "maya@example.com");
        frame.StateRow("sign-in");
        frame.ShowState(signedIn: true, "signed in");
        Window.Laid(new Border { Width = width, Child = frame }, width);

        var name = Window.All<TextBlock>(frame).Single(text => text.Text == "mail");
        var (at, value) = (name.TranslatePoint(default, frame), mail.TranslatePoint(default, frame));
        Assert.Equal(under, value.Y >= at.Y + name.ActualHeight - 0.5);
        Assert.Equal(under, Math.Abs(value.X - at.X) < 0.5);

        // A row with nothing to say leaves with its name, at every width.
        frame.Fill(mail, "");
        Assert.Equal(Visibility.Collapsed, name.Visibility);
        Assert.Equal(Visibility.Collapsed, mail.Visibility);
    });

    /// A head is one word on most pages, and a word has no second line to go to.
    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    public void The_head_of_every_settings_page_fits(string language) => Window.Run(() =>
    {
        var (culture, wide) = (CultureInfo.CurrentUICulture, Head.WidthForSnapshot);
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(language);
            Head.WidthForSnapshot = WindowPlace.MinWidth;
            foreach (var words in new[] { Strings.NavGeneral, Strings.NavPersonality, Strings.NavPrivacy, Strings.NavTerminal })
            {
                var head = new Head { Text = words };
                head.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Assert.InRange(head.DesiredSize.Width, 1, SettingsPage);
            }
        }
        finally
        {
            (CultureInfo.CurrentUICulture, Head.WidthForSnapshot) = (culture, wide);
        }
    });

    /// The letters of a head follow the width of its window, so the page stands in a real one.
    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    public void The_head_of_the_personality_page_stands_under_the_face_where_it_has_no_room(string language) => Window.Run(() => Window.Behind(() =>
    {
        var before = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo(language);
        var page = new PersonalityPage(new EnvironmentsEditor()) { HorizontalAlignment = HorizontalAlignment.Left };
        var window = new System.Windows.Window { Left = -10000, Top = -10000, Width = WindowPlace.MinWidth, Height = 700, ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None, Content = page };
        try
        {
            window.Show();
            foreach (var width in new[] { SettingsPage, 190, 400 })
            {
                page.Width = width;
                window.UpdateLayout();
                var head = Window.All<Head>(page).First();
                var (start, end) = (head.TranslatePoint(default, page).X, head.TranslatePoint(new Point(head.ActualWidth, 0), page).X);
                Assert.True(end <= width, $"the head ends at {end} of {width}");
                Assert.True(width is not 190 || start < 1, $"the head starts at {start} of {width}");
                Assert.True(width is not 400 || start > 1, $"the head starts at {start} of {width}");
            }
        }
        finally
        {
            window.Close();
            CultureInfo.CurrentUICulture = before;
        }
    }));

    [Fact]
    public void The_first_run_in_the_narrowest_window_shows_every_language() => Window.Run(() =>
    {
        var page = new ChecklistPage(Aiko.Core.ChecklistItem.FirstAccount, steps: true);
        Window.Laid(page, FirstRunPage);

        var choice = Window.All<BracketChoice>(page).First();
        foreach (var word in Window.All<TextBlock>(choice))
        {
            var right = word.TranslatePoint(new Point(word.ActualWidth, 0), page).X;
            Assert.True(right <= FirstRunPage + 0.5, $"{Window.Words(word)} ends at {right}");
        }
    });

    /// The view and the scale of the dashboard are one group: on one line, or one under the other at the left
    /// edge. The first used to stay at the right end of a line and the second went to the start of the next.
    [Theory]
    [InlineData("en", false)]
    [InlineData("en", true)]
    [InlineData("ru", false)]
    [InlineData("ru", true)]
    public void The_two_choices_of_the_dashboard_stay_together(string language, bool spend) => Window.Run(() =>
    {
        var before = CultureInfo.CurrentUICulture;
        (CultureInfo.CurrentUICulture, OfficeDashboardView.TrySpend) = (new CultureInfo(language), spend);
        try
        {
            var scene = Office(OfficePage.Dashboard, Stage);
            for (var width = Stage; width <= 900; width += 4)
            {
                Lay(scene, width);
                var top = Window.All<StageTop>(scene).First();
                var choices = Window.All<BracketChoice>(top).ToList();
                Assert.Equal(2, choices.Count);
                var (first, second) = (choices[0].TranslatePoint(default, top), choices[1].TranslatePoint(default, top));
                var end = second.X + choices[1].ActualWidth;
                Assert.True(Math.Abs(first.Y - second.Y) < 0.5 || (first.X < 0.5 && second.X < 0.5), $"the choices stand at {first} and {second} of {width}");
                Assert.True(first.X < 0.5 || Math.Abs(end - top.ActualWidth) < 0.5, $"the choices start at {first.X} and end at {end} of {top.ActualWidth}, in {width}");
            }
        }
        finally
        {
            (CultureInfo.CurrentUICulture, OfficeDashboardView.TrySpend) = (before, false);
        }
    });

    /// The word under the picture of the tray touched the frame of the island once the island went under it.
    [Theory]
    [InlineData(SettingsPage, 10)]
    [InlineData(400, 0)]
    public void The_two_places_of_the_window_stand_apart_on_two_lines(double width, double gap) => Window.Run(() =>
    {
        var page = new GeneralPage();
        Window.Laid(page, width);
        var (tray, island) = (page.PlaceTray, page.PlaceIsland);
        var place = (FrameworkElement)System.Windows.Media.VisualTreeHelper.GetParent(tray);
        var second = island.TranslatePoint(default, place).Y;
        Assert.Equal(gap == 0 ? 0 : tray.ActualHeight + gap, second, 0.5);

        // No room is left under the row, on one line or on two.
        var under = (FrameworkElement)System.Windows.Media.VisualTreeHelper.GetChild(page.Content as DependencyObject, 4);
        Assert.Equal(second + island.ActualHeight + under.Margin.Top, under.TranslatePoint(default, place).Y, 0.5);
    });

    /// Beside «change» three letters of the release were left. Now the name is whole at every width, and the
    /// two share a line only where both fit.
    [Theory]
    [InlineData("en", "Garden Planner on phones")]
    [InlineData("ru", "Перенос расписания студии")]
    public void The_release_of_a_card_is_named_whole(string language, string release) => Window.Run(() =>
    {
        var before = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo(language);
        try
        {
            Motion.TurnOff();
            const string Criterion = "The plan of a week opens on a phone with no network";
            var folder = Path.Combine(_home.Root, "release");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "office.json"), $$"""
                {
                  "decks": [{ "code": "GAME", "name": "Game" }],
                  "cards": [{ "number": 1, "deck": "GAME", "title": "The card", "release": 1, "criterion": 1, "created": "2026-12-01T09:00:00+01:00" }],
                  "releases": [{ "number": 1, "deck": "GAME", "name": "{{release}}", "order": 0, "criteria": [{ "id": 1, "text": "{{Criterion}}" }] }]
                }
                """);
            var store = new OfficeStore(new AikoEnvironment("Main", ["main"]) { OfficeFolder = folder }, Dispatcher.CurrentDispatcher);
            var page = new OfficeCardPage(new OfficeScene([store]), store, 1, () => { });
            foreach (var (width, oneLine) in new[] { (200.0, false), (280.0, false), (700.0, true) })
            {
                Window.Laid(page, width);
                TextBlock Part(string words) => Window.All<TextBlock>(page).Single(text => text.Text == words);
                var name = Part(release);
                var line = (FrameworkElement)System.Windows.Media.VisualTreeHelper.GetParent(name);
                var rows = name.ActualHeight / name.LineHeight;
                Assert.True(name.ActualWidth * Math.Round(rows) >= Natural(name) - 1, $"the name has {rows} lines of {name.ActualWidth} in {width}");
                Assert.Empty(Window.Broken(line));

                var (criterion, change) = (Part(Criterion), Part(Strings.OfficeChangeRelease));

                var (first, second, last) = (name.TranslatePoint(default, line), criterion.TranslatePoint(default, line), change.TranslatePoint(default, line));
                if (oneLine)
                {
                    Assert.Equal(1, Math.Round(rows));
                    var places = $"{first}, {second} and {last}, the criterion {criterion.ActualWidth} of {line.ActualWidth}";
                    Assert.True(Math.Abs(first.Y - second.Y) < 0.5 && Math.Abs(second.Y - last.Y) < 0.5, places);
                    Assert.True(Math.Abs(line.ActualWidth - last.X - change.ActualWidth) < 0.5, places);
                    Assert.True(second.X + criterion.ActualWidth <= last.X, places);
                }
                else
                {
                    Assert.Equal((0.0, 0.0), (second.X, last.X));
                    Assert.Equal(name.ActualHeight, second.Y, 0.5);
                    Assert.Equal(1, Math.Round(criterion.ActualHeight / criterion.LineHeight));
                    Assert.Equal(second.Y + criterion.ActualHeight, last.Y, 0.5);
                }
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    });

    /// The second line of a place in the menu ends with its state: cut, it did not say whether the voice is on.
    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    public void The_menu_of_the_settings_says_the_state_whole(string language) => Window.Run(() =>
    {
        var before = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo(language);
        try
        {
            var panel = new SettingsPanel(SettingsPanel.GeneralPageKey) { Width = WindowPlace.MinWidth, Height = 900 };
            Window.Laid(panel, WindowPlace.MinWidth);
            Window.Laid(panel, WindowPlace.MinWidth);
            Assert.Equal(200, panel.NavColumn.ActualWidth);
            var state = Window.All<TextBlock>(panel.Nav).Single(text => text.Text == Strings.NavVoiceOff);
            Assert.Equal(TextTrimming.None, state.TextTrimming);
            Assert.True(Natural(state) <= state.ActualWidth + 0.5 || state.ActualHeight > state.FontSize * 2, $"{state.ActualWidth} by {state.ActualHeight}");
            Assert.Empty(Window.Broken(panel.Nav));
            panel.Leave();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    });

    /// «Ctrl» ended a line and «+Shift+K» began the next one: two keys that nobody has.
    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    public void The_keys_in_the_words_of_the_window_stay_on_one_line(string language) => Window.Run(() =>
    {
        var before = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo(language);
        try
        {
            Motion.TurnOff();
            var panel = new TerminalPanel { Height = 560 };
            panel.Show(new TerminalView([new("Main", true, SessionCounts.None, null)], null, [], "Main", null, null, MainView.NoSessions, null, null, DateTimeOffset.Now));
            for (var width = WindowPlace.MinWidth; width <= 1400; width += 20)
            {
                panel.Width = width;
                Window.Laid(panel, width);
                var body = Window.All<TextBlock>(panel).Single(text => text.Text == Strings.TerminalEmptyBody);
                Assert.True(Window.OnOneLine(body, InputMap.Key(InputAction.Search)), $"the search breaks in a window of {width}");
                Assert.True(Window.OnOneLine(body, InputMap.Key(InputAction.ToSession)), $"the new agent breaks in a window of {width}");
            }

            // A line of the settings, and the key with the arrows of an empty column.
            foreach (var (words, action) in new[] { (Strings.VoiceToggleWhat, InputAction.Dictate), (Strings.DeckEmptyToday, InputAction.Step) })
            {
                var text = PlanLook.Small(words, "Muted");
                text.TextWrapping = TextWrapping.Wrap;
                for (var width = 150; width <= 700; width += 5)
                {
                    Window.Laid(text, width);
                    Assert.True(Window.OnOneLine(text, InputMap.Key(action)), $"{InputMap.Key(action)} breaks at {width}");
                }
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    });

    /// The field stands in Later, past the edge of a narrow window. By the key the focus brings it into
    /// sight; a click on the pair of the line has to do the same.
    [Theory]
    [InlineData(Stage)]
    [InlineData(480)]
    [InlineData(1000)]
    public void The_field_of_a_new_card_comes_into_sight(double width) => Window.Run(() => Window.Behind(() =>
    {
        var scene = Office(OfficePage.Plan, width);
        var window = new System.Windows.Window { Left = -10000, Top = -10000, Width = width, Height = 700, ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None, Content = scene };
        try
        {
            window.Show();
            scene.Go(new OfficePlace(OfficePage.Deck, "GAME", Environment: "Main"));
            scene.UpdateLayout();
            var pair = Window.All<TextBlock>(scene.ScreenKeys!).First(text => text.Text == Strings.DeckKeyNewCard);
            pair.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseUpEvent });
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            var field = Assert.Single(Window.All<TextBox>(scene));
            var (start, end) = (field.TranslatePoint(default, scene).X, field.TranslatePoint(new Point(field.ActualWidth, 0), scene).X);
            Assert.True(start >= OfficeParts.Gutter - 0.5, $"the field starts at {start} of {width}");
            // A stage narrower than a column keeps its left gutter, as for a chosen card.
            Assert.True(end <= width + 0.5 || Math.Abs(start - OfficeParts.Gutter) < 0.5, $"the field stands from {start} to {end} of {width}");
        }
        finally
        {
            window.Close();
        }
    }));

    /// The width a text got; words that left their line have no place at all.
    private static double LaidWidth(TextBlock text) => LayoutInformation.GetLayoutSlot(text).Width;

    private static double Natural(TextBlock text)
    {
        var alone = new TextBlock { Text = text.Text, FontFamily = text.FontFamily, FontSize = text.FontSize, FontWeight = text.FontWeight };
        alone.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return alone.DesiredSize.Width;
    }

    /// A screen of an Office of two environments with a card on each place of the row.
    private OfficeScene Office(OfficePage page, double width)
    {
        Motion.TurnOff();
        var day = OfficeStore.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var number = 0;
        var cards = string.Join(",\n", new[] { "Today", "Tomorrow", "Week", "Later" }.Select(when =>
            $$"""{ "number": {{++number}}, "deck": "GAME", "title": "Card {{number}}", "when": "{{when}}", "created": "2026-12-01T09:00:00+01:00" }"""));
        var stores = new[] { "Main", "Other" }.Select(name =>
        {
            var folder = Path.Combine(_home.Root, "narrow" + name);
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "office.json"), $$"""
                {
                  "day": "{{day}}",
                  "dailyNorm": 3,
                  "decks": [{ "code": "GAME", "name": "Game" }],
                  "cards": [{{(name == "Main" ? cards : "")}}]
                }
                """);
            return new OfficeStore(new AikoEnvironment(name, [name]) { OfficeFolder = folder }, Dispatcher.CurrentDispatcher);
        });
        var scene = new OfficeScene([.. stores]);
        scene.Go(new OfficePlace(page));
        Lay(scene, width);
        return scene;
    }

    private static void Lay(OfficeScene scene, double width)
    {
        scene.Measure(new Size(width, 760));
        scene.Arrange(new Rect(0, 0, width, 760));
        scene.UpdateLayout();
    }
}
