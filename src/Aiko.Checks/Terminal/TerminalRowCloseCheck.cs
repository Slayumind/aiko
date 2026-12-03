using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.App;
using Aiko.Core;

namespace Aiko.Checks;

/// --try-row-close: the close of a session row takes two clicks (D-531). A window off the screen
/// holds the list of the snapshot. The mouse comes onto the row "Меню значка" and its cross asks;
/// leaving the row, Esc and a list drawn anew with the mouse away take the question back; only
/// the tick closes the session. Nothing reaches other windows or the desktop.
static class TerminalRowCloseCheck
{
    private const string RowName = "Меню значка";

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
            var panel = TerminalSnapshot.Window(null);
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

            Enter(Row(panel));
            await Task.Delay(400);
            Check("on hover the row shows the cross", Shown(Row(panel), Strings.TerminalCloseSession) is not null);

            Click(Shown(Row(panel), Strings.TerminalCloseSession));
            await Task.Delay(200);
            Check("a click on the cross asks: the tick and the arrow back", Shown(Row(panel), Strings.Cancel) is not null);
            Check("one click closes nothing", closed.Count == 0);

            Leave(Row(panel));
            await Task.Delay(400);
            Check("leaving the row takes the question back", Shown(Row(panel), Strings.Cancel) is null && closed.Count == 0);

            Enter(Row(panel));
            await Task.Delay(400);
            Click(Shown(Row(panel), Strings.TerminalCloseSession));
            await Task.Delay(200);
            panel.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(panel), 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            await Task.Delay(200);
            Check("Esc takes the question back", Shown(Row(panel), Strings.Cancel) is null && closed.Count == 0);

            Click(Shown(Row(panel), Strings.TerminalCloseSession));
            await Task.Delay(200);
            // The mouse of this check is never over the window, so the list drawn anew finds it
            // gone; under a real mouse the row stays lit and keeps asking.
            panel.Show(panel.ShownView!);
            await Task.Delay(400);
            Enter(Row(panel));
            await Task.Delay(400);
            Check("the list drawn anew with the mouse away drops the question", Shown(Row(panel), Strings.Cancel) is null && closed.Count == 0);

            // The row is done and its program runs, so the tick says it stops the program.
            Click(Shown(Row(panel), Strings.TerminalCloseSession));
            await Task.Delay(200);
            Click(Shown(Row(panel), Strings.TerminalStopAndClose));
            await Task.Delay(200);
            Check("the tick closes the session, once", closed is ["a3"]);

            window.Close();
            File.WriteAllLines(reportPath, report);
            application.Shutdown();
        };
        application.Run();
        return failed ? 1 : 0;
    }

    /// The ground of the row: the element with the menu of the row.
    private static FrameworkElement Row(DependencyObject panel) =>
        Descendants(panel).OfType<Border>().First(border => border.ContextMenu is not null
            && Descendants(border).OfType<TextBlock>().Any(text => text.Text == RowName));

    /// The button of the row with this tip that can be seen now.
    private static ButtonBase? Shown(DependencyObject row, string tip) =>
        Descendants(row).OfType<ButtonBase>().FirstOrDefault(button => button.ToolTip as string == tip && button.IsVisible);

    private static void Enter(UIElement row) =>
        row.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });

    private static void Leave(UIElement row) =>
        row.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseLeaveEvent });

    private static void Click(ButtonBase? button) =>
        button?.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var at = 0; at < VisualTreeHelper.GetChildrenCount(parent); at++)
        {
            var child = VisualTreeHelper.GetChild(parent, at);
            yield return child;
            foreach (var deeper in Descendants(child))
            {
                yield return deeper;
            }
        }
    }
}
