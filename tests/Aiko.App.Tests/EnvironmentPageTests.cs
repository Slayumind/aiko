using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using Aiko.Checks;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.App.Tests;

/// The page of an environment, used through the events of its own controls: no real mouse and no real
/// keyboard, in a home folder of its own.
public sealed class EnvironmentPageTests : IDisposable
{
    private readonly TestHome _home = new();

    public EnvironmentPageTests() => SettingsStore.SaveEnvironments(new EnvironmentSettings(
    [
        new AikoEnvironment("Garden", [Folder("")]),
        new AikoEnvironment("Work", [Folder("-work")]),
    ]));

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Enter_in_the_name_renames_the_environment_keeps_its_command_and_offers_the_new_one() => OnPage(page =>
    {
        PutCommands();
        var command = Second().Command;

        page.NameBox.Text = "Studio";
        Assert.Equal("Work", Second().Name);
        Press(page.NameBox, Key.Enter);

        Assert.Equal("Studio", Second().Name);
        Assert.Equal(command, Second().Command);
        Assert.True(page.SuggestionPanel.IsOpen);
        Assert.False(page.NameProblemPanel.IsOpen);
    });

    [Fact]
    public void Before_the_commands_are_installed_the_command_follows_the_name() => OnPage(page =>
    {
        page.NameBox.Text = "Studio";
        Press(page.NameBox, Key.Enter);

        Assert.Equal("Studio", Second().Name);
        Assert.Equal(LaunchCommand.FromEnvironmentName("Studio"), Second().Command);
        Assert.False(page.SuggestionPanel.IsOpen);
    });

    [Fact]
    public void Leaving_the_name_renames_the_environment() => OnPage(page =>
    {
        PutCommands();
        page.NameBox.Text = "Studio";
        page.NameBox.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, page.NameBox, page.CommandBox)
        {
            RoutedEvent = Keyboard.LostKeyboardFocusEvent,
        });

