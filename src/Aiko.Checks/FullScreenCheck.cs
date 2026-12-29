using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.Checks;

/// --try-full-screen report.txt: a program that takes the whole screen of a command line gets every key
/// and every click (vim, less). A real window runs Git Bash in a temporary folder and keeps nothing on
/// disk. The keys are put into the queue of the window of the terminal, as the keyboard puts them: q
/// ends less, and i, a word, Esc, :wq and Enter write the word into a file with vim. While such a
/// program runs there is no editor under it and no pair of the editor in the keys line; after it both
/// are back with the keyboard. A visit to the settings gives the keys back to the program.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class FullScreenCheck
{
    private const int KeyDown = 0x0100;
    private const int KeyUp = 0x0101;
    private const int Letter = 0x0102;
    private const int LeftButtonDown = 0x0201;
    private const int LeftButtonUp = 0x0202;
    private const int Escape = 0x1B;
    private const int Enter = 0x0D;

    public static int Run(string reportPath)
    {
        var report = new List<string>();
        var failed = false;
        void Check(string what, bool ok, string detail = "")
        {
            failed |= !ok;
            report.Add($"{(ok ? "PASS" : "FAIL")} {what}{(detail.Length > 0 ? $" ({detail})" : "")}");
        }

        if (ShellLaunch.Find().Name != "bash")
        {
            File.WriteAllLines(reportPath, ["SKIP the command line is not Git Bash"]);
            return 0;
        }

        var work = CheckFolder.Fresh("full-screen");
        Directory.CreateDirectory(work);
        var note = Path.Combine(work, "note.txt");
        File.WriteAllText(note, string.Concat(Enumerable.Repeat("lantern\n", 200)));

        const string id = "full-screen-shell";
        var settings = new EnvironmentSettings([new AikoEnvironment("Check", [Path.Combine(work, ".claude")]) { OfficeFolder = Path.Combine(work, "office") }]);
        var sessions = TerminalSessions.Empty
            .Add(id, "Check", work, "shell", DateTimeOffset.UtcNow.ToUnixTimeSeconds(), SessionKind.Shell)
            .Opened(id);

        var application = AppLook.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        application.Startup += async (_, _) =>
        {
            var host = new TerminalHost(settings, sessions, _ => null, () => (null, null), keepsNothing: true);
            host.Show();
            await Until(() => host.AnyRunning && host.TerminalForCheck?.Drawn == true, 15000);
            // With nothing running the window opens on the Office, and the sign on the island leads out of it.
            Check("the window opens on the Office", host.OfficePageForCheck is not null);
            host.OpenSession(id);
            Check("a click on the sign of a session closes the Office", host.OfficePageForCheck is null);
            host.OpenSettings(SettingsPanel.GeneralPageKey);
            host.OpenSession(id);
            Check("a click on the sign of a session closes the settings", host.SettingsPageForCheck is null);

            bool Typing() => host.EditorForCheck.IsVisible && host.EditorForCheck.IsKeyboardFocusWithin
                && host.KeysLineSaysForCheck(Strings.KeysAskCommand);
            // The terminal is a window of its own: WPF sees no element with the focus there, Windows does.
            IntPtr Screen() => host.TerminalForCheck is { } shown
                ? Tree.Walk(shown).OfType<HwndHost>().Select(part => part.Handle).FirstOrDefault(handle => handle != IntPtr.Zero) : IntPtr.Zero;
            bool Program() => host.TerminalForCheck is { FullScreen: true } && Screen() is var screen && screen != IntPtr.Zero && GetFocus() == screen;
            string Now() => $"{(host.TerminalForCheck?.FullScreen == true ? "whole screen" : "blocks")}, editor {(host.EditorForCheck.IsVisible ? "shown" : "hidden")}, keys with the {(host.EditorForCheck.IsKeyboardFocusWithin ? "editor" : Program() ? "program" : "window")}{(GetActiveWindow() == IntPtr.Zero ? ", another program is in front" : "")}, the screen says: {host.TerminalForCheck?.ScreenForCheck}";
            Check("the editor of the command line has the keyboard", await Until(Typing, 5000), Now());
            var terminal = host.TerminalForCheck!;
            // A new Git Bash can lose the first letter it gets: "less" ran as "ess" in 5 runs of 12, with the
            // letter there in the bytes of the console. So an empty line goes first, again if it is the one lost.
            Check("bash answers an empty line", await Until(() => terminal.PromptsForCheck > 0, 15000) && await Answers(terminal), Now());

            terminal.Type("less note.txt\r");
            Check("less has the whole screen and the keyboard", await Until(Program, 8000), Now());
            Check("no editor stands under less", await Until(() => !host.EditorForCheck.IsVisible), Now());
            Check("the keys line has no pair of the editor", !host.KeysLineSaysForCheck(Strings.KeysAskCommand)
                && !host.KeysLineSaysForCheck(Strings.KeysFindInOutput) && !host.KeysLineSaysForCheck(Strings.KeysRename));

            var child = Screen();
            PostMessage(child, LeftButtonDown, 1, At(40, 40));
            PostMessage(child, LeftButtonUp, 0, At(40, 40));
            await Task.Delay(500);
            Check("a click in less leaves the keyboard with it", Program(), Now());

            host.OpenSettings(SettingsPanel.GeneralPageKey);
            await Task.Delay(500);
            host.CloseSettings();
            Check("after the settings less has the keyboard again", await Until(Program), Now());

            PostMessage(child, Letter, 'q', 1);
            Check("q ends less, and the editor is back with the keyboard", await Until(() => !terminal.FullScreen && Typing(), 5000), Now());

            terminal.Type("vim note.txt\r");
            Check("vim has the whole screen and the keyboard", await Until(Program, 8000), Now());
            await Task.Delay(1000);
            Write(child, "ilamp ");
            Press(child, Escape);
            await Task.Delay(1200);
            Write(child, ":wq");
            Press(child, Enter);
            Check("Esc and :wq end vim, and the editor is back with the keyboard", await Until(() => !terminal.FullScreen && Typing(), 5000), Now());
            Check("the word typed in vim is in the file", File.ReadLines(note).First() == "lamp lantern", File.ReadLines(note).First());

            host.Close();
            File.WriteAllLines(reportPath, report);
            application.Shutdown();
        };
        application.Run();

        Log.Write($"--try-full-screen: {(failed ? "FAILED" : "ok")}");
        return failed ? 1 : 0;
    }

    private static async Task<bool> Answers(TerminalSurface terminal)
    {
        for (var tries = 0; tries < 3; tries++)
        {
            var before = terminal.PromptsForCheck;
            terminal.Type("\r");
            if (await Until(() => terminal.PromptsForCheck > before, 3000))
            {
                return true;
            }
        }

        return false;
    }

    private static IntPtr At(int x, int y) => (y << 16) | x;

    private static void Write(IntPtr window, string text)
    {
        foreach (var letter in text)
        {
            PostMessage(window, Letter, letter, 1);
        }
    }

    /// A key that is no letter: the queue of the window makes its character, as for the keyboard.
    private static void Press(IntPtr window, int key)
    {
        var scan = (IntPtr)((MapVirtualKey((uint)key, 0) << 16) | 1);
        PostMessage(window, KeyDown, key, scan);
        PostMessage(window, KeyUp, key, scan);
    }

    private static async Task<bool> Until(Func<bool> met, int milliseconds = 2000)
    {
        for (var waited = 0; waited < milliseconds; waited += 50)
        {
            if (met())
            {
                return true;
            }

            await Task.Delay(50);
        }

        return met();
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr window, int message, int wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr GetFocus();

    /// None while the person works in another program: GetFocus still names a window of ours then.
    [DllImport("user32.dll")]
    private static extern IntPtr GetActiveWindow();

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint code, uint kind);
}
