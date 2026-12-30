using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Aiko.Checks;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// The frame of the settings and the pages "General" and "Window" in the look of Keyline, with every
/// action they had before.
public sealed class SettingsLookTests : IDisposable
{
    private readonly TestHome _home = new();

    /// The key and the model of this computer never reach a test.
    public SettingsLookTests()
    {
        SettingsScene.Key = "";
        SettingsScene.Model = new ModelState(Ready: false, Running: false, Failed: false, 0);
    }

    public void Dispose()
    {
        SettingsScene.Key = null;
        SettingsScene.Model = null;
        SettingsScene.VoiceEngine = null;
        SettingsScene.SpeechModel = null;
        _home.Dispose();
    }

    [Theory]
    [InlineData(SettingsPanel.GeneralPageKey)]
    [InlineData(SettingsPanel.TerminalPageKey)]
    [InlineData(SettingsPanel.PersonalityPageKey)]
    [InlineData(SettingsPanel.PrivacyPageKey)]
    public void A_page_opens_with_a_large_head_of_the_set(string page)
    {
        SettingsStore.SaveEnvironments(new EnvironmentSettings([new AikoEnvironment("Garden", [System.IO.Path.Combine(_home.Root, ".claude")])]));
        InPanel(page, panel =>
        {
            var head = Assert.Single(Window.All<Head>(Page(panel)));
            Assert.False(head.Small);
            Assert.Equal(page, panel.CurrentPage);
            var face = page == SettingsPanel.PersonalityPageKey ? 44 + 14 : 0;
            Assert.Equal(20 + face, head.TranslatePoint(default, Scroll(panel)).X, 0.5);
        });
    }

    [Fact]
    public void The_language_is_picked_among_words_in_brackets() => InPanel(SettingsPanel.GeneralPageKey, panel =>
    {
        var before = Strings.Language;
        try
        {
            var page = (GeneralPage)Page(panel);
            var choice = Assert.IsType<BracketChoice>(page.LanguageHost.Content);
            Assert.Equal(3, choice.Words.Count);
            var english = Window.All<Button>(choice).Last();
            english.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.Equal(AikoLanguage.English, SettingsStore.Load().Language);
        }
        finally
        {
            LanguageChoice.Apply(before == StringLanguage.Russian ? AikoLanguage.Russian : AikoLanguage.English);
        }
    });

    [Fact]
    public void Saved_lands_at_the_right_of_the_keys_line_and_leaves_no_room_when_it_is_gone() => InPanel(SettingsPanel.GeneralPageKey, panel =>
    {
        var line = Assert.Single(Window.All<KeysLine>(panel));
        var saved = Assert.IsType<SavedMark>(line.Said);
        Assert.Equal(Visibility.Collapsed, saved.Visibility);

        var page = (GeneralPage)Page(panel);
        page.TerminalAtStartup.IsChecked = true;
        panel.UpdateLayout();

        Assert.True(SettingsStore.Load().OpenTerminalAtStartup);
        Assert.Equal(Visibility.Visible, saved.Visibility);
        PointerDoor.Pump(Motion.Screen.TimeSpan + TimeSpan.FromMilliseconds(100));
        Assert.Equal(line.ActualWidth - Tokens.Get<double>("PageGutter"), saved.TranslatePoint(new Point(saved.ActualWidth, 0), line).X, 1);
        PointerDoor.Pump(TimeSpan.FromSeconds(2.2));
        Assert.Equal(Visibility.Collapsed, saved.Visibility);
    });

    [Fact]
    public void The_focus_of_a_menu_row_stands_inside_the_row() => InPanel(SettingsPanel.GeneralPageKey, panel =>
    {
        var rows = Menu(panel);
        Assert.NotEmpty(rows);
        Assert.All(rows, row => Assert.Same(Widgets.FocusInside, row.FocusVisualStyle));

        var ring = new Control { Style = Widgets.FocusInside, Width = 100, Height = 40 };
        Window.Laid(new Grid { Children = { ring } });
        Assert.All(Window.All<Border>(ring), line => Assert.Equal(new Rect(0, 0, 100, 40), line.TransformToAncestor(ring).TransformBounds(new Rect(line.RenderSize))));
    });