        Assert.Equal("Studio", Second().Name);
        Assert.True(page.SuggestionPanel.IsOpen);
    });

    /// A name with nothing beside it says nothing, so an account that is not known shows neither row.
    [Fact]
    public void An_unknown_email_or_plan_has_no_row() => OnPage(page =>
    {
        var names = Window.All<TextBlock>(page.Claude).Where(text => text.Visibility == Visibility.Visible).Select(text => text.Text).ToList();
        Assert.DoesNotContain(Strings.EmailLabel, names);
        Assert.DoesNotContain(Strings.PlanLabel, names);
        Assert.Contains(Strings.AccountFolderLabel, names);
    });

    /// Esc is the key of the window: the page leaves it alone, and the window closes the settings. What
    /// was typed is applied on the way out (D-179).
    [Fact]
    public void Esc_in_the_name_goes_to_the_window_and_the_name_is_applied_when_the_page_is_left() => OnPage(page =>
    {
        page.NameBox.Text = "Studio";
        Assert.False(Press(page.NameBox, Key.Escape));
        Assert.Equal("Work", Second().Name);

        page.Leave();
        Assert.Equal("Studio", Second().Name);
    });

    [Theory]
    [InlineData("")]
    [InlineData("garden")]
    public void A_name_that_does_not_fit_stays_in_the_field_with_the_reason(string name) => OnPage(page =>
    {
        page.NameBox.Text = name;
        Press(page.NameBox, Key.Enter);

        Assert.Equal("Work", Second().Name);
        Assert.Equal(name, page.NameBox.Text);
        Assert.True(page.NameProblemPanel.IsOpen);
    });

    [Fact]
    public void Every_tick_of_the_settings_has_a_name_for_a_screen_reader() => Window.Run(() =>
    {
        foreach (var at in new[] { SettingsPanel.GeneralPageKey, SettingsPanel.TerminalPageKey, SettingsPanel.PersonalityPageKey, SettingsPanel.PrivacyPageKey, EnvironmentKey() })
        {
            In(new SettingsPanel(at), panel =>
            {
                var ticks = Window.All<CheckBox>(panel).ToList();
                Assert.NotEmpty(ticks);
                Assert.All(ticks, tick => Assert.False(string.IsNullOrWhiteSpace(new CheckBoxAutomationPeer(tick).GetName()), $"{at}: a tick has no name"));
            });
        }
    });

    [Fact]
    public void No_folder_is_chosen_at_first_so_Del_asks_about_the_environment() => OnPage(() => Bind(), page =>
    {
        Assert.All(Folders(page), row => Assert.False(row.Chosen));
        Assert.Equal([SettingsKeys.RemoveEnvironment.Verb], Open(page, InputAction.Delete));

        Click(Folders(page)[0]);
        Assert.True(Folders(page)[0].Chosen);
        Assert.Equal([SettingsKeys.Unbind.Verb], Open(page, InputAction.Delete));

        Click(Folders(page)[0]);
        Assert.All(Folders(page), row => Assert.False(row.Chosen));
        Assert.Equal([SettingsKeys.RemoveEnvironment.Verb], Open(page, InputAction.Delete));
    });

    [Fact]
    public void Another_chosen_folder_closes_the_question_about_the_first() => OnPage(() => Bind(), page =>
    {
        Click(Folders(page)[0]);
        ((SettingsQuestion)page.UnbindHost.Content).Ask();
        Assert.NotNull(page.Keys.Asking);

        Click(Folders(page)[1]);
        Assert.Null(page.Keys.Asking);
        Assert.True(Folders(page)[1].Chosen);
    });

    [Fact]
    public void After_a_folder_is_unbound_its_neighbour_is_chosen() => OnPage(() => Bind("Work", "D:\\a", "D:\\b", "D:\\c"), page =>
    {
        Click(Folders(page)[1]);
        Unbind(page);
        Assert.Equal(["D:\\a", "D:\\c"], Folders(page).Select(row => row.Words));
        Assert.True(Folders(page)[1].Chosen);
        Assert.Equal([SettingsKeys.Unbind.Verb], Open(page, InputAction.Delete));

        Unbind(page);
        Assert.True(Assert.Single(Folders(page)).Chosen);
        Assert.Equal([SettingsKeys.Unbind.Verb], Open(page, InputAction.Delete));
    });

    /// One Del too many after the last folder must not ask about the whole environment.
    [Fact]
    public void After_the_last_folder_Del_asks_nothing_until_the_person_leaves_the_list() => OnPage(() => Bind("Work", "D:\\a"), page =>
    {
        Click(Folders(page)[0]);
        Folders(page)[0].Focus();
        Unbind(page);
        Assert.Empty(Folders(page));
        Assert.Empty(Open(page, InputAction.Delete));

        page.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent });
        Assert.Equal([SettingsKeys.RemoveEnvironment.Verb], Open(page, InputAction.Delete));
    });

    [Fact]
    public void The_main_folder_of_Claude_has_no_removal() => Window.Run(() => In(new SettingsPanel(new SettingsPanel().EnvironmentPage(0)!), panel =>
    {
        var page = (EnvironmentPage)panel.PageHost.Content;
        Assert.Equal("Garden", page.NameBox.Text);
        Assert.Empty(Open(page, InputAction.Delete));
        Assert.Contains(Window.All<TextBlock>(page.EndBlock), text => text.Text == Strings.KeepClaude);
        Assert.False(page.Keys.KeyDown(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(page)!, 0, Key.Delete)));
        Assert.Null(page.Keys.Asking);
    }));

    [Fact]
    public void A_norm_that_cannot_be_written_says_why_under_its_field() => OnPage(page =>
    {
        page.OfficeToggle.IsChecked = true;
        page.NormBox.Text = "6";
        Press(page.NormBox, Key.Enter);
        Assert.Equal(Visibility.Collapsed, page.NormProblem.Visibility);

        using (Locked(page))
        {
            page.NormBox.Text = "7";
            Press(page.NormBox, Key.Enter);
        }

        Assert.Equal(Visibility.Visible, page.NormProblem.Visibility);
        Assert.NotEmpty(page.NormProblem.Text);
        Assert.Equal("6", page.NormBox.Text);
    });

    [Fact]
    public void A_copy_comes_back_and_the_page_says_so_beside_the_copies() => OnPage(page =>
    {
        page.OfficeToggle.IsChecked = true;
        page.NormBox.Text = "6";
        Press(page.NormBox, Key.Enter);
        page.NormBox.Text = "7";
        Press(page.NormBox, Key.Enter);
        var copy = page.CopyList.Children.OfType<EdgeRow>().First();
        Assert.Empty(Open(page, InputAction.Restore));

        Click(copy);
        Assert.Equal([SettingsKeys.Restore(true).Verb], Open(page, InputAction.Restore));
        page.Keys.KeyDown(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(page)!, 0, Key.R));

        Assert.Equal(Visibility.Visible, page.CopySaid.Visibility);
        Assert.Equal(string.Format(Strings.OfficeSettingsRestored, copy.Words), page.CopySaid.Text);
        Assert.All(page.CopyList.Children.OfType<EdgeRow>(), row => Assert.False(row.Chosen));
    });

    [Fact]
    public void A_row_reaches_both_edges_of_the_page_and_its_words_keep_the_column() => OnPage(() => Bind(), page =>
    {
        PointerDoor.Pump(TimeSpan.FromMilliseconds(50));
        var row = Folders(page)[0];
        var scroll = Up<ScrollViewer>(page);
        Assert.Equal(0, row.TranslatePoint(default, scroll).X, 0.5);
        Assert.Equal(scroll.ViewportWidth, row.ActualWidth, 0.5);

        var words = Window.All<TextBlock>(row).First();
        Assert.Equal(0, words.TranslatePoint(default, page).X, 0.5);
        Assert.Same(Widgets.FocusInside, row.FocusVisualStyle);
    });

    [Fact]
    public void A_folder_from_another_environment_says_where_it_came_from() => OnPage(() => Bind("Garden", "C:\\plants"), page =>
    {
        page.AddFolder("C:\\plants");

        var row = Assert.Single(Folders(page));
        Assert.Equal(string.Format(Strings.FolderMovedFrom, "Garden"), row.Under);
    });

    [Theory]
    [InlineData(1000, true)]
    [InlineData(640, false)]
    public void The_fields_end_at_the_edge_of_the_frames_and_stand_one_under_the_other_in_a_narrow_window(double width, bool beside) => OnPage(() => { }, page =>
    {
        double Right(FrameworkElement part) => part.TranslatePoint(new Point(part.ActualWidth, 0), page).X;

        Assert.Equal(Right(page.Claude), Right(page.CommandBox), 0.5);
        Assert.Equal(beside, page.NameBox.TranslatePoint(default, page).Y == page.CommandBox.TranslatePoint(default, page).Y);
        Assert.Equal(page.NameBox.ActualWidth, beside ? ((page.Claude.ActualWidth - 20) / 2) : page.Claude.ActualWidth, 0.5);
    }, width);

    [Fact]
    public void The_captions_over_blocks_and_fields_start_with_a_small_letter() => Window.Run(() =>
    {
        SettingsStore.SaveEnvironments(OfficeConsent.Turn(SettingsStore.LoadEnvironments(), "Work", true, ThisComputer.Platform, ThisComputer.Home));
        foreach (var at in new[] { SettingsPanel.GeneralPageKey, SettingsPanel.TerminalPageKey, EnvironmentKey() })
        {
            In(new SettingsPanel(at), panel =>
            {
                var captions = Window.All<TextBlock>(panel.PageHost).Where(text => IsCaption(text.Style)).ToList();
                Assert.NotEmpty(captions);
                Assert.All(captions, text => Assert.True(char.IsLower(text.Text[0]) || text.Text.StartsWith("Aiko", StringComparison.Ordinal), text.Text));
            });
        }

        static bool IsCaption(Style? style) => style is not null && style.TargetType == typeof(TextBlock)
            && (style.Setters.OfType<Setter>().Any(setter => setter.Property == FrameworkElement.MarginProperty && setter.Value is Thickness { Top: 24, Bottom: 8 }));
    });

    [Fact]
    public void The_account_says_its_pair_inside_its_frame() => OnPage(page =>
    {
        var frame = Window.All<TitledFrame>(page.Claude).Single();
        var pair = page.Claude.Offer!;
        Assert.True(frame.IsAncestorOf(pair));
        Assert.Equal(Strings.StateSignInNeeded, page.Claude.State);
    });

    [Fact]
    public void Every_stage_of_the_account_of_an_agent_says_its_words()
    {
        foreach (var stage in Enum.GetValues<AccountStage>())
        {
            SettingsScene.AgentStage = stage;
            try
            {
                OnPage(page =>
                {
                    var agent = AgentCatalog.All.First(found => found.Account is not null);
                    var line = AccountLine.Of(stage, agent);
                    var frame = Window.All<AccountFrame>(page.AgentAccounts).First();
                    Assert.Equal(line.State, frame.State);
                    Assert.Equal(line.Pair is null, frame.Offer is null);
                    Assert.NotEmpty(frame.Said);
                    if (line.Hint.Length > 0)
                    {
                        Assert.Equal(line.Hint, frame.Said);
                    }
                });
            }
            finally
            {
                SettingsScene.AgentStage = null;
            }
        }
    }

    /// Every account and every word of the choice has the sign of its agent (AIKO-721). The sign is in the
    /// tone of its word and inside the brackets of the chosen one.
    [Fact]
    public void Every_agent_of_the_page_has_its_sign()
    {
        var agent = AgentCatalog.All.First(found => found.Account is not null);
        SettingsStore.SaveEnvironments(EnvironmentEdits.Connect(SettingsStore.LoadEnvironments(), "Work", agent.Id, Folder("-agent")));
        SettingsScene.AgentStage = AccountStage.Connected;
        try
        {
            OnPage(page =>
            {
                foreach (var frame in Window.All<AccountFrame>(page))
                {
                    var caption = (FrameworkElement)Window.All<TitledFrame>(frame).Single().Title!;
                    Assert.Single(Window.All<GlyphMark>(caption));
                }

                var choice = (BracketChoice)page.DefaultAgent.Content;
                var words = choice.Children.Cast<FrameworkElement>()
                    .Select(word => (Text: string.Concat(Window.All<TextBlock>(word).Select(text => text.Text)), Sign: Window.All<GlyphMark>(word).Single()))
                    .ToList();
                Assert.Equal(["[Claude]", agent.Name], words.Select(word => word.Text));
                Assert.Equal([Tokens.Colour("InkColor"), Tokens.Colour("MutedColor")], words.Select(word => ((System.Windows.Media.SolidColorBrush)word.Sign.Brush!).Color));
            });
        }
        finally
        {
            SettingsScene.AgentStage = null;
        }
    }

    [Fact]
    public void The_Office_goes_and_comes_back_with_its_tick() => OnPage(page =>
    {
        Assert.Equal(Visibility.Collapsed, page.OfficeBlock.Visibility);
        page.OfficeToggle.IsChecked = true;
        Assert.NotNull(Second().OfficeFolder);
        Assert.Equal(Visibility.Visible, page.OfficeBlock.Visibility);
        Assert.Contains(page.BoundList.Children.OfType<EdgeRow>(), row => !row.Focusable);

        page.OfficeToggle.IsChecked = false;
        Assert.Null(Second().OfficeFolder);
        Assert.Equal(Visibility.Collapsed, page.OfficeBlock.Visibility);
    });

    [Fact]
    public void The_daily_norm_is_kept_in_the_Office_and_words_put_it_back() => OnPage(page =>
    {
        page.OfficeToggle.IsChecked = true;
        page.NormBox.Text = "6";
        Press(page.NormBox, Key.Enter);
        Assert.Equal("6", page.NormBox.Text);
        Assert.Equal(6, new OfficeStore(Second(), page.Dispatcher).Office.DailyNorm);

        page.NormBox.Text = "many";
        Press(page.NormBox, Key.Enter);
        Assert.Equal("6", page.NormBox.Text);
    });

    /// The folder stays unless its tick is set, and the line beside the pair says so.
    [Fact]
    public void The_line_of_the_removal_says_that_the_folder_stays() => OnPage(page =>
    {
        Assert.Contains(Window.All<TextBlock>(page.EndBlock), text => text.Text == Strings.RemoveEnvironmentWhat);
        page.EndBlock.Children.OfType<SettingsQuestion>().Single().Ask();
        page.UpdateLayout();
        Assert.False(Window.All<CheckBox>(page.EndBlock).Single().IsChecked);
    });

    private static void Bind() => Bind("Work", "D:\\landing", "D:\\reports");

    private static void Bind(string environment, params string[] folders) => SettingsStore.SaveEnvironments(
        folders.Aggregate(SettingsStore.LoadEnvironments(), (settings, folder) => EnvironmentEdits.Bind(settings, folder, environment)));

    /// The verbs of the pairs in sight that answer to the key now.
    private static List<string> Open(EnvironmentPage page, InputAction action)
    {
        page.UpdateLayout();
        return [.. Window.All<StackPanel>(page)
            .Where(row => row.IsVisible && row.Children.Count == 2 && row.Children[0] is TextBlock key && key.Text == InputMap.Key(action) && row.Children[1].Opacity == 1)
            .Select(row => ((TextBlock)row.Children[1]).Text)];
    }

    /// The question about the chosen folder, held to its end.
    private static void Unbind(EnvironmentPage page)
    {
        ((SettingsQuestion)page.UnbindHost.Content).Ask();
        page.UpdateLayout();
        page.Keys.Press();
        PointerDoor.Pump(TimeSpan.FromMilliseconds(800));
        page.Keys.Release();
        page.UpdateLayout();
    }

    private FileStream Locked(EnvironmentPage page) =>
        new(Path.Combine(Second().OfficeFolder!, OfficeFile.OfficeName), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

    private static T Up<T>(DependencyObject from)
        where T : DependencyObject
    {
        while (from is not T)
        {
            from = System.Windows.Media.VisualTreeHelper.GetParent(from);
        }

        return (T)from;
    }

    private static List<EdgeRow> Folders(EnvironmentPage page) => [.. page.BoundList.Children.OfType<EdgeRow>().Where(row => row.Focusable)];

    private static void Click(EdgeRow row) => row.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

    private string Folder(string suffix) => Directory.CreateDirectory(Path.Combine(_home.Root, ".claude" + suffix)).FullName;

    /// The commands count as installed once the shim is in their folder.
    private static void PutCommands()
    {
        Directory.CreateDirectory(CommandFolder.Folder);
        File.WriteAllText(Path.Combine(CommandFolder.Folder, CommandLinks.ShimFileName(ThisComputer.Platform)), "");
    }

    private AikoEnvironment Second() => SettingsStore.LoadEnvironments().Environments.Single(environment => environment.Holds(Folder("-work")));

    private string EnvironmentKey() => new SettingsPanel().EnvironmentPage(1)!;

    private void OnPage(Action<EnvironmentPage> test) => OnPage(() => { }, test);

    /// before: what is true of the environments as the page opens.
    private void OnPage(Action before, Action<EnvironmentPage> test, double width = 1000) => Window.Run(() =>
    {
        before();
        In(new SettingsPanel(EnvironmentKey()), panel => test((EnvironmentPage)panel.PageHost.Content), width);
    });

    private static void In(SettingsPanel panel, Action<SettingsPanel> test, double width = 1000)
    {
        using var source = new HwndSource(new HwndSourceParameters("settings") { Width = 1000, Height = 1200, WindowStyle = 0 })
        {
            RootVisual = new AdornerDecorator { Child = panel },
        };
        panel.Width = width;
        panel.Height = 1200;
        panel.UpdateLayout();
        test(panel);
        panel.Leave();
    }

    /// The key goes down on the element itself. True when something took it.
    private static bool Press(UIElement element, Key key)
    {
        var press = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(element)!, 0, key) { RoutedEvent = UIElement.KeyDownEvent };
        element.RaiseEvent(press);
        return press.Handled;
    }
}
