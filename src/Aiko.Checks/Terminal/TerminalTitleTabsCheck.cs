using System.IO;
using System.Windows;
using System.Windows.Input;
using Aiko.App;
using Aiko.Core;

namespace Aiko.Checks;

/// --try-title-tabs: the one row of tabs in the title bar (D-535). Windows off the screen hold the
/// window of the snapshot, wide and narrow. A section opens the Office there; the mouse on an
/// environment opens the card of its limits, and leaving it closes the card; in a narrow window a
/// click on the chosen environment opens the list under its tab, and a click on another one picks
/// it; the search stands on every screen and is lit on the search, where no section is. Nothing
/// reaches other windows or the desktop.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class TerminalTitleTabsCheck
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
            // The wide window: sections, the card of limits, the search.
            var (wide, wideWindow) = Open(null);
            var sections = new List<OfficePage>();
            var picked = new List<string>();
            wide.SectionPicked += sections.Add;
            wide.TabPicked += picked.Add;
            wide.LimitsAsked = name => new LimitCardView(name, null, false);
            await Task.Delay(500);

            Check("the search stands while the sessions are shown", wide.SearchShownForCheck);
            Up(wide.SectionTabForCheck(OfficePage.Plan));
            Up(wide.SectionTabForCheck(OfficePage.Dashboard));
            Check("a section asks for its screen of the Office", sections is [OfficePage.Plan, OfficePage.Dashboard]);

            Enter(wide.EnvironmentTabForCheck(Other));
            await Task.Delay(500);
            Check("under the mouse the name of an environment grows brighter", NameOf(wide.EnvironmentTabForCheck(Other)) == Tokens.Colour("InkColor"));
            Check("the card of limits waits as long as a tip, so a mouse passing by opens nothing", !wide.LimitsOpenForCheck);
            await Task.Delay(500);
            Check("the mouse resting on an environment opens the card of its limits", wide.LimitsOpenForCheck);
            wide.Show(wide.ShownView!);
            await Task.Delay(200);
            Check("a redraw of the bar keeps the card on the tab as drawn now", wide.LimitsOnTabForCheck(Other));
            Leave(wide.EnvironmentTabForCheck(Other));
            await Task.Delay(400);
            Check("leaving the tab closes the card", !wide.LimitsOpenForCheck);

            Up(wide.EnvironmentTabForCheck(Chosen));
            Check("in a wide window a click on the chosen environment picks it, with no list", picked is [Chosen] && !wide.ListPopupOpenForCheck);

            wide.Show(wide.ShownView! with { Office = OfficePage.Plan });
            await Task.Delay(300);
            Check("the search stays while the Office is shown", wide.SearchShownForCheck && !wide.SearchLitForCheck);

            wide.Show(wide.ShownView! with { Office = OfficePage.Search });
            await Task.Delay(300);
            Check("on the search the magnifier is lit and no section is", wide.SearchLitForCheck
                && TerminalPanel.Sections.All(section => NameOf(wide.SectionTabForCheck(section.Page)) != Tokens.Colour("InkColor")));
            wide.Show(wide.ShownView! with { Office = OfficePage.Plan });
            await Task.Delay(300);

            // The tab that was chosen fades to muted on a brush of its own; the mouse still lights it.
            Enter(wide.EnvironmentTabForCheck(Chosen));
            await Task.Delay(600);
            Check("a tab that was chosen a moment ago grows brighter under the mouse too", NameOf(wide.EnvironmentTabForCheck(Chosen)) == Tokens.Colour("InkColor"));
            Leave(wide.EnvironmentTabForCheck(Chosen));
            wideWindow.Close();

            // The narrow window: the list opens under the tab of the chosen environment.
            var (narrow, narrowWindow) = Open("narrow");
            var narrowPicked = new List<string>();
            narrow.TabPicked += narrowPicked.Add;
            await Task.Delay(500);

            Up(narrow.EnvironmentTabForCheck(Chosen));
            await Task.Delay(300);
            Check("in a narrow window a click on the chosen environment opens the list", narrow.ListPopupOpenForCheck && narrowPicked.Count == 0);

            Up(narrow.EnvironmentTabForCheck(Other));
            await Task.Delay(200);
            Check("a click on another environment picks it", narrowPicked is [Other]);
            narrowWindow.Close();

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

    /// The colour of the name of a tab as it is drawn now.
    private static System.Windows.Media.Color NameOf(FrameworkElement? tab) =>
        (tab is null ? null : Tree.Walk(tab).OfType<System.Windows.Controls.TextBlock>().FirstOrDefault())?.Foreground
            is System.Windows.Media.SolidColorBrush solid ? solid.Color : default;

    private static void Enter(UIElement? tab) =>
        tab?.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });

    private static void Leave(UIElement? tab) =>
        tab?.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseLeaveEvent });
}