    [Fact]
    public void The_menu_gets_narrower_in_a_narrow_window() => InPanel(SettingsPanel.GeneralPageKey, panel =>
    {
        // As wide as the list of sessions: the settings open over it, and the line beside the two stays.
        Assert.Equal(Aiko.Core.Series.PaneWidths.Default(Aiko.Core.Series.Pane.Sessions), panel.NavColumn.ActualWidth);
        Size(panel, 640);
        Assert.Equal(200, panel.NavColumn.ActualWidth);
    });

    [Fact]
    public void The_voice_engine_is_a_choice_and_shows_only_what_belongs_to_it() => InPanel(SettingsPanel.TerminalPageKey, panel =>
    {
        var page = (TerminalPage)Page(panel);
        Assert.Equal(Visibility.Visible, page.LocalPanel.Visibility);
        Assert.Equal(Visibility.Collapsed, page.CloudPanel.Visibility);

        Word(page.EngineChoice, Strings.VoiceCloudTitle).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

        Assert.Equal(VoiceEngine.OpenAI, SettingsStore.Load().VoiceEngine);
        Assert.Equal(Visibility.Collapsed, page.LocalPanel.Visibility);
        Assert.Equal(Visibility.Visible, page.CloudPanel.Visibility);
        Assert.Equal("[" + Strings.VoiceCloudTitle + "]", ((TextBlock)Word(page.EngineChoice, Strings.VoiceCloudTitle).Content).Text);
    });

    /// tinyasr is inside Aiko: a line and nothing to download or to remove. Whisper is a download, with its
    /// size and its question. Voice input is off here, so nothing downloads.
    [Fact]
    public void The_model_of_this_computer_is_a_choice_and_the_page_follows_it()
    {
        // The real files: tinyasr is next to the tests, and the home of a test has no Whisper.
        SettingsScene.Model = null;
        InPanel(SettingsPanel.TerminalPageKey, panel =>
        {
            var page = (TerminalPage)Page(panel);
            Inside();

            Word(page.ModelChoice, VoiceModel.Whisper.Title).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.Equal(VoiceModel.Whisper.Id, SettingsStore.Load().VoiceLocalModel);
            Assert.Equal("[" + VoiceModel.Whisper.Title + "]", ((TextBlock)Word(page.ModelChoice, VoiceModel.Whisper.Title).Content).Text);
            Assert.Contains("465", page.ModelLine.Text);
            Assert.NotNull(page.ModelPair.Content);
            Assert.NotNull(page.ModelQuestionHost.Content);
            Assert.False(ModelDownload.Of(VoiceModel.Whisper)!.Running);

            Word(page.ModelChoice, VoiceModel.TinyAsr.Title).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.Equal(VoiceModel.TinyAsr.Id, SettingsStore.Load().VoiceLocalModel);
            Inside();

            void Inside()
            {
                Assert.Equal("[" + VoiceModel.TinyAsr.Title + "]", ((TextBlock)Word(page.ModelChoice, VoiceModel.TinyAsr.Title).Content).Text);
                Assert.Equal(Strings.VoiceModelInside, page.ModelLine.Text);
                Assert.Null(page.ModelPair.Content);
                Assert.Null(page.ModelQuestionHost.Content);
                Assert.Equal(Visibility.Collapsed, page.Track.Visibility);
            }
        });
    }

