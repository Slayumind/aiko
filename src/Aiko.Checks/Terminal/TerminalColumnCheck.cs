using System.IO;
using System.Windows;
using System.Windows.Input;
using Aiko.App;
using Aiko.Core;

namespace Aiko.Checks;

/// --try-column: the left column of the window from two branches (D-595). Windows off the screen
/// hold the window of the snapshot, wide and narrow. The chips of the branches and of the lenses
/// ask for their place; the mouse on an environment opens the card of its limits over its chip, and
/// leaving it closes the card; the title says the branch, and the environment when the column is
/// folded; the search stands on every screen and is lit on the search. Nothing reaches other
/// windows or the desktop.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class TerminalColumnCheck
{
    private const string Chosen = "Aiko";
    private const string Other = "Work · Kodiaks";

    public static int Run(string reportPath)
    {
        var report = new List<string>();
        var failed = false;
        void Check(string what, bool ok)
        {
            failed |= !ok;
            report.Add($"{(ok ? "PASS" : "FAIL")} {what}");
        }

        var application = Tips.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        application.Startup += async (_, _) =>
        {
            var (wide, wideWindow) = Open(null);
            var branches = new List<Aiko.Core.Terminal.WindowBranch>();
            var lenses = new List<OfficePage>();
            var picked = new List<string>();
            wide.BranchPicked += branches.Add;
            wide.SectionPicked += lenses.Add;
            wide.TabPicked += picked.Add;
            wide.LimitsAsked = name => new LimitCardView(name, null, false);
            await Task.Delay(500);

            Check("the title says the branch of the agents", wide.TitleForCheck.EndsWith(" · " + Strings.BranchAgents, StringComparison.Ordinal));
            Check("the search stands while the agents are shown", wide.SearchShownForCheck);
            Up(wide.BranchChipForCheck(Aiko.Core.Terminal.WindowBranch.Office));
            Up(wide.BranchChipForCheck(Aiko.Core.Terminal.WindowBranch.Agents));
            Check("a chip of a branch asks for its branch", branches is [Aiko.Core.Terminal.WindowBranch.Office, Aiko.Core.Terminal.WindowBranch.Agents]);

            Enter(wide.EnvironmentChipForCheck(Other));
            await Task.Delay(500);
            Check("under the mouse the name of an environment grows brighter", NameOf(wide.EnvironmentChipForCheck(Other)) != Tokens.Colour("QuietTextColor"));
            Check("the card of limits waits as long as a tip, so a mouse passing by opens nothing", !wide.LimitsOpenForCheck);
            await Task.Delay(500);
            Check("the mouse resting on an environment opens the card of its limits", wide.LimitsOpenForCheck);
            Leave(wide.EnvironmentChipForCheck(Other));
            await Task.Delay(400);
            Check("leaving the chip closes the card", !wide.LimitsOpenForCheck);

            Up(wide.EnvironmentChipForCheck(Other));
            Check("a click on an environment picks it", picked is [Other]);

            wide.Show(wide.ShownView! with { Office = OfficePage.Plan, OfficeLens = OfficePage.Plan });
            await Task.Delay(300);
            Check("in the Office the title says it", wide.TitleForCheck.EndsWith(" · " + Strings.Office, StringComparison.Ordinal));
            Check("the search stays while the Office is shown", wide.SearchShownForCheck && !wide.SearchLitForCheck);
            Up(wide.LensChipForCheck(OfficePage.Dashboard));
            Check("a lens asks for its screen of the Office", lenses is [OfficePage.Dashboard]);
            Check("the chip of the lens shown is lit", NameOf(wide.LensChipForCheck(OfficePage.Plan)) == Tokens.Colour("InkColor"));

            wide.Show(wide.ShownView! with { Office = OfficePage.Search, OfficeLens = null });
            await Task.Delay(300);
            Check("on the search the magnifier is lit and no lens is", wide.SearchLitForCheck
                && NameOf(wide.LensChipForCheck(OfficePage.Plan)) != Tokens.Colour("InkColor")
                && NameOf(wide.LensChipForCheck(OfficePage.Dashboard)) != Tokens.Colour("InkColor"));
            wide.Show(wide.ShownView! with { Office = null, OfficeLens = null, ListFolded = true });
            await Task.Delay(300);
            Check("with the column folded the title names the environment", wide.TitleForCheck.EndsWith(" · " + Strings.BranchAgents + " · " + Chosen, StringComparison.Ordinal));
            wideWindow.Close();

            // A narrow window folds the column by itself; Ctrl+B opens it there.
            var (narrow, narrowWindow) = Open("narrow");
            await Task.Delay(500);
            Check("a narrow window folds the column and says the environment", narrow.TitleForCheck.EndsWith(" · " + Chosen, StringComparison.Ordinal));
            Check("Ctrl+B opens the column of a narrow window", narrow.ToggleColumnWhenNarrow());
            await Task.Delay(300);
            Check("the opened column gives the title its branch alone", narrow.TitleForCheck.EndsWith(" · " + Strings.BranchAgents, StringComparison.Ordinal));
            narrowWindow.Close();

            // The question of the guard takes Y wherever the keyboard is: the first Y answers, even
            // with the terminal in focus after the window came to the front (D-594).
            var (guarded, guardedWindow) = Open(null);
            await Task.Delay(400);
            var answers = new List<bool>();
            var backs = 0;
            guarded.GuardAnswered += answers.Add;
            guarded.KeysBackAsked += () => backs++;
            var ask = new Aiko.Core.Guard.GuardAsk("g1", Aiko.Core.Guard.GuardKind.Push, "git push origin main", "C:/work/aiko", DateTimeOffset.Now.ToUnixTimeMilliseconds());
            guarded.ShowGuardForSnapshot(ask, "Aiko");
            await Task.Delay(300);
            Keyboard.ClearFocus();
            bool Press(Key key) => guarded.GuardKey(key);
            Check("the first Y answers the guard with the keyboard nowhere", Press(Key.Y) && answers is [true]);
            Check("a second Y goes on to the terminal", !Press(Key.Y) && answers.Count == 1);
            guarded.ShowGuardForSnapshot(ask with { Id = "g2" }, "Aiko");
            Check("Esc gives the keys back to the terminal", Press(Key.Escape) && backs == 1);
            Check("after Esc a Y is the terminal's", !Press(Key.Y) && answers.Count == 1);
            guardedWindow.Close();

            File.WriteAllLines(reportPath, report);
            application.Shutdown();
        };
        application.Run();
        return failed ? 1 : 0;
    }

    internal static (TerminalPanel Panel, Window Window) Open(string? part)
    {
        var panel = TerminalSnapshot.Window(part);
        var window = new Window
        {
            Left = -10000,
            Top = -10000,
            SizeToContent = SizeToContent.WidthAndHeight,
            ShowInTaskbar = false,
            ShowActivated = false,
            WindowStyle = WindowStyle.None,
            Content = panel,
        };
        window.Show();
        return (panel, window);
    }

    private static void Up(UIElement? tab) =>
        tab?.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });

    /// The colour of the name of a chip as it is drawn now.
    private static System.Windows.Media.Color NameOf(FrameworkElement? tab) =>
        (tab is null ? null : Tree.Walk(tab).OfType<System.Windows.Controls.TextBlock>().FirstOrDefault())?.Foreground
            is System.Windows.Media.SolidColorBrush solid ? solid.Color : default;

    private static void Enter(UIElement? tab) =>
        tab?.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });

    private static void Leave(UIElement? tab) =>
        tab?.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseLeaveEvent });
}
