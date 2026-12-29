using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Aiko.App;

namespace Aiko.Checks;

/// --try-tab: whether Tab and the arrows in a terminal reach it before WPF takes them (D-370). A window
/// off the screen holds a real terminal with cmd.exe; a press of Tab and of Shift+Tab is put into the
/// queue of the window of the terminal, as the keyboard would put it, and the check sees whether the
/// hook of WindowKeys sent it to the program and emptied the message. Nothing reaches other windows
/// or the desktop.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class TerminalTabCheck
{
    private const int KeyDown = 0x0100;
    private const int Tab = 0x09;
    private const int Left = 0x25;
    private const int StopKey = 0x78;
    private const int Down = 0x28;
    private const int LetterY = 0x59;
    private const int LeftButtonDown = 0x0201;
    private const int LeftButtonUp = 0x0202;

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
            var terminal = new TerminalSurface(new PtyLaunch("cmd.exe /k", Path.GetTempPath(), new Dictionary<string, string?>()));
            var window = new Window
            {
                Left = -10000,
                Top = -10000,
                Width = 600,
                Height = 300,
                ShowInTaskbar = false,
                ShowActivated = false,
                WindowStyle = WindowStyle.None,
                Content = terminal,
            };
            window.Show();
            await Task.Delay(1500);

            var sent = new List<bool>();
            using var keys = new WindowKeys(new WindowInteropHelper(window).Handle, (_, _, _) => false)
            {
                TerminalTab = shift =>
                {
                    sent.Add(shift);
                    return true;
                },
            };

            var child = Tree.Walk(terminal).OfType<HwndHost>().Select(host => host.Handle).FirstOrDefault(handle => handle != IntPtr.Zero);
            Check("the terminal has a window of its own", child != IntPtr.Zero);

            PostMessage(child, KeyDown, Tab, IntPtr.Zero);
            await Task.Delay(500);
            Check("Tab put into the window of the terminal goes to the program", sent.Count == 1 && !sent[0]);

            // An arrow goes to the terminal's own window past the navigation of WPF, which would move
            // the focus over the buttons of the window with it.
            var arrows = new List<int>();
            keys.ArrowSent += key => arrows.Add(key);
            PostMessage(child, KeyDown, Left, IntPtr.Zero);
            PostMessage(child, KeyDown, Down, IntPtr.Zero);
            await Task.Delay(500);
            Check("Left and Down put into the window of the terminal go to it past WPF", arrows is [Left, Down]);

            // A question of the window takes a plain key from the terminal's own window, where WPF
            // never sees it: the first Y of the guard answers it (D-594). Without a question the key
            // stays the program's.
            var asked = new List<System.Windows.Input.Key>();
            var holds = true;
            keys.QuestionKey = (key, _) =>
            {
                asked.Add(key);
                return holds && key == System.Windows.Input.Key.Y;
            };
            PostMessage(child, KeyDown, LetterY, IntPtr.Zero);
            await Task.Delay(500);
            Check("Y put into the window of the terminal reaches the question first", asked is [System.Windows.Input.Key.Y]);
            holds = false;
            PostMessage(child, KeyDown, LetterY, IntPtr.Zero);

            // A busy machine takes the message later: wait for it up to two seconds.
            for (var waited = 0; waited < 2000 && asked.Count < 2; waited += 100)
            {
                await Task.Delay(100);
            }

            Check($"with no question Y is offered and stays the program's ({string.Join(",", asked)})", asked.Count == 2);

            // A question before a delete keeps the terminal out too: no key is typed into the program,
            // and a press does not give it the keys (OpenQuestion).
            var asks = true;
            keys.Asks = () => asks;
            var clicks = 0;
            keys.ClickedInside += () => clicks++;
            arrows.Clear();
            PostMessage(child, KeyDown, Left, IntPtr.Zero);
            PostMessage(child, KeyDown, Tab, IntPtr.Zero);
            PostMessage(child, LeftButtonDown, 0, IntPtr.Zero);
            PostMessage(child, LeftButtonUp, 0, IntPtr.Zero);
            await Task.Delay(500);
            Check("an open question keeps keys and presses from the terminal", arrows.Count == 0 && sent.Count == 1 && clicks == 0);

            // The key that stops a dictation in progress is asked before the question holds the rest. It
            // goes to the window: the real one is held with Ctrl, which a posted message cannot say.
            var stops = 0;
            keys.StopKey = (key, _) => key == System.Windows.Input.Key.F9 && ++stops > 0;
            PostMessage(new WindowInteropHelper(window).Handle, KeyDown, StopKey, IntPtr.Zero);
            PostMessage(child, KeyDown, Tab, IntPtr.Zero);
            await Task.Delay(500);
            Check("the key that stops a dictation still works", stops == 1 && sent.Count == 1);
            asks = false;
            PostMessage(child, KeyDown, Tab, IntPtr.Zero);
            await Task.Delay(500);
            Check("answered, it gives them back", sent.Count == 2);

            terminal.Close();
            window.Close();
            File.WriteAllLines(reportPath, report);
            application.Shutdown();
        };
        application.Run();
        return failed ? 1 : 0;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr window, int message, int wParam, IntPtr lParam);
}
