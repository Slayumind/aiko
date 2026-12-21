using System.IO;
using System.Windows;
using System.Windows.Input;
using Aiko.App;
using Aiko.Core;

namespace Aiko.Checks;

/// --try-row-close: a session closes only by a hold (D-557, D-589). A window off the screen holds
/// the sessions of the snapshot. Ctrl+Shift+W turns the chosen row red; Space let go early and the
/// mouse let go early close nothing, Esc takes the question back, and Space or the mouse on the red
/// pair held for half a second closes the session once. Nothing reaches other windows or the desktop.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class TerminalRowCloseCheck
{
    private static readonly TimeSpan Held = TimeSpan.FromMilliseconds(900);

    private static readonly TimeSpan Early = TimeSpan.FromMilliseconds(200);

    public static int Run(string reportPath)
    {
        var report = new List<string>();
        var failed = false;
        void Check(string what, bool ok)
        {
            failed |= !ok;
            report.Add($"{(ok ? "PASS" : "FAIL")} {what}");
        }

        var application = AppLook.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        application.Startup += async (_, _) =>
        {
            var panel = TerminalSnapshot.Sessions("list");
            var closed = new List<string>();
            panel.RowClosed += closed.Add;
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
            await Task.Delay(500);

            // No panel at the right of the terminal until a card is asked for (D-590).
            Check("the terminal has nothing at its right without a card", !Tree.Walk(panel).OfType<StageSplit>().Any(split => split.SideShownForCheck));

            panel.AskClose();
            await Task.Delay(200);
            Check("Ctrl+Shift+W asks in the row of the chosen session", panel.ClosingForCheck == "a1" && closed.Count == 0);
            Check("the keys line answers the question in red", PairShown(panel, Strings.KeysClose) && PairShown(panel, Strings.KeysKeep));

            Press(panel, Key.Space, down: true);
            await Task.Delay(Early);
            Press(panel, Key.Space, down: false);
            await Task.Delay(200);
            Check("Space let go early closes nothing and empties the row", closed.Count == 0 && panel.HoldForCheck == 0 && panel.ClosingForCheck == "a1");

            Press(panel, Key.Escape, down: true);
            await Task.Delay(200);
            Check("Esc takes the question back", panel.ClosingForCheck is null && closed.Count == 0);

            panel.AskClose();
            await Task.Delay(200);
            Press(panel, Key.Space, down: true);
            await Task.Delay(Held);
            Press(panel, Key.Space, down: false);
            await Task.Delay(200);
            Check("Space held for half a second closes the session, once", closed is ["a1"]);

            panel.AskClose();
            await Task.Delay(200);
            var pair = Pair(panel, Strings.KeysClose)!;
            TerminalPanel.PressPairForCheck(pair, down: true);
            await Task.Delay(Early);
            TerminalPanel.PressPairForCheck(pair, down: false);
            await Task.Delay(200);
            Check("the mouse let go early on the red pair closes nothing", closed.Count == 1 && panel.HoldForCheck == 0 && panel.ClosingForCheck == "a1");

            TerminalPanel.PressPairForCheck(pair, down: true);
            await Task.Delay(Held);
            TerminalPanel.PressPairForCheck(pair, down: false);
            await Task.Delay(200);
            Check("the mouse held on the red pair closes the session", closed is ["a1", "a1"]);

            window.Close();
            File.WriteAllLines(reportPath, report);
            application.Shutdown();
        };
        application.Run();
        return failed ? 1 : 0;
    }

    /// A key down or up as it comes to the keys line, which has the keys while a row asks.
    private static void Press(TerminalPanel panel, Key key, bool down) =>
        panel.KeysLineForCheck.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(panel), 0, key)
        {
            RoutedEvent = down ? Keyboard.PreviewKeyDownEvent : Keyboard.PreviewKeyUpEvent,
        });

    /// The pair of the keys line whose verb is this: the innermost frame around it.
    private static FrameworkElement? Pair(TerminalPanel panel, string verb) =>
        Tree.Walk(panel.KeysLineForCheck).OfType<System.Windows.Controls.Border>()
            .LastOrDefault(border => Tree.Walk(border).OfType<System.Windows.Controls.TextBlock>().Any(text => text.Text == verb));

    private static bool PairShown(TerminalPanel panel, string verb) => Pair(panel, verb) is not null;
}
