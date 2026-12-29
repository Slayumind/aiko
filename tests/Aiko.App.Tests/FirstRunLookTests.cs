using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Aiko.Checks;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App.Tests;

/// The look of the first run (Keyline 1.0): the name of a step is a head, the crimson mass stands
/// only on the last page, and nothing moves until the person does something. The panel lives in a
/// window that is never shown, in a home folder of its own.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public sealed class FirstRunLookTests : IDisposable
{
    private static readonly ChecklistAnswers Answered = new()
    {
        SecondSkipped = true,
        Access = true,
        Commands = false,
        FoldersVisited = true,
        Persona = true,
        Office = true,
        Stats = false,
        AccountsSeen = true,
        PlaceSeen = true,
    };

    private readonly TestHome _home = new();

    public FirstRunLookTests()
    {
        // The last page comes only with Claude Code there. The page looks for it and starts nothing.
        ClaudeLauncher.Missing = false;
        var folder = Path.Combine(_home.Root, ClaudeConfigFolder.DefaultFolderName);
        Directory.CreateDirectory(folder);
        File.WriteAllText(ClaudeInstall.CredentialsPathIn(ThisComputer.Platform, folder), "{}");
    }

    public void Dispose() => _home.Dispose();

    [Fact]
    public void The_name_of_a_step_is_a_small_head_and_a_step_has_no_mass() => Window.Run(() =>
    {
        foreach (var item in WizardChecklist.Order)
        {
            using var run = new Shown(Answered with { Opened = item });

            var head = Assert.Single(run.Seen<Head>());
            Assert.True(head.Small);
            Assert.Equal(run.Page.StepRows.Single(step => step.Item == item).Title, head.Text);
            Assert.Empty(run.Seen<Mass>());
        }
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_last_page_has_one_mass_with_its_head_in_a_hole(bool office) => Window.Run(() =>
    {
        using var run = new Shown(Answered with { Office = office });

        var mass = Assert.Single(run.Seen<Mass>());
        Assert.Equal(Strings.ChecklistAllSet, Assert.Single(run.Seen<Head>()).Text);
        Assert.IsType<Hole>(mass.Child);
        var action = run.Seen<TextBlock>().Last(text => text.Text == (office ? Strings.ChecklistOpenOffice : Strings.ChecklistStart) && run.Page.IsAncestorOf(text));
        Assert.Equal(Tokens.Colour("InkColor"), Colour(action.Foreground));
        Assert.Contains(run.Seen<PixelBorder>(), frame => frame.IsAncestorOf(action) && frame.BorderThickness.Left > 0 && Colour(frame.BorderBrush) == Tokens.Colour("InkColor"));
    });

    /// The mass is low, and its word is large: the room around the letters in the hole and around the
    /// hole in the mass is one, as the eye sees it.
    [Fact]
    public void The_word_of_the_last_page_stands_even_in_its_mass() => Window.Run(() =>
    {
        using var run = new Shown(Answered);

        var mass = run.Seen<Mass>().Single();
        var head = run.Seen<Head>().Single();
        Assert.False(head.Small);
        Assert.InRange(mass.ActualHeight, 70, 80);

        var room = Tokens.Get<double>("Space10");
        var hole = Assert.IsType<Hole>(mass.Child);
        var at = hole.TransformToAncestor(mass).TransformBounds(new Rect(hole.RenderSize));
        Assert.Equal((room, room, room), (at.Left, at.Top, Math.Round(mass.ActualHeight - at.Bottom, 3)));
        var letters = Letters(head);
        Assert.InRange(letters.Top, -1, 1);
        Assert.InRange(head.ActualHeight - letters.Bottom, -1, 1);
        Assert.InRange(hole.Padding.Left + letters.Left, room - 1.5, room + 1.5);
        Assert.InRange(hole.Padding.Right + head.ActualWidth - letters.Right, room - 1.5, room + 1.5);
    });

    /// Where the ink of a head is, in its own units.
    private static Rect Letters(Head head)
    {
        const int around = 8;
        var picture = new System.Windows.Media.DrawingVisual();
        using (var drawing = picture.RenderOpen())
        {
            drawing.DrawDrawing(System.Windows.Media.VisualTreeHelper.GetDrawing(head));
        }

        picture.Offset = new Vector(around, around);
        var (width, height) = ((int)head.ActualWidth + 2 * around, (int)head.ActualHeight + 2 * around);
        var shot = new System.Windows.Media.Imaging.RenderTargetBitmap(width, height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        shot.Render(picture);
        var pixels = new byte[width * height * 4];
        shot.CopyPixels(pixels, width * 4, 0);
        var lit = Enumerable.Range(0, width * height).Where(at => pixels[at * 4 + 3] > 127).Select(at => (X: at % width, Y: at / width)).ToList();
        return new Rect(new Point(lit.Min(at => at.X) - around, lit.Min(at => at.Y) - around), new Point(lit.Max(at => at.X) + 1 - around, lit.Max(at => at.Y) + 1 - around));
    }

    /// In a low window the one action of the last page is in sight.
    [Fact]
    public void A_low_window_shows_the_action_of_the_last_page() => Window.Run(() =>
    {
        using var low = new Shown(Answered, 480, 360);

        var action = low.Seen<TextBlock>().First(text => text.Text == Strings.ChecklistOpenOffice);
        Assert.True(action.TransformToAncestor(low.Panel).Transform(new Point(0, action.ActualHeight)).Y < 250);
    });

    /// The mass opens by itself: the page under it does not unfold and fade at the same time.
    [Fact]
    public void Only_the_mass_of_the_last_page_moves() => Window.Run(() =>
    {
        using var run = new Shown(Answered with { Opened = ChecklistItem.Place });

        run.Press(Key.Enter);

        var mass = Assert.Single(run.Seen<Mass>());
        Assert.Equal(Motion.IsOn, mass.Clip is not null);
        var page = Window.All<RevealPanel>(run.Panel).Single(panel => panel.IsAncestorOf(mass));
        Assert.Equal(1, page.Child.Opacity);
        Assert.Equal(page.Child.DesiredSize.Height, page.ActualHeight, 1.0);
        Pump(Motion.Screen.TimeSpan * 3);
        Assert.Null(mass.Clip);
    });

    [Fact]
    public void The_head_is_typed_only_when_the_step_changes() => Window.Run(() =>
    {
        using var run = new Shown(Answered with { Opened = ChecklistItem.Office });
        Assert.Equal(Strings.ItemOffice, run.Seen<Head>().Single().Text);

        run.Press(Key.Down);
        Assert.Equal(Motion.IsOn, run.Seen<Head>().Single().Text.Length < Strings.WizardStats.Length);
        Pump(Motion.Screen.TimeSpan * 3);
        Assert.Equal(Strings.WizardStats, run.Seen<Head>().Single().Text);

        // The same step made again, as the answers of a new language do, stands at once.
        run.Page.OpenItem(ChecklistItem.Privacy);
        Assert.Equal(Strings.WizardStats, run.Seen<Head>().Single().Text);
    });

    [Fact]
    public void The_place_picked_is_said_in_the_list_at_once() => Window.Run(() =>
    {
        using var run = new Shown(Answered with { Opened = ChecklistItem.Place });
        string Said() => run.Page.StepRows.Single(step => step.Item == ChecklistItem.Place).Status;
        Assert.Equal(Strings.StateTray, Said());

        Click(run.Page, Strings.PlaceIsland);
        run.Panel.UpdateLayout();

        Assert.Equal(Strings.StateIsland, Said());
        Assert.Contains(run.Seen<RadioButton>().SelectMany(Window.All<TextBlock>), text => text.Text == Strings.StateIsland);
    });

    [Theory]
    [InlineData(ChecklistItem.Install)]
    [InlineData(ChecklistItem.Privacy)]
    [InlineData(ChecklistItem.Place)]
    public void The_open_step_is_whole_in_the_list_of_a_low_window(ChecklistItem item) => Window.Run(() =>
    {
        using var run = new Shown(Answered with { Opened = item }, 640, 480);

        var row = run.Seen<RadioButton>().Single(step => step.IsChecked == true);
        var list = Window.All<ScrollViewer>(run.Panel).First(view => view.IsAncestorOf(row));
        var at = row.TransformToAncestor(list).TransformBounds(new Rect(row.RenderSize));
        Assert.True(at.Top >= 0 && at.Bottom <= list.ActualHeight, $"{item}: {at.Top:0} to {at.Bottom:0} of {list.ActualHeight:0}");
    });

    [Fact]
    public void The_face_never_changes_by_itself() => Window.Run(() =>
    {
        var face = new ChibiFace();
        using var source = new HwndSource(new HwndSourceParameters("face", 100, 100) { WindowStyle = 0 }) { RootVisual = face };
        var before = (face.Mood, face.Source);

        // The longest wait of the old timer was three seconds, and its fade 180 ms.
        Pump(TimeSpan.FromSeconds(3.4));

        Assert.Equal(before, (face.Mood, face.Source));
        Assert.Equal(1, face.Opacity);
    });

    [Fact]
    public void The_face_answers_a_step_opened_an_environment_picked_and_a_yes() => Window.Run(() =>
    {
        using var run = new Shown(WithSecond() with { Opened = ChecklistItem.ProjectFolders });

        run.Page.OpenItem(ChecklistItem.MeetAiko);
        run.Panel.UpdateLayout();
        var face = Assert.Single(run.Seen<ChibiFace>());
        var opened = face.Mood;
        Assert.NotEqual(AikoMood.Neutral, opened);

        // The same step again is not a new step.
        Pump(FaceShuffle.Fade * 4);
        run.Page.OpenItem(ChecklistItem.MeetAiko);
        Assert.Equal((opened, 1.0), (face.Mood, face.Opacity));

        Click(run.Page, "Work");
        var picked = face.Mood;
        Assert.NotEqual(opened, picked);

        run.Press(Key.Enter);
        Assert.NotEqual(picked, face.Mood);
    });

    /// The step says «later» once the person went on with no folder, by Enter or by ↓, and not while
    /// they still stand on it.
    [Theory]
    [InlineData(Key.Enter)]
    [InlineData(Key.Down)]
    public void Folders_passed_with_none_bound_are_said_to_be_later(Key key) => Window.Run(() =>
    {
        using var run = new Shown(WithSecond() with { FoldersVisited = false, Opened = ChecklistItem.ProjectFolders });
        (ItemState, string) Folders() => run.Page.StepRows.Where(step => step.Item == ChecklistItem.ProjectFolders).Select(step => (step.State, step.Status)).Single();
        Assert.Equal((ItemState.Open, Strings.StateOptional), Folders());

        run.Press(key);

        Assert.DoesNotContain(run.Page.StepRows, step => step.Opened && step.Item == ChecklistItem.ProjectFolders);
        Assert.Equal((ItemState.Skipped, Strings.StateLater), Folders());
    });

    [Fact]
    public void A_bound_folder_makes_the_step_done() => Window.Run(() =>
    {
        using var run = new Shown(WithSecond() with { Folders = [_home.Root], Opened = ChecklistItem.Place });

        var folders = run.Page.StepRows.Single(step => step.Item == ChecklistItem.ProjectFolders);
        Assert.Equal((ItemState.Done, string.Format(Strings.StateBound, 1)), (folders.State, folders.Status));
    });

    /// An earned tick lands in the list; a list drawn for another reason has nothing that moves.
    [Fact]
    public void The_tick_of_an_answered_step_ends_at_rest_in_its_own_colours() => Window.Run(() =>
    {
        using var run = new Shown(Answered with { Opened = ChecklistItem.Office, Office = null });

        run.Press(Key.Enter);
        Pump(Motion.Screen.TimeSpan * 3);

        Assert.Equal(ItemState.Done, run.Page.StepRows.Single(step => step.Item == ChecklistItem.Office).State);
        foreach (var sign in run.Seen<RadioButton>().Select(step => ((DockPanel)step.Content).Children[0]).Cast<TextBlock>())
        {
            Assert.True(sign.RenderTransform.Value.IsIdentity);
            Assert.Null(sign.Background);
        }
    });

    /// A yes or no is the shared tick here as in the settings: the whole row hears the click.
    [Theory]
    [InlineData(ChecklistItem.ProjectFolders, 1)]
    [InlineData(ChecklistItem.Place, 2)]
    public void A_yes_or_no_is_the_shared_tick(ChecklistItem item, int count) => Window.Run(() =>
    {
        using var run = new Shown(WithSecond() with { Opened = item });

        var ticks = run.Seen<CheckBox>().ToList();
        Assert.Equal(count, ticks.Count);
        Assert.All(ticks, tick =>
        {
            Assert.Same(run.Page.FindResource("Tick"), tick.Style);
            Assert.NotNull(tick.InputHitTest(new Point(tick.ActualWidth - 2, 4)));
        });
        Assert.DoesNotContain(Window.All<ToggleButton>(run.Page), toggle => toggle is not (CheckBox or RadioButton));
    });

    [Fact]
    public void Space_turns_a_tick_and_stays_out_of_the_keys_of_the_step() => Window.Run(() =>
    {
        using var run = new Shown(Answered with { Opened = ChecklistItem.Place });
        var tick = run.Seen<CheckBox>().First();
        var before = tick.IsChecked;
        Assert.True(PointerDoor.Focus(tick));

        run.Type(tick, Key.Space);

        Assert.Equal(!before, tick.IsChecked);
        Assert.Contains(run.Page.StepRows, step => step.Opened && step.Item == ChecklistItem.Place);
    });

    [Fact]
    public void The_line_under_updates_follows_the_answer_on_statistics() => Window.Run(() =>
    {
        foreach (var stats in new[] { true, false })
        {
            using var run = new Shown(Answered with { Opened = ChecklistItem.Place, Stats = stats });
            var said = string.Concat(run.Seen<CheckBox>().SelectMany(Window.All<TextBlock>).Select(text => text.Text));
            Assert.Contains(Strings.WizardUpdatesVersion, said);
            Assert.Equal(stats, said.Contains(Strings.WizardUpdatesCount));
        }
    });

    // ---- the accounts, step 2 (AIKO-721) ----

    [Fact]
    public void Before_the_sign_in_the_step_speaks_of_Claude_alone() => Window.Run(() =>
    {
        File.Delete(Credentials);
        using var run = new Shown(new ChecklistAnswers { Opened = ChecklistItem.FirstAccount });

        var frame = Assert.Single(run.Seen<AccountFrame>());
        Assert.Equal((Strings.StateSignInNeeded, Strings.LoginNever), (frame.State, frame.Said));
        Assert.Equal(["Enter", "↑↓", "G"], run.Page.Line.Select(action => action.Pair.Key));
        Assert.Contains(run.Seen<TextBlock>(), text => text.Text == ChecklistKeys.AccountsNote(false, []));
        Assert.Empty(run.Seen<TextBox>());
    });

    /// Before, the page jumped to the next step at once, and nobody saw the name or the other agents.
    [Fact]
    public void After_the_sign_in_the_step_stays_and_Enter_leads_on() => WithAgent(AccountStage.NotConnected, () =>
    {
        File.Delete(Credentials);
        using var run = new Shown(new ChecklistAnswers { Opened = ChecklistItem.FirstAccount });

        File.WriteAllText(Credentials, "{}");
        run.Page.ClaudeSignedIn();
        run.Panel.UpdateLayout();

        var step = run.Page.StepRows.Single(row => row.Opened);
        Assert.Equal((ChecklistItem.FirstAccount, ItemState.Done, AgentCatalog.Claude.Name), (step.Item, step.State, step.Status));
        Assert.Equal(2, run.Seen<AccountFrame>().Count());
        Assert.Single(run.Seen<TextBox>());
        Assert.Equal(Strings.KeysNext, run.Page.Line[0].Pair.Verb);

        run.Press(Key.Enter);
        Assert.Equal(ChecklistItem.SecondEnvironment, run.Page.StepRows.Single(row => row.Opened).Item);
    });

    /// Claude Code was signed in before Aiko came: the step still opens, as Codex can be connected on it.
    /// Shown once, it does not come back, also in another language.
    [Fact]
    public void Somebody_signed_in_already_starts_with_the_accounts() => WithAgent(AccountStage.NotConnected, () =>
    {
        using var run = new Shown(null);
        Assert.Equal(ChecklistItem.FirstAccount, run.Page.StepRows.Single(row => row.Opened).Item);

        run.Press(Key.Enter);
        Assert.Equal(ChecklistItem.SecondEnvironment, run.Page.StepRows.Single(row => row.Opened).Item);

        using var again = new Shown(run.Page.Answers());
        again.Press(Key.Right);
        Assert.Equal(ChecklistItem.Access, again.Page.StepRows.Single(row => row.Opened).Item);
    });

    [Fact]
    public void With_every_account_connected_the_step_is_passed() => WithAgent(AccountStage.Connected, () =>
    {
        using var run = new Shown(null);

        Assert.Equal(ChecklistItem.SecondEnvironment, run.Page.StepRows.Single(row => row.Opened).Item);
    });

    /// The answers of the first run stand in the keys line, so the frame has no pair of its own.
    [Fact]
    public void Every_stage_of_an_agent_has_its_pair_in_the_keys_line()
    {
        foreach (var stage in Enum.GetValues<AccountStage>())
        {
            WithAgent(stage, () =>
            {
                using var run = new Shown(new ChecklistAnswers { Opened = ChecklistItem.FirstAccount });
                var line = AccountLine.Of(stage, Agent);
                var frame = run.Seen<AccountFrame>().Last();

                Assert.Equal((line.State, true), (frame.State, frame.Offer is null));
                string[] own = line.Named is { } pair ? [pair.Verb] : [];
                Assert.Equal([Strings.KeysNext, .. own, Strings.KeysChecklistStep, Strings.KeysLanguage], run.Page.Line.Select(action => action.Pair.Verb));

                var connected = stage is AccountStage.Connected;
                Assert.Equal(ChecklistKeys.AccountsStatus(true, connected ? [Agent] : []), run.Page.StepRows.Single(row => row.Opened).Status);
                Assert.Contains(run.Seen<TextBlock>(), text => text.Text == ChecklistKeys.AccountsNote(true, connected ? [] : [Agent]));
            });
        }
    }

    /// Nothing is written before the last page: the account waits among the answers, also through a
    /// change of the language, and comes into environment 1.
    [Fact]
    public void An_account_connected_in_the_first_run_comes_into_the_environment() => WithAgent(AccountStage.Connected, () =>
    {
        var folder = Path.Combine(_home.Root, Agent.ConfigFolder + "-main");
        using var run = new Shown(WithSecond() with { Opened = ChecklistItem.Place });
        run.Page.KeepAccount(Agent.Id, folder);
        Assert.False(SettingsStore.LoadEnvironments().HasEnvironments);

        using var again = new Shown(run.Page.Answers());
        var built = again.Page.BuildSettings().Environments;

        Assert.Equal(folder, built[0].AgentFolders[Agent.Id]);
        Assert.Empty(built[1].AgentFolders);
        Assert.Equal(ChecklistKeys.AccountsStatus(true, [Agent]), again.Page.StepRows.Single(row => row.Item == ChecklistItem.FirstAccount).Status);
    });

    /// The folder is made by the name of the environment, so it follows the name as it is typed.
    [Fact]
    public void The_folder_of_an_agent_follows_the_name() => WithAgent(AccountStage.NotConnected, () =>
    {
        using var run = new Shown(new ChecklistAnswers { Opened = ChecklistItem.FirstAccount });

        run.Seen<TextBox>().Single().Text = "Studio";

        Assert.Contains(Window.All<TextBlock>(run.Seen<AccountFrame>().Last()), text => text.Text.EndsWith(Agent.ConfigFolder + "-studio", StringComparison.Ordinal));
    });

    private static AgentDescription Agent => AgentCatalog.All.First(agent => agent.Account is not null);

    private string Credentials => ClaudeInstall.CredentialsPathIn(ThisComputer.Platform, Path.Combine(_home.Root, ClaudeConfigFolder.DefaultFolderName));

    /// The account of every agent at this stage; no program is asked.
    private static void WithAgent(AccountStage stage, Action test)
    {
        SettingsScene.AgentStage = stage;
        try
        {
            Window.Run(test);
        }
        finally
        {
            SettingsScene.AgentStage = null;
        }
    }

    /// Every answer given, with a second environment that is signed in.
    private ChecklistAnswers WithSecond()
    {
        var second = Path.Combine(_home.Root, ClaudeConfigFolder.DefaultFolderName + "-work");
        Directory.CreateDirectory(second);
        File.WriteAllText(ClaudeInstall.CredentialsPathIn(ThisComputer.Platform, second), "{}");
        return Answered with { SecondSkipped = false, SecondFolder = second, SecondName = "Work" };
    }

    private static System.Windows.Media.Color Colour(System.Windows.Media.Brush brush) => ((System.Windows.Media.SolidColorBrush)brush).Color;

    /// A click on a word of a choice on the page.
    private static void Click(ChecklistPage page, string word)
    {
        var text = Window.All<TextBlock>(page).First(text => text.IsVisible && text.Text == word);
        ((UIElement)text.Parent).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
    }

    private static void Pump(TimeSpan time)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(time, DispatcherPriority.Background, (_, _) => frame.Continue = false, Dispatcher.CurrentDispatcher);
        Dispatcher.PushFrame(frame);
        timer.Stop();
    }

    /// The first run in a window with a handle that is never on the screen.
    private sealed class Shown : IDisposable
    {
        private readonly HwndSource _source;

        public Shown(ChecklistAnswers? answers, int width = 1000, int height = 612)
        {
            Panel = new SettingsPanel(SettingsPanel.ChecklistPageKey, firstRun: true, answers);
            _source = new HwndSource(new HwndSourceParameters("first run", width, height) { WindowStyle = 0 })
            {
                SizeToContent = SizeToContent.Manual,
                RootVisual = Panel,
            };
            Panel.Measure(new Size(width, height));
            Panel.Arrange(new Rect(0, 0, width, height));
            Pump(TimeSpan.FromMilliseconds(30));
        }

        public SettingsPanel Panel { get; }

        public ChecklistPage Page => Window.All<ChecklistPage>(Panel).Single();

        /// The parts of this kind that are on the page now.
        public IEnumerable<T> Seen<T>()
            where T : UIElement => Window.All<T>(Panel).Where(part => part.IsVisible);

        public void Press(Key key)
        {
            Panel.KeyDownInWindow(new KeyEventArgs(Keyboard.PrimaryDevice, _source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Panel.UpdateLayout();
        }

        /// A key pressed and let go on a part, after the window had its look at it.
        public void Type(UIElement part, Key key)
        {
            KeyEventArgs Args(RoutedEvent kind) => new(Keyboard.PrimaryDevice, _source, 0, key) { RoutedEvent = kind };
            Assert.False(Panel.KeyDownInWindow(Args(Keyboard.PreviewKeyDownEvent)));
            part.RaiseEvent(Args(Keyboard.KeyDownEvent));
            part.RaiseEvent(Args(Keyboard.KeyUpEvent));
            Panel.UpdateLayout();
        }

        public void Dispose()
        {
            Panel.Leave();
            _source.Dispose();
        }
    }
}
