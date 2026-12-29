using System.IO;
using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.Checks;

/// The checks and snapshots of Aiko, apart from the product (D-420). Each one draws or drives a part
/// of the real app and exits. The installer does not carry this program: a check may change the files
/// it tries, and a person should never start one by chance. Some take the real mouse or spend limits:
/// README.md here says which, so read it before you start one.
[SupportedOSPlatform("windows10.0.17763")]
static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        ShipSound.Silent = true;
        PinPainter.Off = true;
        CheckHome.Open(args.FirstOrDefault() ?? "");

        // Before any window is made: the words are picked when a control is created. AIKO_TRY_LANGUAGE=
        // English or Russian draws in that language and leaves the settings file alone.
        LanguageChoice.Apply(
            Enum.TryParse<AikoLanguage>(Environment.GetEnvironmentVariable("AIKO_TRY_LANGUAGE"), ignoreCase: true, out var tryLanguage)
                ? tryLanguage
                : SettingsStore.Load().Language);

        // The states a snapshot of the settings asks for (SettingsScene): AIKO_TRY_UPDATE=UpToDate,
        // Available, Downloading, Ready, CheckFailed, DownloadFailed or CannotInstall;
        // AIKO_TRY_MEMORY_FILE=<path> draws the memory from that file; AIKO_TRY_MEMORY=open, edit, add,
        // remove or erase.
        SettingsScene.Update = Enum.TryParse<UpdateStage>(Environment.GetEnvironmentVariable("AIKO_TRY_UPDATE"), out var stage) ? stage : null;
        SettingsScene.MemoryFile = Environment.GetEnvironmentVariable("AIKO_TRY_MEMORY_FILE");
        SettingsScene.MemoryState = Environment.GetEnvironmentVariable("AIKO_TRY_MEMORY");

        // AIKO_TRY_AGENT=Waiting or another AccountStage draws the account of Codex at that stage.
        SettingsScene.AgentStage = Enum.TryParse<AccountStage>(Environment.GetEnvironmentVariable("AIKO_TRY_AGENT"), out var account) ? account : null;

        // AIKO_TRY_HOME=<folder> puts a made-up home in the place of the real one, with its accounts and the
        // files of Aiko: a picture of the settings then shows nothing of the person at this computer.
        if (Environment.GetEnvironmentVariable("AIKO_TRY_HOME") is { Length: > 0 } home)
        {
            ThisComputer.MoveTo(System.IO.Path.GetFullPath(home));
        }

        // AIKO_TRY_ENVIRONMENTS=<environments.json> draws the environments and their Office folders
        // from that file; the real list is not read, and nothing is saved.
        SettingsScene.EnvironmentsFile = Environment.GetEnvironmentVariable("AIKO_TRY_ENVIRONMENTS") is { Length: > 0 } madeUp ? madeUp : null;

        // A snapshot draws a window at once and reads its pixels. Anything still fading in would be
        // caught half there.
        if (args is [var first, ..] && first.StartsWith("--snapshot", StringComparison.Ordinal))
        {
            Motion.TurnOff();

            // The heads follow the width of the window, and a picture has none.
            if (double.TryParse(Environment.GetEnvironmentVariable("AIKO_TRY_WIDTH"), System.Globalization.CultureInfo.InvariantCulture, out var shown))
            {
                Head.WidthForSnapshot = shown;
            }

            // No application runs here, so an answer that a page waits for would come back on another
            // thread, and WPF would stop the program.
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        }

        // The icon sheets draw the rings in the colours of the tokens, which WPF reads from the resources
        // of the app only once an Application exists. They open no window, so nothing else makes one.
        if (args is ["--snapshot-icon", ..])
        {
            _ = AppLook.Install(new Application());
        }

        // Draw the icon into a file and stop. Windows hides new tray icons in the overflow area,
        // so this is the only way to look at the drawing itself.
        if (args is ["--snapshot-icon", var faceIconPath, "faces", ..])
        {
            IconSheet.WriteFaces(faceIconPath);
            return;
        }

        if (args is ["--snapshot-icon", var badgeIconPath, "badges", ..])
        {
            IconSheet.WriteBadges(badgeIconPath);
            return;
        }

        if (args is ["--show-button", var buttonState, ..])
        {
            ButtonCheck.Run(buttonState);
            return;
        }

        // The icon of a pin written into a copy of a shortcut and read back: --try-pin copy.lnk icon.ico report.txt (D-632)
        if (args is ["--try-pin", var shortcut, var pinIcon, var pinReport])
        {
            var pin = new PinShortcut(shortcut, null, FromButton: false);
            File.WriteAllLines(pinReport, [$"before: {pin.Icon()}", $"put: {pin.Put(pinIcon)}", $"after: {pin.Icon()}"]);
            return;
        }

        if (args is ["--snapshot-icon", var iconPath, ..])
        {
            IconSheet.Write(iconPath);
            return;
        }

        // The window of one card from an Office folder (OfficeCardSnapshot).
        if (args is ["--snapshot-office-card", ..])
        {
            Environment.Exit(OfficeCardSnapshot.Run(args));
            return;
        }

        // The window of one release, or of a new one, from an Office folder (OfficeReleaseSnapshot).
        if (args is ["--snapshot-office-release", ..])
        {
            Environment.Exit(OfficeReleaseSnapshot.Run(args));
            return;
        }

        // One screen of the Office from an Office folder (OfficeSnapshot).
        if (args is ["--snapshot-office", ..])
        {
            Environment.Exit(OfficeSnapshot.Run(args));
            return;
        }

        // The shared parts of the screens of the series on one sheet: --snapshot-series out.png
        if (args is ["--snapshot-series", var seriesPath, ..])
        {
            _ = AppLook.Install(new Application());
            SeriesSheet.Write(seriesPath);
            return;
        }

        // Every part of the new look on one sheet: --snapshot-look out.png [100 | 115 | 130]
        if (args is ["--snapshot-look", var lookPath, ..])
        {
            LookSheet.Write(lookPath, args.Length > 2 && double.TryParse(args[2], out var zoom) ? zoom : 100);
            return;
        }

        // The tip of the windows in both languages (Theme/ToolTip.xaml).
        if (args is ["--snapshot-tip", var tipPath, ..])
        {
            TipSheet.Write(tipPath);
            return;
        }

        // Every face, on a dark and a light taskbar, at the sizes the tray uses.
        if (args is ["--snapshot-faces", var facesPath, ..])
        {
            FaceSheet.Write(facesPath);
            return;
        }

        // Adds the status line to one folder and says in the log what happened. For the question
        // "why can Aiko not write to my settings file", and for trying the change on a copy.
        if (args is ["--try-access", var folder, ..])
        {
            var bridge = BridgePath.Current();
            var outcome = bridge is null
                ? PatchOutcome.Failed(PatchProblem.BridgeUnknown)
                : ClaudeSettingsFile.AddBridge(folder, bridge);

            // The name, not the path. PRIVACY.md says the log holds a Claude Code folder name and
            // not the path to it, and a promise in that file has to hold for every code path.
            Log.Write($"--try-access {FolderName(folder)}: changed={outcome.Changed} problem={outcome.Problem}");
            Environment.Exit(outcome.Changed ? 0 : 1);
            return;
        }

        // The other half of --try-access: puts the status line back for one folder. Uninstalling
        // does this for every folder, and that is not something to try out on a live machine.
        if (args is ["--try-restore", var restoreFolder, ..])
        {
            var outcome = ClaudeSettingsFile.RemoveAiko(restoreFolder);
            Log.Write($"--try-restore {FolderName(restoreFolder)}: changed={outcome.Changed} problem={outcome.Problem}");
            Environment.Exit(outcome.Changed ? 0 : 1);
            return;
        }

        // The persona plugin for one temperament, written into a folder for tools/persona-evals:
        // --write-persona-plugin Musou <folder>. The real persona.json is not read or changed.
        if (args is ["--write-persona-plugin", var temperamentName, var personaFolder, ..])
        {
            if (!Enum.TryParse<Temperament>(temperamentName, ignoreCase: true, out var temperament) || BridgePath.Current() is not { } bridge)
            {
                Environment.Exit(1);
                return;
            }

            foreach (var (relative, content) in PersonaPlugin.Files(temperament, bridge))
            {
                var path = Path.Combine(personaFolder, relative.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, content, new System.Text.UTF8Encoding(false));
            }

            Environment.Exit(0);
            return;
        }

        // Aiko's skills the way the plugin sync installs them, into throwaway folders:
        // --try-skills <marketplace folder> <config folder>. Three runs: install; the same again, so
        // nothing is copied or updated; then the skills switched off, so the plugin is disabled.
        if (args is ["--try-skills", var marketFolder, var skillConfig, ..])
        {
            var cli = new ClaudeCli(ClaudeLauncher.FindClaude()!);
            var plugin = AikoMarketplace.PluginId(SkillCatalog.PluginName);
            for (var run = 1; run <= 3; run++)
            {
                var changed = SkillShelf.CopyTo(marketFolder);
                var file = AikoMarketplace.FileIn(ThisComputer.Platform, marketFolder);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, AikoMarketplace.Json(@"""C:\none\Aiko.Bridge.exe"" plugin aiko-persona", SkillShelf.Shipped));

                var steps = new List<PluginStep>();
                if (run == 1)
                {
                    steps.Add(new PluginStep(PluginStepKind.AddMarketplace, marketFolder));
                    steps.Add(new PluginStep(PluginStepKind.Install, plugin));
                }
                else if (changed)
                {
                    steps.Add(new PluginStep(PluginStepKind.Update, plugin));
                }

                if (run == 3)
                {
                    steps.Add(new PluginStep(PluginStepKind.Disable, plugin));
                }

                var results = PluginReconciler.Apply(cli, skillConfig, steps);
                Log.Write($"--try-skills run {run}: skills {string.Join(", ", SkillShelf.Skills)}, copied {changed}, "
                    + string.Join(", ", results.Select(r => $"{r.Step.Kind} {r.Step.Target} exit {r.Result.ExitCode}")));
            }

            return;
        }

        // Direct mode with an expired token, on a throwaway folder with a fake credentials file:
        // --try-direct-expired <empty folder>. Aiko must wait for Claude Code, send nothing and leave
        // the file exactly as it was. Never pointed at a real account folder.
        if (args is ["--try-direct-expired", var expiredFolder, ..])
        {
            Environment.Exit(TryDirectExpired(expiredFolder));
            return;
        }

        // The whole way from a hook to a face, on a made-up environment: the real bridge writes the
        // session file, the watcher sees it and the player shows and hides faces. Draws nothing.
        if (args is ["--try-activity", ..])
        {
            TryActivity();
            return;
        }

        // What uninstalling does to the plugins of one folder: the keys, then claude.exe with the
        // same 20 second budget. Meant for a throwaway config folder, not a live one.
        if (args is ["--try-plugin-removal", var pluginFolder, ..])
        {
            var started = DateTimeOffset.UtcNow;
            var keys = ClaudeSettingsFile.RemoveAiko(pluginFolder);
            PluginSync.RemoveNow([pluginFolder], started + TimeSpan.FromSeconds(20));
            Log.Write($"--try-plugin-removal {FolderName(pluginFolder)}: keys changed={keys.Changed}, took {(DateTimeOffset.UtcNow - started).TotalSeconds:0.0} s");
            Environment.Exit(keys.Problem == PatchProblem.None ? 0 : 1);
            return;
        }

        // Draws the circle of the "working" sign on the pixels of every zoom and checks it stays round.
        if (args is ["--try-pixel-circle", ..])
        {
            Environment.Exit(PixelCircleCheck.Run());
            return;
        }

        // Starts the real shell without writing anything and walks it through the icon, the card,
        // a face, the island and the settings window.
        if (args is ["--try-shell", ..])
        {
            Environment.Exit(ShellCheck.Run());
            return;
        }

        // Closed terminals give their windows back: --try-surface-leak report.txt
        if (args is ["--try-surface-leak", var leakReport, ..])
        {
            Environment.Exit(SurfaceLeakCheck.Run(leakReport));
            return;
        }

        // A running command line through every way out: --try-stop report.txt (D-351)
        if (args is ["--try-stop", var stopReport, ..])
        {
            Environment.Exit(StopCheck.Run(stopReport));
            return;
        }

        // Throws in an empty app three times and checks that it lives on and closes its windows.
        if (args is ["--try-crash-guard", ..])
        {
            Environment.Exit(CrashGuardCheck.Run());
            return;
        }

        // Layout faults of the new look: frames and the shape of the island.
        if (args is ["--try-look", var lookReport, ..])
        {
            Environment.Exit(LookCheck.Run(lookReport));
            return;
        }

        // Drags the island with the real mouse to the left edge and checks where it lands.
        if (args is ["--try-island", ..])
        {
            Environment.Exit(IslandCheck.Run());
            return;
        }

        // Drags an island to the bottom edge from code and holds it there, to look at the slot.
        if (args is ["--try-landing", ..])
        {
            Environment.Exit(IslandCheck.TryLanding());
            return;
        }

        // Unfolds an island at the top of the screen from code and logs its size on the way.
        if (args is ["--try-unfold", ..])
        {
            Environment.Exit(IslandCheck.TryUnfold());
            return;
        }

        // Shows the slot of the landing at the bottom of the screen for a moment, without touching the mouse.
        if (args is ["--try-slot", ..])
        {
            Environment.Exit(IslandCheck.ShowSlot());
            return;
        }

        // The store of the Office window on an Office of its own in the temp folder.
        if (args is ["--try-office-store", var storeReport, ..])
        {
            Environment.Exit(OfficeStoreCheck.Run(storeReport));
            return;
        }

        // Uses the settings window with the real mouse and keyboard, then puts the environments back.
        if (args is ["--try-settings", ..])
        {
            Environment.Exit(SettingsCheck.Run());
            return;
        }

        // Opens the window of the terminal on the real sessions, without the rest of Aiko. Its
        // terminals run the real Claude Code and shells. The limits come from the status line only.
        if (args is ["--try-terminal", ..])
        {
            var environments = SettingsStore.LoadEnvironments();
            if (environments.Environments.Count == 0)
            {
                Environment.Exit(1);
                return;
            }

            var terminalApp = AppLook.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
            var numbers = new ShellNumbers(new SnapshotWatcher());
            numbers.ReadAccounts();
            var terminal = new TerminalHost(environments, SettingsStore.LoadTerminal(), numbers.SnapshotFor, numbers.IconRows);
            terminal.Closed += terminalApp.Shutdown;
            terminal.Show();
            terminalApp.Run();
            return;
        }

        // Reads a recorded phrase with the whisper the app ships, the way a recording is read. A door
        // for checks: the text goes to the log, so use a phrase made for testing.
        if (args is ["--try-voice", var voiceModel, var voiceWav, ..])
        {
            var started = System.Diagnostics.Stopwatch.StartNew();
            using var recognizer = LocalRecognizer.Open(voiceModel, "ru", "Aiko, in-progress, TalkInput.cs.");
            var loaded = started.ElapsedMilliseconds;
            var text = recognizer?.Read(TryVoiceSamples(voiceWav)) ?? "";
            Log.Write($"--try-voice: whisper {(WhisperNative.Ready ? "ready" : "missing")}, loaded in {loaded} ms, "
                + $"read in {started.ElapsedMilliseconds - loaded} ms: {text}");
            Environment.Exit(recognizer is null ? 1 : 0);
            return;
        }

        // The same with OpenAI (D-317), played in real time. The key comes from OPENAI_API_KEY, not
        // from Credential Manager, so a check never touches the stored one. Costs a fraction of a cent.
        if (args is ["--try-voice-cloud", var cloudWav, ..])
        {
            Environment.Exit(TryVoiceCloud(cloudWav).GetAwaiter().GetResult());
            return;
        }

        // A program in a pseudo console, closed while it still prints: Aiko must outlive it. Opens
        // no window and starts no Claude Code.
        // Whether a change of a session name can freeze the list: --try-rename <report>
        if (args is ["--try-rename", var renameReport, ..])
        {
            Environment.Exit(TerminalRenameCheck.Run(renameReport));
            return;
        }

        // A started session comes back to its conversation only when it was saved: --try-stopped <report>
        if (args is ["--try-stopped", var stoppedReport, ..])
        {
            Environment.Exit(StoppedCheck.Run(stoppedReport));
            return;
        }

        // No part of the window is made anew when what it shows is the same: --try-steady <report> [office folder]
        if (args is ["--try-steady", var steadyReport, ..])
        {
            Environment.Exit(SteadyRedrawCheck.Run(steadyReport, args.Length > 2 ? args[2] : null));
            return;
        }

        // Without motion a screen stands as it ends, at once: --try-calm <report> <office folder>
        if (args is ["--try-calm", var calmReport, var calmOffice, ..])
        {
            Environment.Exit(CalmCheck.Run(calmReport, calmOffice));
            return;
        }

        // The left column of the window from two branches: --try-column <report>
        if (args is ["--try-column", var titleTabsReport, ..])
        {
            Environment.Exit(TerminalColumnCheck.Run(titleTabsReport));
            return;
        }

        // Whether a session closes only by a hold of two seconds (D-557): --try-row-close <report>
        if (args is ["--try-row-close", var rowCloseReport, ..])
        {
            Environment.Exit(TerminalRowCloseCheck.Run(rowCloseReport));
            return;
        }

        // The keys of the Office as a person presses them, on copies: --try-office-keys <report> <office folder>...
        if (args is ["--try-office-keys", var keysReport, ..] && args.Length > 2)
        {
            Environment.Exit(OfficeKeysCheck.Run(keysReport, args[2..]));
            return;
        }

        // The shared parts of Keyline on the real screen: --try-keyline <report> <folder for pictures>
        if (args is ["--try-keyline", var keylineReport, var keylinePictures, ..])
        {
            Environment.Exit(KeylineCheck.Run(keylineReport, keylinePictures));
            return;
        }

        // What is left under a terminal when it hides (D-568): --try-ground <report> [picture.png]
        if (args is ["--try-ground", var groundReport, ..])
        {
            Environment.Exit(TerminalGroundCheck.Run(groundReport, args.Length > 2 ? args[2] : null));
            return;
        }

        // Whether Tab in a terminal reaches the program before WPF: --try-tab <report>
        if (args is ["--try-tab", var tabReport, ..])
        {
            Environment.Exit(TerminalTabCheck.Run(tabReport));
            return;
        }

        // Whether vim and less get every key and a click in a command line: --try-full-screen <report>
        if (args is ["--try-full-screen", var fullScreenReport, ..])
        {
            Environment.Exit(FullScreenCheck.Run(fullScreenReport));
            return;
        }

        // The editor with a real Claude Code and a Git Bash, off the screen: --try-editor <folder> <report>
        if (args is ["--try-editor", var editorFolder, var editorReport, ..])
        {
            Environment.Exit(TerminalEditorCheck.Run(editorFolder, editorReport));
            return;
        }

        // A real Claude Code with the hook of the terminal, in a pseudo console: --try-terminal-hooks <folder> <report>
        if (args is ["--try-terminal-hooks", var hookFolder, var hookReport, ..])
        {
            Environment.Exit(TerminalHookCheck.Run(hookFolder, hookReport));
            return;
        }

        if (args is ["--try-pty", ..])
        {
            Environment.Exit(TryPty());
            return;
        }

        // Where Aiko would find Claude Code, read from a fresh PATH. Opens nothing.
        if (args is ["--try-claude", ..])
        {
            var claude = ClaudeLauncher.FindClaude();
            Log.Write($"--try-claude: {(claude is null ? "not found" : Path.GetFileName(Path.GetDirectoryName(claude)) + "\\" + Path.GetFileName(claude))}");
            Environment.Exit(claude is null ? 1 : 0);
            return;
        }

        // Sets the command folder up from the installed shim, reports what is in it and removes it
        // again. PATH is not touched: that part is checked in Windows Sandbox.
        if (args is ["--try-commands", ..])
        {
            var ok = CommandFolder.Sync(SettingsStore.LoadEnvironments());
            var files = ok ? Directory.EnumerateFiles(CommandFolder.Folder).Select(Path.GetFileName) : [];
            Log.Write($"--try-commands: set up={ok}, files: {string.Join(", ", files)}");
            if (ok)
            {
                Directory.Delete(CommandFolder.Folder, recursive: true);
            }

            Environment.Exit(ok ? 0 : 1);
            return;
        }

        // Turns the account switching functions off and on again in a copy of a profile, and
        // checks that the copy came back byte for byte. For trying it without touching the real one.
        if (args is ["--try-profile", var profileCopy, ..])
        {
            var before = File.ReadAllBytes(profileCopy);
            var found = PowerShellProfile.FindClaudeSwitchers(System.Text.Encoding.Latin1.GetString(before));
            var turnedOff = PowerShellProfiles.TurnOff(profileCopy, found);
            var remaining = PowerShellProfile.FindClaudeSwitchers(File.ReadAllText(profileCopy, System.Text.Encoding.Latin1)).Count;
            var backupThere = File.Exists(profileCopy + PowerShellProfiles.BackupSuffix);

            var text = System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(profileCopy));
            File.WriteAllBytes(profileCopy, System.Text.Encoding.Latin1.GetBytes(PowerShellProfile.TurnOn(text)));
            File.Delete(profileCopy + PowerShellProfiles.BackupSuffix);
            var same = before.AsSpan().SequenceEqual(File.ReadAllBytes(profileCopy));

            Log.Write($"--try-profile: found {found.Count} ({string.Join(", ", found.Select(f => f.Name))}), turned off={turnedOff}, left after={remaining}, backup={backupThere}, same bytes after on={same}");
            Environment.Exit(same && turnedOff && remaining == 0 ? 0 : 1);
            return;
        }

        // The checkpoint of shell blocks in a window: --try-shell-view report.txt [picture.png] (D-412)
        if (args is ["--try-shell-view", var viewReport, ..])
        {
            Environment.Exit(ShellViewCheck.Run(viewReport, args.Length > 2 ? args[2] : null));
            return;
        }

        // Every shell with Aiko's marks in a real ConPTY: --try-shell-blocks out-folder [test-project] (D-412)
        if (args is ["--try-shell-blocks", var blocksFolder, ..])
        {
            Environment.Exit(ShellBlocksCheck.Run(blocksFolder, args.Length > 2 ? args[2] : null));
            return;
        }

        // The terminal window at rest draws nothing: --try-idle report.txt [part of --snapshot-terminal]
        if (args is ["--try-idle", var idleReport, ..])
        {
            Environment.Exit(IdleCheck.Run(idleReport, args.Length > 2 ? args[2] : null, args[Math.Min(3, args.Length)..]));
            return;
        }

        // The terminal window on made up sessions: --snapshot-terminal out.png [folders | loader];
        // a screen of the Office in the whole window: office:<page>[:deck] <office folder> [other office folder]
        if (args is ["--snapshot-terminal", var terminalPath, ..])
        {
            TerminalSnapshot.Write(terminalPath, args.Length > 2 ? args[2] : null, args[Math.Min(3, args.Length)..]);
            return;
        }

        // The window from two branches in a state of its mockup (D-595):
        // --snapshot-window out.png <state> <office folder> [other office folder]
        if (args is ["--snapshot-window", var windowPath, var windowState, ..])
        {
            WindowSnapshot.Write(windowPath, windowState, args[3..]);
            return;
        }

        // The window for the page of Aiko, on made-up projects: --snapshot-site out.png
        // <plan | agents | guard | spend> <folder of the scene>
        if (args is ["--snapshot-site", var sitePath, var siteView, var siteFolder])
        {
            SiteSnapshot.Write(sitePath, siteView, siteFolder);
            return;
        }

        // Every state of the island in one picture: --snapshot-island-sheet out.png
        if (args is ["--snapshot-island-sheet", var islandSheetPath])
        {
            IslandSheet.Write(islandSheetPath);
            return;
        }

        // The percent of the island that breaks, in its first frame: --try-island-moves out.png
        if (args is ["--try-island-moves", var islandMovesPath])
        {
            IslandSheet.WriteMoves(islandMovesPath);
            return;
        }

        if (args is ["--snapshot-island", var islandPath, ..])
        {
            var edge = args.Length > 2 && Enum.TryParse<ScreenEdge>(args[2], true, out var asked)
                ? asked
                : ScreenEdge.Top;

            // --snapshot-island out.png Left open: the island unfolded, as on a hover.
            // --snapshot-island out.png Top face: a face in place of the rings.
            var panel = new IslandPanel();
            panel.Show(CardSnapshot.Example(), edge);
            if (args is [.., "open"])
            {
                panel.Unfold(true, animate: false);
            }

            // --snapshot-island out.png Left sessions: one session waits, one is done, one stopped
            // and two work (D-364, D-409).
            if (args is [.., "sessions"])
            {
                panel.ShowSessions(new SessionCounts(Working: 2, Waiting: 1, Done: 1, Stopped: 1, FirstWaiting: "a2"));
            }

            if (args is [.., "face"])
            {
                panel.SetFace(IconFrame.WholeFace, FaceDrawing.For(AikoFace.Done, FaceGround.Dark, 18));
                panel.MarkForMeasure();
            }

            Snapshot.Write(panel, islandPath);
            return;
        }

        if (args is ["--spend-scan", var spendReport])
        {
            // The spend journal on the real logs (D-556): reads what is new, then the window of 7 and
            // 30 days of both environments, in weighted millions. It works on copies of the Office
            // folders: Aiko that runs now writes the same files, and two writers would count twice.
            var real = SettingsStore.LoadEnvironments();
            var settings = real with
            {
                Environments = [.. real.Environments.Select((environment, at) =>
                {
                    if (environment.OfficeFolder is not { } office || !Directory.Exists(office))
                    {
                        return environment;
                    }

                    var copy = CheckFolder.Fresh("spend-office-" + at);
                    Directory.CreateDirectory(copy);
                    foreach (var file in Directory.GetFiles(office, "*.json"))
                    {
                        File.Copy(file, Path.Combine(copy, Path.GetFileName(file)), overwrite: true);
                    }

                    return environment with { OfficeFolder = copy };
                })],
            };
            var watch = System.Diagnostics.Stopwatch.StartNew();
            SpendScan.RunAsync(settings).GetAwaiter().GetResult();
            var counts = SpendScan.Load(settings.Environments, DateOnly.FromDateTime(DateTime.Now));
            var lines = new List<string> { $"scan {watch.Elapsed.TotalSeconds:0.0} s, {counts.Count} counters" };
            foreach (var days in new[] { 7, 30 })
            {
                var view = Aiko.Core.Office.SpendBoard.View(counts, DateOnly.FromDateTime(DateTime.Now), days, null);
                lines.Add($"{days} days: total {view.Total / 1e6:0.0} M");
                lines.Add("  envs: " + string.Join(", ", view.Environments.Select(r => $"{r.Name} {r.Weight / 1e6:0.0}")));
                lines.Add("  providers: " + string.Join(", ", view.Providers.Select(r => $"{r.Name} {r.Weight / 1e6:0.0}")));
                lines.Add("  decks: " + string.Join(", ", view.Decks.Select(d => $"{d.Deck ?? "other"} {d.Weight / 1e6:0.0}")));
                lines.Add("  releases: " + string.Join(", ", view.Releases.Select(r => $"{r.Deck}#{r.Name} {r.Weight / 1e6:0.0}")));
                lines.Add("  skills: " + string.Join(", ", view.Skills.Select(r => $"{r.Name} {r.Weight / 1e6:0.0}")));
                lines.Add("  agents: " + string.Join(", ", view.Agents.Select(r => $"{r.Name} {r.Weight / 1e6:0.0}")));
            }

            File.WriteAllLines(spendReport, lines);
            return;
        }

        // The first run by the keyboard (D-616): --try-first-run <report>
        if (args is ["--try-first-run", var firstRunReport, ..])
        {
            Environment.Exit(FirstRunCheck.Run(firstRunReport));
            return;
        }

        // Every step of the first run on a made up computer: --try-first-run-sheet <folder>
        if (args is ["--try-first-run-sheet", var firstRunFolder])
        {
            FirstRunSheet.Write(firstRunFolder);
            return;
        }

        if (args is ["--snapshot-wizard", var wizardPath, ..])
        {
            // The first run as the terminal window shows it, one step at a time, at the item asked
            // for by name, or on its last page with made up answers:
            // --snapshot-wizard out.png Commands | Done | Start [width] [height]
            var name = args.Length > 2 ? args[2] : "";
            ChecklistAnswers? answers = name is "Done" or "Start"
                ? new ChecklistAnswers { Access = true, Commands = false, FoldersVisited = true, Persona = true, Office = name == "Done", Stats = false, AccountsSeen = true, PlaceSeen = true, SecondSkipped = true, Place = 1 }
                : null;
            var checklist = new SettingsPanel(SettingsPanel.ChecklistPageKey, firstRun: true, answers);
            if (answers is null && Enum.TryParse<ChecklistItem>(name, true, out var open))
            {
                checklist.OpenChecklist(open);
            }

            double Size(int at, double standard) => args.Length > at && double.TryParse(args[at], System.Globalization.CultureInfo.InvariantCulture, out var size) ? size : standard;
            var window = new TerminalPanel { Width = Size(3, 1040), Height = Size(4, 640) };
            window.ShowSettings(checklist);
            Snapshot.Write(window, wizardPath);
            return;
        }

        if (args is ["--snapshot-settings", var settingsPath, ..])
        {
            // The page to draw: --snapshot-settings out.png general | personality | terminal | privacy |
            // terminal-openai | terminal-local | env1 | env2 [tall]
            // "tall" draws the whole page, not only the part that fits the window. The look of the
            // application comes first: without it the focus is the dotted frame of Windows.
            _ = AppLook.Install(new Application());
            var page = args.Length > 2 ? args[2] : null;
            if (page is "terminal-openai" or "terminal-local")
            {
                SettingsScene.VoiceEngine = page == "terminal-openai" ? Aiko.Core.Terminal.VoiceEngine.OpenAI : Aiko.Core.Terminal.VoiceEngine.Local;
                page = SettingsPanel.TerminalPageKey;
            }

            // AIKO_TRY_KEY=<a made-up key> or none, AIKO_TRY_MODEL=ready | running | stopped | failed | none:
            // the picture never depends on what this computer has.
            SettingsScene.Key = Environment.GetEnvironmentVariable("AIKO_TRY_KEY") is { Length: > 0 } key ? (key == "none" ? "" : key) : null;
            SettingsScene.Model = Environment.GetEnvironmentVariable("AIKO_TRY_MODEL") switch
            {
                "ready" => new ModelState(Ready: true, Running: false, Failed: false, Aiko.Core.Terminal.VoiceModel.Bytes),
                "running" => new ModelState(Ready: false, Running: true, Failed: false, Aiko.Core.Terminal.VoiceModel.Bytes / 3),
                "stopped" => new ModelState(Ready: false, Running: false, Failed: false, Aiko.Core.Terminal.VoiceModel.Bytes / 3),
                "failed" => new ModelState(Ready: false, Running: false, Failed: true, 0),
                "none" => new ModelState(Ready: false, Running: false, Failed: false, 0),
                _ => null,
            };

            var panel = new SettingsPanel(page switch
            {
                "env1" => new SettingsPanel().EnvironmentPage(0),
                "env2" => new SettingsPanel().EnvironmentPage(1),
                _ => page,
            });
            // The place the settings have in a terminal window of 1000 by 620, as on the mockup (D-558).
            // AIKO_TRY_WIDTH draws a narrower or a wider window.
            panel.Width = double.TryParse(Environment.GetEnvironmentVariable("AIKO_TRY_WIDTH"), System.Globalization.CultureInfo.InvariantCulture, out var asked) ? asked : 1000;
            if (args is not [.., "tall"])
            {
                panel.Height = 620 - 44;
            }

            if (Environment.GetEnvironmentVariable("AIKO_TRY_UNFOLD") is { Length: > 0 } unfold)
            {
                UnfoldAll(panel, tick: unfold != "plain");
            }

            if (Environment.GetEnvironmentVariable("AIKO_TRY_PICK") is { Length: > 0 } picked)
            {
                PickRow(panel, picked);
            }

            if (Environment.GetEnvironmentVariable("AIKO_TRY_ASK") is { Length: > 0 } ask)
            {
                AskOnPage(panel, ask);
            }

            Snapshot.Write(panel, settingsPath);
            return;
        }

        Log.Write($"Aiko.Checks: no check is called {string.Join(" ", args)}");
        Environment.Exit(2);
    }

    /// AIKO_TRY_ASK=n with --snapshot-settings: the n-th question of the page opens, its red strip
    /// under its block and the held answer in the keys line (D-558). "last" opens the last one.
    private static void AskOnPage(FrameworkElement page, string which)
    {
        page.Measure(new Size(page.Width, double.IsNaN(page.Height) ? double.PositiveInfinity : page.Height));
        page.Arrange(new Rect(page.DesiredSize));
        page.UpdateLayout();

        var questions = Tree.Walk(page).OfType<SettingsQuestion>().ToList();
        var at = which == "last" ? questions.Count - 1 : int.TryParse(which, out var n) ? n - 1 : 0;
        if (at >= 0 && at < questions.Count)
        {
            questions[at].Ask();
        }
    }

    /// AIKO_TRY_PICK=<words> with --snapshot-settings: the row of a list with these words is chosen, as
    /// a click does: a bound folder, a copy of the Office.
    private static void PickRow(FrameworkElement page, string words)
    {
        page.Measure(new Size(page.Width, double.IsNaN(page.Height) ? double.PositiveInfinity : page.Height));
        page.Arrange(new Rect(page.DesiredSize));
        page.UpdateLayout();
        Tree.Walk(page).OfType<EdgeRow>().FirstOrDefault(row => row.Focusable && row.Words.StartsWith(words, StringComparison.Ordinal))
            ?.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    }

    /// AIKO_TRY_UNFOLD=1 with --snapshot-settings: every folded part of the page opens, such as the
    /// questions before a restart or a removal, and the first tick box there is ticked.
    /// AIKO_TRY_UNFOLD=plain opens them and ticks nothing. So both looks of a tick box can be seen.
    private static void UnfoldAll(FrameworkElement page, bool tick)
    {
        page.Measure(new Size(page.Width, double.IsNaN(page.Height) ? double.PositiveInfinity : page.Height));
        page.Arrange(new Rect(page.DesiredSize));
        page.UpdateLayout();

        var ticked = !tick;
        foreach (var part in Tree.Walk(page))
        {
            if (part is RevealPanel reveal)
            {
                reveal.IsOpen = true;
            }

            if (part is System.Windows.Controls.CheckBox box && !ticked && box.Style == box.TryFindResource("Tick"))
            {
                box.IsChecked = true;
                ticked = true;
            }
        }
    }

    /// --try-pty: a command that prints for a few seconds, closed after the first output. The output
    /// thread is still reading then; the check passes when Aiko is alive a second later and the
    /// program has ended.
    private static int TryPty()
    {
        var printed = new ManualResetEventSlim(false);
        var ended = new ManualResetEventSlim(false);
        var console = new PseudoConsole(new PtyLaunch(
            "cmd.exe /c ping -n 6 127.0.0.1",
            ThisComputer.Home,
            new Dictionary<string, string?>()));
        console.TerminalOutput += (_, _) => printed.Set();
        console.Exited += _ => ended.Set();
        console.Start();

        var sawOutput = printed.Wait(TimeSpan.FromSeconds(5));
        console.Dispose();
        var endedSoon = ended.Wait(TimeSpan.FromSeconds(5));
        Thread.Sleep(1000);

        Log.Write($"--try-pty: output seen={sawOutput}, ended after close={endedSoon}, alive=True");
        return sawOutput && endedSoon ? 0 : 1;
    }

    private static int TryDirectExpired(string folder)
    {
        var credentials = Path.Combine(folder, ".credentials.json");
        if (File.Exists(credentials))
        {
            Log.Write("--try-direct-expired: the folder already has credentials, refusing");
            return 2;
        }

        Directory.CreateDirectory(folder);
        var expired = DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeMilliseconds();
        File.WriteAllText(credentials, $$"""{ "claudeAiOauth": { "accessToken": "not-a-real-token", "refreshToken": "not-a-real-token", "expiresAt": {{expired}}, "subscriptionType": "max" } }""");
        var before = File.ReadAllBytes(credentials);
        var logBefore = File.Exists(Log.FilePath) ? File.ReadAllLines(Log.FilePath).Length : 0;

        var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        using var poller = new DirectPoller(dispatcher);
        poller.Follow(new EnvironmentSettings([new AikoEnvironment("probe", [folder]) { DirectMode = true }]));

        // One tick of the poller is twenty seconds.
        var frame = new System.Windows.Threading.DispatcherFrame();
        var stop = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(25) };
        stop.Tick += (_, _) => { stop.Stop(); frame.Continue = false; };
        stop.Start();
        System.Windows.Threading.Dispatcher.PushFrame(frame);

        var lines = File.ReadAllLines(Log.FilePath).Skip(logBefore).Where(l => l.Contains("direct mode for probe", StringComparison.Ordinal)).ToList();
        var waited = lines.Any(l => l.Contains("the token has expired", StringComparison.Ordinal));
        var asked = lines.Any(l => !l.Contains("the token has expired", StringComparison.Ordinal));
        var untouched = before.AsSpan().SequenceEqual(File.ReadAllBytes(credentials));
        var latest = poller.Latest.ContainsKey("probe");

        File.Delete(credentials);
        Log.Write($"--try-direct-expired: waited={waited}, asked the server={asked}, file untouched={untouched}, numbers={latest}");
        return waited && !asked && untouched && !latest ? 0 : 1;
    }

    private static void TryActivity()
    {
        var folder = Path.Combine(
            ThisComputer.Home, ClaudeConfigFolder.NamedFolderName("aiko-probe"));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var faces = new List<string>();

        var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        using var player = new TrayMoodPlayer(dispatcher);
        player.FaceChanged += face => faces.Add($"{face?.ToString() ?? "rings"} {clock.Elapsed.TotalSeconds:0.0}s");
        player.Follow(new EnvironmentSettings([new AikoEnvironment("probe", [folder]) { Persona = true }]));

        void Send(string hookEvent)
        {
            var start = new System.Diagnostics.ProcessStartInfo(CheckBridge.Find()!, "hook")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
            };
            start.Environment["CLAUDE_CONFIG_DIR"] = folder;
            using var bridge = System.Diagnostics.Process.Start(start)!;
            bridge.StandardInput.Write($$"""{ "session_id": "aiko-probe", "hook_event_name": "{{hookEvent}}" }""");
            bridge.StandardInput.Close();
            bridge.WaitForExit();
        }

        var frame = new System.Windows.Threading.DispatcherFrame();
        Task.Run(() =>
        {
            Send("UserPromptSubmit");
            Thread.Sleep(3000);
            Send("PermissionRequest");
            Thread.Sleep(500);
            Send("PostToolUse");
            Thread.Sleep(3000);
            Send("Stop");
            Thread.Sleep(3000);
            Send("SessionEnd");
        }).ContinueWith(_ => dispatcher.BeginInvoke(() => frame.Continue = false));
        System.Windows.Threading.Dispatcher.PushFrame(frame);

        Log.Write($"--try-activity: {string.Join(", ", faces)}");
    }

    /// The last part of a folder path, whichever separator it ends with.
    private static async Task<int> TryVoiceCloud(string wav)
    {
        var started = System.Diagnostics.Stopwatch.StartNew();
        await using var cloud = await CloudRecognizer.Open("Aiko, in-progress, TalkInput.cs.", CancellationToken.None,
            Environment.GetEnvironmentVariable("OPENAI_API_KEY"));
        if (cloud is null)
        {
            Log.Write("--try-voice-cloud: did not open");
            return 1;
        }

        var phrases = 0;
        cloud.Changed += (_, reading) => phrases += reading.Length == 0 ? 1 : 0;
        var sound = TryVoiceSamples(wav);
        for (var at = 0; at < sound.Length; at += 1600)
        {
            await cloud.Append(sound.AsSpan(at, Math.Min(1600, sound.Length - at)));
            await Task.Delay(100);
        }

        var spoken = started.ElapsedMilliseconds;
        var text = await cloud.Finish();
        Log.Write($"--try-voice-cloud: {(text is null ? "failed: " + cloud.Problem : "ok")}, phrases {phrases}, "
            + $"last text {started.ElapsedMilliseconds - spoken} ms after the sound: {text}");
        return text is null ? 1 : 0;
    }

    /// The sound of a 16 kHz mono 16-bit wav, as the mic gives it.
    private static float[] TryVoiceSamples(string path)
    {
        var bytes = File.ReadAllBytes(path);
        for (var at = 12; at + 8 <= bytes.Length;)
        {
            var size = BitConverter.ToInt32(bytes, at + 4);
            if (System.Text.Encoding.ASCII.GetString(bytes, at, 4) == "data")
            {
                var samples = new float[size / 2];
                for (var i = 0; i < samples.Length; i++)
                {
                    samples[i] = BitConverter.ToInt16(bytes, at + 8 + i * 2) / 32768f;
                }

                return samples;
            }

            at += 8 + size + (size & 1);
        }

        return [];
    }

    private static string FolderName(string path) =>
        Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
}