    /// An antivirus may take the library away: the page says so and names the other model.
    [Fact]
    public void A_model_inside_Aiko_that_does_not_start_says_what_to_do()
    {
        SettingsScene.Model = new ModelState(Ready: false, Running: false, Failed: false, 0);
        InPanel(SettingsPanel.TerminalPageKey, panel =>
        {
            var page = (TerminalPage)Page(panel);
            Assert.Equal(Strings.VoiceModelBroken, page.ModelLine.Text);
            Assert.Contains(VoiceModel.Whisper.Title, page.ModelLine.Text);
            Assert.Equal(Tokens.Colour("CautionColor"), ((SolidColorBrush)page.ModelLine.Foreground).Color);
        });
    }

    /// whisper needs the Visual C++ runtime, which a clean Windows does not have. The page says so and
    /// offers no download of 465 MB that nothing could read.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_model_whose_program_does_not_start_is_not_offered_for_download(bool downloaded)
    {
        SettingsScene.SpeechModel = VoiceModel.Whisper;
        SettingsScene.Model = new ModelState(Ready: downloaded, Running: false, Failed: false, 0, Starts: false);
        InPanel(SettingsPanel.TerminalPageKey, panel =>
        {
            var page = (TerminalPage)Page(panel);
            Assert.Equal(Strings.VoiceModelNeedsRuntime, page.ModelLine.Text);
            Assert.Equal(Tokens.Colour("CautionColor"), ((SolidColorBrush)page.ModelLine.Foreground).Color);
            Assert.Equal(downloaded, page.ModelPair.Content is not null);
        });
    }

    [Fact]
    public void Every_word_of_a_choice_is_a_stop_of_the_keyboard() => InPanel(SettingsPanel.TerminalPageKey, panel =>
    {
        var page = (TerminalPage)Page(panel);
        foreach (var host in new[] { page.ZoomSteps, page.SpeechChoice, page.EngineChoice, page.ModelChoice })
        {
            var choice = (BracketChoice)host.Content;
            var words = Window.All<Button>(choice).ToList();
            Assert.Equal(choice.Words.Count, words.Count);
            Assert.All(words, word => Assert.True(word.Focusable && word.IsTabStop && word.FocusVisualStyle is not null));
        }
    });

    [Theory]
    [InlineData(true, false, false, 100, false, "Muted")]
    [InlineData(false, true, false, 40, true, "Muted")]
    [InlineData(false, false, false, 40, true, "Muted")]
    [InlineData(false, false, true, 0, false, "Caution")]
    [InlineData(false, false, false, 0, false, "Muted")]
    public void The_model_says_its_state_and_a_part_of_it_has_a_bar(bool ready, bool running, bool failed, int percent, bool bar, string tone)
    {
        SettingsScene.SpeechModel = VoiceModel.Whisper;
        SettingsScene.Model = new ModelState(ready, running, failed, VoiceModel.Whisper.Bytes * percent / 100);
        InPanel(SettingsPanel.TerminalPageKey, panel =>
        {
            var page = (TerminalPage)Page(panel);
            Assert.Equal(bar ? Visibility.Visible : Visibility.Collapsed, page.Track.Visibility);
            Assert.Equal(Tokens.Colour(tone + "Color"), ((SolidColorBrush)page.ModelLine.Foreground).Color);
            Assert.NotEmpty(page.ModelLine.Text);
        });
    }

