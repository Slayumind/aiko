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

    /// In a low window the mass gives way: the one action of the page is what has to be in sight.
    [Fact]
    public void A_low_window_has_a_low_mass() => Window.Run(() =>
    {
        using var high = new Shown(Answered);
        using var low = new Shown(Answered, 480, 360);

        Assert.True(high.Seen<Mass>().Single().ActualHeight > low.Seen<Mass>().Single().ActualHeight);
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
        var face = new ChibiFace(44);
        using var source = new HwndSource(new HwndSourceParameters("face", 100, 100) { WindowStyle = 0 }) { RootVisual = face };
        var before = (face.Face, face.Source);

        // The longest wait of the old timer was three seconds, and its fade 180 ms.
        Pump(TimeSpan.FromSeconds(3.4));

        Assert.Equal(before, (face.Face, face.Source));
        Assert.Equal(1, face.Opacity);
    });

    [Fact]
    public void The_face_answers_a_step_opened_an_environment_picked_and_a_yes() => Window.Run(() =>
    {
        using var run = new Shown(WithSecond() with { Opened = ChecklistItem.ProjectFolders });

        run.Page.OpenItem(ChecklistItem.MeetAiko);
        run.Panel.UpdateLayout();
        var face = Assert.Single(run.Seen<ChibiFace>());
        var opened = face.Face;
        Assert.NotEqual(AikoFace.Fresh, opened);

        // The same step again is not a new step.
        Pump(FaceShuffle.Fade * 4);
        run.Page.OpenItem(ChecklistItem.MeetAiko);
        Assert.Equal((opened, 1.0), (face.Face, face.Opacity));

        Click(run.Page, "Work");
        var picked = face.Face;
        Assert.NotEqual(opened, picked);

        run.Press(Key.Enter);
        Assert.NotEqual(picked, face.Face);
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

        public Shown(ChecklistAnswers answers, int width = 1000, int height = 612)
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
