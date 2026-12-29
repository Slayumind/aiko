using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Aiko.App;
using Aiko.Core;

namespace Aiko.Checks;

/// --try-first-run report.txt: the first run answered by the keyboard (D-616), in a window off the
/// screen. In the sandbox of 11.12 only the mouse worked, and the end was not clear. The check gives
/// made up answers, steps with ↑↓ and Enter, and looks at the line and the last page. It never
/// presses the last Enter and never changes the language, as both write the settings.
static class FirstRunCheck
{
    private static readonly ChecklistAnswers Answered = new()
    {
        Opened = ChecklistItem.Startup,
        SecondSkipped = true,
        Access = true,
        Commands = false,
        FoldersVisited = true,
        Persona = true,
        Office = true,
        Stats = false,
        AccountsSeen = true,
        StartupSeen = true,
    };

    public static int Run(string reportPath)
    {
        var application = AppLook.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        var report = new List<string>();
        var failed = false;
        void Check(string what, bool ok, string detail = "")
        {
            failed |= !ok;
            report.Add($"{(ok ? "PASS" : "FAIL")} {what}{(detail.Length > 0 ? $" ({detail})" : "")}");
        }

        var panel = new SettingsPanel(SettingsPanel.ChecklistPageKey, firstRun: true, Answered);
        var window = new Window { Width = 480, Height = 360, Left = -4000, Top = -4000, ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None, Content = panel };
        window.Show();
        window.UpdateLayout();

        var page = Tree.Walk(panel).OfType<ChecklistPage>().Single();
        string? Open() => page.StepRows.FirstOrDefault(step => step.Opened)?.Item.ToString();
        bool Press(Key key)
        {
            var taken = panel.KeyDownInWindow(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(panel), 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            window.UpdateLayout();
            return taken;
        }

        Check("the page opens at the step it is given", Open() == "Startup", Open() ?? "none");
        Check("↑ goes a step back", Press(Key.Up) && Open() == "Privacy", Open() ?? "none");
        Check("↓ goes a step on", Press(Key.Down) && Open() == "Startup", Open() ?? "none");
        Check("the line starts with Enter", page.Line[0].Pair.Key == "Enter", page.Line[0].Pair.Verb);
        Check("Enter with every answer in place comes to the last page", Press(Key.Enter) && Open() is null, Open() ?? "the last page");

        var start = Tree.Walk(page).OfType<TextBlock>().FirstOrDefault(text => text.Text == Strings.ChecklistOpenOffice && text.IsVisible);
        Check("the last page has its action on the page", start is not null);
        if (start is not null)
        {
            var at = start.TransformToAncestor(panel).TransformBounds(new Rect(start.RenderSize));
            Check("the action is in sight in the smallest window", at.Bottom < 250 && at.Right < 480, $"{at.Right:0}x{at.Bottom:0}");
        }

        // Without the Office the words are longer: they go under the key and stay whole.
        var other = new SettingsPanel(SettingsPanel.ChecklistPageKey, firstRun: true, Answered with { Opened = null, Office = false });
        var narrow = new Window { Width = 480, Height = 360, Left = -4000, Top = -4000, ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None, Content = other };
        narrow.Show();
        narrow.UpdateLayout();
        var words = Tree.Walk(other).OfType<TextBlock>().First(text => text.Text == Strings.ChecklistStart && text.FontSize > 13);
        var frame = Tree.Walk(other).OfType<PixelBorder>().First(border => Tree.Walk(border).Contains(words) && border.Padding.Left > 0);
        var inside = words.TransformToAncestor(frame).TransformBounds(new Rect(words.RenderSize));
        Check("the words of the action are whole in the narrowest window", inside.Right <= frame.ActualWidth, $"{inside.Right:0} of {frame.ActualWidth:0}");
        other.Leave();
        narrow.Close();

        Check("↑ leads back from the last page", Press(Key.Up) && Open() == "Startup", Open() ?? "none");
        var nav = Tree.Walk(panel).OfType<RadioButton>().Last();
        var scroll = Tree.Walk(panel).OfType<ScrollViewer>().First(view => Tree.Walk(view).Contains(nav));
        Check("the list of steps scrolls when the window is low", scroll.ScrollableHeight > 0, $"{scroll.ScrollableHeight:0}");

        panel.Leave();
        window.Close();

        // The name of a new environment, with the caret in it: the sandbox of 12.12 found no key out.
        var naming = new SettingsPanel(SettingsPanel.ChecklistPageKey, firstRun: true, Answered with { Opened = ChecklistItem.SecondEnvironment, SecondSkipped = false, SecondFolder = CheckFolder.Fresh("no-account"), SecondName = "Second" });
        var front = new Window { Width = 900, Height = 600, Left = -4000, Top = -4000, ShowInTaskbar = false, WindowStyle = WindowStyle.None, Content = naming };
        front.Show();
        front.Activate();

        // The page loads and opens its panels on the dispatcher, as in the app.
        void Settle() => front.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Settle();
        var steps = Tree.Walk(naming).OfType<ChecklistPage>().Single();
        string Keys() => string.Join(" ", steps.Line.Select(action => action.Pair.Key));
        bool Type(Key key)
        {
            var taken = naming.KeyDownInWindow(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(naming), 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Settle();
            return taken;
        }

        Type(Key.Enter);
        var name = Tree.Walk(steps).OfType<TextBox>().Single(box => box.Name == "NewName");
        Check("Enter on «create» puts the caret in the name", name.IsKeyboardFocused);
        Check("an empty name leaves Enter, later and the steps", Keys() == "Enter → ↑↓", Keys());
        Check("Enter waits for a name", steps.Line[0].Pair.Tone == Aiko.Core.Series.KeyTone.Closed && !Type(Key.Enter));
        name.Text = "Work";
        Check("with a name the line has no key that only types", Keys() == "Enter ↑↓", Keys());
        Check("a letter goes into the name", !Type(Key.G) && !Type(Key.Right));
        name.Text = "";
        Check("↓ leads out of the name", Type(Key.Down) && steps.StepRows.First(step => step.Opened).Item != ChecklistItem.SecondEnvironment && !name.IsKeyboardFocused);
        Check("the window still hears the keys after the name", front.IsKeyboardFocusWithin, Keyboard.FocusedElement?.GetType().Name ?? "nobody");
        Check("after the name the line has the language again", Keys().EndsWith(" G", StringComparison.Ordinal), Keys());
        Type(Key.Up);
        name.Focus();
        Check("→ in an empty name is «later»", Type(Key.Right) && steps.StepRows.First(step => step.Item == ChecklistItem.SecondEnvironment).State == ItemState.Skipped);
        naming.Leave();
        front.Close();

        // With motion off every page of the first run stands whole at once.
        Motion.TurnOff();
        var still = new SettingsPanel(SettingsPanel.ChecklistPageKey, firstRun: true, Answered with { Opened = ChecklistItem.Privacy });
        var quiet = new Window { Width = 900, Height = 600, Left = -4000, Top = -4000, ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None, Content = still };
        quiet.Show();
        quiet.UpdateLayout();
        var list = Tree.Walk(still).OfType<ChecklistPage>().Single();
        list.StepBy(1);
        quiet.UpdateLayout();
        Check("with motion off the head of the next step is whole at once", Tree.Walk(list).OfType<Head>().Any(head => head.IsVisible && head.Text == Strings.WizardStepStartup));
        list.StepBy(1);
        quiet.UpdateLayout();
        Check("with motion off the mass of the last page is whole at once", Tree.Walk(list).OfType<Mass>().Single() is { IsVisible: true, Clip: null });
        still.Leave();
        quiet.Close();

        File.WriteAllLines(reportPath, report);
        application.Shutdown();
        return failed ? 1 : 0;
    }
}