    /// Del asks and removes nothing: the hold of the strip does. The question is closed again here, so
    /// the test never touches the key or the model of this computer.
    [Theory]
    [InlineData(VoiceEngine.Local)]
    [InlineData(VoiceEngine.OpenAI)]
    public void Del_asks_before_the_model_or_the_key_goes_and_its_letter_does_not(VoiceEngine engine)
    {
        SettingsScene.VoiceEngine = engine;
        SettingsScene.SpeechModel = VoiceModel.Whisper;
        SettingsScene.Model = new ModelState(Ready: true, Running: false, Failed: false, VoiceModel.Whisper.Bytes);
        SettingsScene.Key = "sk-made-up-0000";
        InPanel(SettingsPanel.TerminalPageKey, panel =>
        {
            var page = (TerminalPage)Page(panel);
            Press(engine == VoiceEngine.Local ? System.Windows.Input.Key.M : System.Windows.Input.Key.K);
            Assert.Null(page.Keys.Asking);

            Press(System.Windows.Input.Key.Delete);
            Assert.Equal(engine == VoiceEngine.Local ? Strings.SettingsKeyRemoveModel : Strings.SettingsKeyRemoveKey, page.Keys.Asking?.Verb);
            page.Keys.Cancel();

            void Press(System.Windows.Input.Key key) =>
                page.Keys.KeyDown(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(page)!, 0, key));
        });
    }

    [Fact]
    public void A_wrong_key_stays_in_the_field_with_the_reason_until_the_next_letter() => InPanel(SettingsPanel.TerminalPageKey, panel =>
    {
        var page = (TerminalPage)Page(panel);
        Word(page.EngineChoice, Strings.VoiceCloudTitle).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        page.UpdateLayout();
        Assert.Equal(0, page.KeyBox.TranslatePoint(default, page.NewKey).X, 1);
        Assert.Equal(320, page.KeyBox.ActualWidth, 1);
        page.KeyBox.Password = "abc";
        page.KeyBox.RaiseEvent(new System.Windows.Input.KeyEventArgs(
            System.Windows.Input.Keyboard.PrimaryDevice, new FakeSource(), 0, System.Windows.Input.Key.Enter)
        { RoutedEvent = UIElement.KeyDownEvent });

        Assert.Equal("abc", page.KeyBox.Password);
        Assert.Equal(Strings.VoiceKeyBad, page.KeyProblem.Text);
        Assert.Equal(Visibility.Visible, page.KeyProblem.Visibility);
        Assert.Equal(Tokens.Colour("CautionColor"), ((SolidColorBrush)page.KeyProblem.Foreground).Color);

        page.KeyBox.Password = "abcd";
        Assert.Equal(Visibility.Collapsed, page.KeyProblem.Visibility);
    });

    [Fact]
    public void Pairs_stand_at_the_right_edge_or_under_the_words_when_there_is_no_room() => Window.Run(() =>
    {
        var words = new TextBlock { Text = string.Join(' ', Enumerable.Repeat("garden", 20)), TextWrapping = TextWrapping.Wrap };
        var pairs = new Border { Width = 150, Height = 16 };
        var line = new PairLine { Children = { words, pairs } };

        Laid(line, 600);
        Assert.False(line.Under);
        Assert.Equal(600, pairs.TranslatePoint(new Point(150, 0), line).X, 0.5);

        Laid(line, 350);
        Assert.True(line.Under);
        Assert.Equal(new Point(0, words.ActualHeight), pairs.TranslatePoint(default, line));

        // A short word needs no more than its own room.
        words.Text = "garden";
        Laid(line, 350);
        Assert.False(line.Under);
    });

    [Fact]
    public void A_slot_is_two_ends_of_a_frame_and_no_whole_line() => Window.Run(() =>
    {
        var slot = new Button { Style = (Style)OfficeParts.Controls["Slot"], Content = "+ garden", Width = 200 };
        Window.Laid(slot);
        var ends = Window.All<PixelBorder>(slot).ToList();
        Assert.Equal(2, ends.Count);
        Assert.All(ends, end => Assert.Equal(Tokens.Get<double>("SlotCorner"), end.ActualWidth));
        Assert.All(ends, end => Assert.Equal(slot.ActualHeight, end.ActualHeight));
        Assert.All(ends, end => Assert.Equal(Tokens.Colour("HairlineColor"), ((SolidColorBrush)end.BorderBrush).Color));

        PointerDoor.Enter(slot);
        PointerDoor.Pump(Motion.Hover.TimeSpan + TimeSpan.FromMilliseconds(100));
        Assert.All(ends, end => Assert.Equal(Tokens.Colour("MutedColor"), ((SolidColorBrush)end.BorderBrush).Color));
    });

    /// A row of the menu grows one step brighter under the mouse, both of its lines, as every row of the window.
    [Fact]
    public void A_row_of_the_menu_lights_up_under_the_mouse() => InPanel(SettingsPanel.GeneralPageKey, panel =>
    {
        PointerDoor.Pump(TimeSpan.FromMilliseconds(100));
        var row = Window.All<RadioButton>(panel.Nav).First(item => item.IsChecked != true && Window.All<TextBlock>(item).Count() == 2);
        Assert.Equal(["MutedColor", "QuietTextColor"], Tones(row));

        PointerDoor.Enter(row);
        PointerDoor.Pump(Motion.Hover.TimeSpan + TimeSpan.FromMilliseconds(100));
        Assert.Equal(["InkColor", "MutedColor"], Tones(row));
    });

    /// Words given as an element light up with their control, as a string does.
    [Theory]
    [InlineData("Slot", "QuietTextColor", "MutedColor")]
    [InlineData("Tick", "MutedColor", "InkColor")]
    public void Words_given_as_an_element_light_up_with_their_control(string style, string rest, string lit) => Window.Run(() =>
    {
        var words = new TextBlock { Text = "garden" };
        ContentControl control = style == "Tick" ? new CheckBox() : new Button();
        control.Style = (Style)OfficeParts.Controls[style];
        control.Content = words;
        Window.Laid(control);
        Assert.Equal(Tokens.Colour(rest), ((SolidColorBrush)words.Foreground).Color);

        PointerDoor.Enter(control);
        PointerDoor.Pump(Motion.Hover.TimeSpan + TimeSpan.FromMilliseconds(100));
        Assert.Equal(Tokens.Colour(lit), ((SolidColorBrush)words.Foreground).Color);
    });

    private static List<string> Tones(DependencyObject part) =>
        [.. Window.All<TextBlock>(part).Select(text => new[] { "InkColor", "MutedColor", "QuietTextColor" }.FirstOrDefault(tone => Tokens.Colour(tone) == ((SolidColorBrush)text.Foreground).Color) ?? text.Foreground.ToString(System.Globalization.CultureInfo.InvariantCulture))];

    private static void InPanel(string page, Action<SettingsPanel> test) => Window.Run(() =>
    {
        var panel = new SettingsPanel(page);
        using var source = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("settings") { Width = 1000, Height = 1200, WindowStyle = 0 })
        {
            RootVisual = new System.Windows.Documents.AdornerDecorator { Child = panel },
        };
        Size(panel, 1000);
        test(panel);
        panel.Leave();
    });

    private static void Size(SettingsPanel panel, double width)
    {
        panel.Width = width;
        panel.Height = 1200;
        panel.UpdateLayout();
    }

    private static void Laid(PairLine line, double width)
    {
        line.Measure(new Size(width, double.PositiveInfinity));
        line.Arrange(new Rect(0, 0, width, line.DesiredSize.Height));
        line.UpdateLayout();
    }

    private static FrameworkElement Page(SettingsPanel panel) => (FrameworkElement)panel.PageHost.Content;

    private static ScrollViewer Scroll(SettingsPanel panel) => Window.All<ScrollViewer>(panel).Last(scroll => scroll.IsAncestorOf(panel.PageHost));

    private static List<RadioButton> Menu(SettingsPanel panel) => [.. panel.Nav.Children.OfType<RadioButton>()];

    private static Button Word(ContentControl host, string word) =>
        Window.All<Button>((BracketChoice)host.Content).Single(button => AutomationProperties.GetName(button) == word);

    private sealed class FakeSource : PresentationSource
    {
        public override Visual RootVisual { get; set; } = new DrawingVisual();

        public override bool IsDisposed => false;

        protected override CompositionTarget? GetCompositionTargetCore() => null;
    }
}
